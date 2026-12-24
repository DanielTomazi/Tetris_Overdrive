using Microsoft.AspNetCore.Components;
using Tetris.Game;

namespace Tetris;

public enum Screen { Menu, Game, Ranking, Achievements, Settings, Help }

/// <summary>Liga o motor, a tela, o som e as entradas do jogador.</summary>
public partial class App : ComponentBase, IDisposable
{
    private enum Phase { Countdown, Playing, Paused, Ended }

    private sealed record Callout(int Id, string Text, int Size, double Until);

    private const double HudInterval = 0.1;
    private const double CountdownTime = 2.1;

    private readonly Renderer _renderer = new();
    private readonly Touch _touch = new();
    private readonly List<Callout> _callouts = [];
    private readonly Queue<Achievement> _pendingToasts = new();

    private Profile _profile = new();
    private Sound _sound = null!;
    private Engine? _engine;
    private Bot? _bot;
    private Achievement? _toast;
    private Screen _screen;
    private Phase _phase;
    private double _clock, _hudTimer, _countdown, _toastUntil;
    private int _countShown, _position, _calloutId;

    private bool ShowControls => _profile.Settings.TouchButtons && _bot is null;

    private string EndTitle => _engine switch
    {
        { Mode: Mode.Sprint, Finished: true } => "40 linhas!",
        { Finished: true } => "Tempo esgotado",
        _ => "Fim de jogo",
    };

    protected override void OnInitialized()
    {
        _profile = Profile.Load();
        _sound = new Sound(_profile.Settings);
        Bridge.SetTheme(_profile.Settings.Theme);
        Bridge.Frame += OnFrame;
        Bridge.Blurred += Pause;
        Bridge.Pointer += OnPointer;
        Bridge.Key = OnKey;
    }

    public void Dispose()
    {
        Bridge.Frame -= OnFrame;
        Bridge.Blurred -= Pause;
        Bridge.Pointer -= OnPointer;
        Bridge.Key = null;
    }

    // ---- Navegação ----

    private void Open(Screen screen) => _screen = screen;

    private void GoToMenu()
    {
        _engine = null;
        _bot = null;
        _screen = Screen.Menu;
        StateHasChanged();
    }

    private void StartGame(Mode mode, bool demo = false)
    {
        var (delay, repeat) = _profile.Settings.Speed switch
        {
            0 => (0.2, 0.05),
            2 => (0.11, 0.02),
            _ => (0.15, 0.035),
        };
        _engine = new Engine(mode) { ShiftDelay = delay, ShiftRepeat = repeat };
        _bot = demo ? new Bot(_engine) : null;
        _callouts.Clear();
        _renderer.Reset();
        _sound.ResetMusic();
        _position = 0;
        _screen = Screen.Game;
        BeginCountdown();
    }

    private void Restart()
    {
        if (_engine is not null) StartGame(_engine.Mode, _bot is not null);
    }

    private void Pause()
    {
        if (_screen != Screen.Game || _phase is not (Phase.Playing or Phase.Countdown)) return;
        ReleaseKeys();
        _phase = Phase.Paused;
        StateHasChanged();
    }

    private void Resume() => BeginCountdown();

    private void BeginCountdown()
    {
        _phase = Phase.Countdown;
        _countdown = CountdownTime;
        _countShown = 3;
        _sound.Tick(false);
        StateHasChanged();
    }

    private void ApplySettings()
    {
        Bridge.SetTheme(_profile.Settings.Theme);
        _profile.Save();
        _sound.Tick(false);
    }

    // ---- Quadro a quadro ----

    private void OnFrame(double dt)
    {
        _clock += dt;
        _hudTimer += dt;
        var refresh = _hudTimer >= HudInterval;
        if (refresh) _hudTimer = 0;

        var hudChanged = UpdateToast();
        if (_screen == Screen.Menu && refresh) _renderer.DrawLogo();
        if (_screen == Screen.Game && _engine is not null)
        {
            if (_phase == Phase.Countdown) hudChanged |= StepCountdown(dt);
            else if (_phase == Phase.Playing)
            {
                _bot?.Step(dt);
                _engine.Step(dt);
                _sound.StepMusic(dt, _engine.Level);
                hudChanged |= refresh;
            }
            hudChanged |= HandleEvents(_engine);
            hudChanged |= _callouts.RemoveAll(c => c.Until < _clock) > 0;
            _renderer.DrawBoard(_engine, dt, _profile.Settings.Ghost, _phase == Phase.Paused);
            if (refresh || hudChanged) _renderer.DrawSide(_engine);
        }
        if (hudChanged) StateHasChanged();
    }

    private bool StepCountdown(double dt)
    {
        _countdown -= dt;
        if (_countdown <= 0)
        {
            _phase = Phase.Playing;
            _sound.Tick(true);
            return true;
        }
        var number = (int)Math.Ceiling(_countdown / CountdownTime * 3);
        if (number == _countShown) return false;
        _countShown = number;
        _sound.Tick(false);
        return true;
    }

