namespace Tetris.Game;

/// <summary>Efeitos e música sintetizados na hora. Não há nenhum arquivo de áudio no projeto.</summary>
public sealed class Sound(Settings settings)
{
    // Melodia original em lá menor, em colcheias. Zero é pausa; números são notas MIDI.
    private static readonly int[] Lead =
    [
        69, 0, 72, 76, 0, 74, 72, 0, 71, 0, 67, 71, 0, 74, 0, 0,
        65, 0, 69, 72, 0, 71, 69, 0, 68, 0, 71, 76, 0, 0, 74, 72,
        69, 0, 72, 76, 0, 79, 77, 0, 76, 0, 74, 71, 0, 67, 0, 0,
        65, 0, 69, 74, 0, 72, 71, 0, 72, 71, 69, 0, 0, 0, 0, 0,
    ];
    private static readonly int[] Bass = [45, 43, 41, 40, 45, 43, 41, 45];

    private double _nextNote;
    private int _step;

    private double Effects => settings.Effects / 10.0;

    public void ResetMusic()
    {
        _step = 0;
        _nextNote = 0.1;
    }

    public void StepMusic(double dt, int level)
    {
        if (settings.Music == 0) return;
        var beat = Math.Max(0.11, 0.2 - level * 0.006);
        var volume = settings.Music / 10.0;
        _nextNote -= dt;
        while (_nextNote < 0.1)
        {
            var delay = Math.Max(0, _nextNote);
            var note = Lead[_step % Lead.Length];
            if (note > 0) Bridge.Tone(Pitch(note), beat * 1.7, 0.07 * volume, "triangle", delay, 0);
            var root = Bass[_step / 8 % Bass.Length];
            if (_step % 8 is 0 or 3 or 6)
                Bridge.Tone(Pitch(_step % 8 == 6 ? root + 7 : root), beat * 2, 0.11 * volume, "sine", delay, 0);
            _step++;
            _nextNote += beat;
        }
    }

    public void Play(GameEvent e)
    {
        if (settings.Vibrate)
        {
            var strength = e.Type switch
            {
                GameEventType.HardDrop => 12,
                GameEventType.Clear => 20 + e.Value * 15,
                GameEventType.Explosion => 60,
                GameEventType.GameOver => 150,
                _ => 0,
            };
            if (strength > 0) Bridge.Vibrate(strength);
        }
        if (settings.Effects == 0) return;

        switch (e.Type)
        {
            case GameEventType.Move: Tone(220, 0.04, 0.05, "square"); break;
            case GameEventType.Rotate: Tone(330, 0.06, 0.07, "triangle", glide: 440); break;
            case GameEventType.Hold: Tone(392, 0.09, 0.09, "triangle", glide: 262); break;
            case GameEventType.SoftLanding: Tone(150, 0.05, 0.08, "sine"); break;
            case GameEventType.HardDrop: Bridge.Noise(0.1, 0.22 * Effects, 700); break;
            case GameEventType.Lock: Tone(110, 0.08, 0.14, "sine"); break;
            case GameEventType.Clear:
                for (var i = 0; i <= e.Value; i++)
                    Tone(Pitch(69 + new[] { 0, 3, 7, 12, 15 }[i]), 0.22, 0.12, "triangle", i * 0.055);
                break;
            case GameEventType.Explosion: Bridge.Noise(0.45, 0.4 * Effects, 420); break;
            case GameEventType.LevelUp: Arpeggio(72, 76, 79, 84); break;
            case GameEventType.Mission: Arpeggio(76, 81, 88); break;
            case GameEventType.Power: Tone(260, 0.3, 0.12, "sawtooth", glide: 880); break;
            case GameEventType.Garbage: Tone(80, 0.25, 0.16, "sawtooth", glide: 55); break;
            case GameEventType.Warning: Tone(494, 0.12, 0.1, "square"); Tone(494, 0.12, 0.1, "square", 0.2); break;
            case GameEventType.Denied: Tone(130, 0.12, 0.09, "square"); break;
            case GameEventType.GameOver: Arpeggio(69, 65, 62, 57); break;
            case GameEventType.Finished: Arpeggio(69, 72, 76, 81, 84); break;
        }
    }

    public void Tick(bool final) => Tone(final ? 880 : 440, 0.12, 0.12, "triangle");

    private void Arpeggio(params int[] notes)
    {
        for (var i = 0; i < notes.Length; i++) Tone(Pitch(notes[i]), 0.25, 0.13, "triangle", i * 0.09);
    }

    private void Tone(double frequency, double duration, double volume, string wave, double delay = 0, double glide = 0)
    {
        if (settings.Effects > 0) Bridge.Tone(frequency, duration, volume * Effects, wave, delay, glide);
    }

    private static double Pitch(int midi) => 440 * Math.Pow(2, (midi - 69) / 12.0);
}