    private bool HandleEvents(Engine engine)
    {
        if (engine.Events.Count == 0) return false;
        var motion = _profile.Settings.Motion;
        foreach (var e in engine.Events)
        {
            _sound.Play(e);
            switch (e.Type)
            {
                case GameEventType.HardDrop when motion && e.Value > 3:
                    _renderer.Shake(0.12);
                    break;
                case GameEventType.Clear when motion:
                    _renderer.Burst(engine);
                    if (e.Value == 4) _renderer.Shake(0.4);
                    break;
                case GameEventType.Explosion when motion:
                    _renderer.Shake(0.5);
                    break;
                case GameEventType.Garbage when motion:
                    _renderer.Shake(0.2);
                    break;
                case GameEventType.LevelUp:
                    Say($"Nível {e.Value}", 2);
                    break;
                case GameEventType.Callout or GameEventType.Mission or GameEventType.Warning or GameEventType.Power:
                    Say(e.Text, Math.Max(1, e.Type == GameEventType.Callout ? e.Value : 2));
                    break;
                case GameEventType.GameOver or GameEventType.Finished:
                    Finish(engine);
                    break;
            }
        }
        if (_bot is null && engine.Events.Any(e => e.Type is GameEventType.Clear or GameEventType.Callout or GameEventType.Power or GameEventType.Mission))
            Unlock(engine);
        engine.Events.Clear();
        return true;
    }

    private void Finish(Engine engine)
    {
        _phase = Phase.Ended;
        _callouts.Clear();
        if (_bot is not null) return;
        Unlock(engine);
        _position = _profile.Register(engine);
    }

    private void Unlock(Engine engine)
    {
        foreach (var achievement in _profile.Unlock(engine)) _pendingToasts.Enqueue(achievement);
    }

    private bool UpdateToast()
    {
        if (_toast is not null && _clock < _toastUntil) return false;
        if (_toast is null && _pendingToasts.Count == 0) return false;
        _pendingToasts.TryDequeue(out _toast);
        _toastUntil = _clock + 3;
        return true;
    }

    private void Say(string text, int size)
    {
        if (_callouts.Count >= 3) _callouts.RemoveAt(0);
        _callouts.Add(new Callout(_calloutId++, text, size, _clock + 1.3));
    }

    // ---- Entradas ----

    private void Input(Action<Engine> action)
    {
        if (_engine is not null && _bot is null && _phase == Phase.Playing) action(_engine);
    }

    private void Tap(bool down, Action<Engine> action)
    {
        if (down) Input(action);
    }

    private void UsePower(Power power) => Input(e => e.UsePower(power));

    private void ReleaseKeys()
    {
        if (_engine is null) return;
        _engine.PressLeft(false);
        _engine.PressRight(false);
        _engine.SoftDrop = false;
    }

    private void OnPointer(int phase, double x, double y, double time) =>
        Input(e => _touch.Handle(e, phase, x, y, time));

    /// <summary>Devolve true quando a tecla foi usada, para o navegador não rolar a página.</summary>
    private bool OnKey(string code, bool down)
    {
        if (_screen != Screen.Game)
        {
            if (code != "Escape" || !down || _screen == Screen.Menu) return false;
            GoToMenu();
            return true;
        }

        if (down)
        {
            switch (code)
            {
                case "Escape" or "KeyP" when _phase == Phase.Paused:
                    Resume();
                    return true;
                case "Escape" when _phase == Phase.Ended:
                    GoToMenu();
                    return true;
                case "Escape" or "KeyP":
                    Pause();
                    return true;
                case "KeyR":
                    Restart();
                    return true;
            }
        }
        if (_phase is Phase.Paused or Phase.Ended) return false;

        switch (code)
        {
            // Soltar a tecla vale mesmo fora do jogo ativo, para a peça não ficar "presa" andando.
            case "ArrowLeft" or "KeyA":
                if (down) Input(e => e.PressLeft(true)); else _engine?.PressLeft(false);
                return true;
            case "ArrowRight" or "KeyD":
                if (down) Input(e => e.PressRight(true)); else _engine?.PressRight(false);
                return true;
            case "ArrowDown" or "KeyS":
                if (down) Input(e => e.SoftDrop = true); else if (_engine is not null) _engine.SoftDrop = false;
                return true;
            case "ArrowUp" or "KeyX" or "KeyW": Tap(down, e => e.Rotate(1)); return true;
            case "KeyZ" or "ControlLeft" or "ControlRight": Tap(down, e => e.Rotate(-1)); return true;
            case "Space": Tap(down, e => e.HardDrop()); return true;
            case "KeyC" or "ShiftLeft" or "ShiftRight": Tap(down, e => e.Hold()); return true;
            case "Digit1" or "Numpad1": Tap(down, e => e.UsePower(Power.Slow)); return true;
            case "Digit2" or "Numpad2": Tap(down, e => e.UsePower(Power.Swap)); return true;
            case "Digit3" or "Numpad3": Tap(down, e => e.UsePower(Power.Hammer)); return true;
            default: return false;
        }
    }
}
