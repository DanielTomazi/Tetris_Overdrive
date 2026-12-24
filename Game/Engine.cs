namespace Tetris.Game;

/// <summary>
/// Regras do jogo, sem nenhuma dependência de tela ou navegador.
/// Avança com <see cref="Step"/> e publica o que aconteceu em <see cref="Events"/>.
/// </summary>
public sealed class Engine
{
    public const int Width = 10;
    public const int Height = 24;
    public const int Hidden = 4;
    public const int SprintGoal = 40;
    public const double UltraDuration = 120;
    public const int MaxEnergy = 100;

    private const double LockDelay = 0.5;
    private const int MaxLockResets = 15;
    private const double ClearDuration = 0.3;
    private const double SlowDuration = 10;
    private const double RaidInterval = 40;

    private readonly Random _random;
    private readonly Queue<Piece> _queue = new();
    private readonly HashSet<(int X, int Y)> _doomed = [];

    private double _fallTimer, _lockTimer, _clearTimer, _shiftTimer, _garbageTimer;
    private int _lockResets, _lowestRow, _direction, _pieceCount, _garbageHole;
    private bool _leftHeld, _rightHeld, _lastWasRotation, _warned;
    private int _lastKick;

    public Engine(Mode mode, int? seed = null)
    {
        Mode = mode;
        _random = seed is null ? new Random() : new Random(seed.Value);
        _garbageHole = _random.Next(Width);
        _garbageTimer = GarbageInterval;
        if (mode == Mode.Arcade) Mission = Mission.Create(_random, null);
        Spawn(NextFromQueue());
    }

    public Mode Mode { get; }
    public Piece[,] Board { get; } = new Piece[Width, Height];
    public Special[,] Specials { get; } = new Special[Width, Height];
    public List<GameEvent> Events { get; } = [];
    public IReadOnlyCollection<(int X, int Y)> Doomed => _doomed;

    public Piece Current { get; private set; }
    public int Rotation { get; private set; }
    public int X { get; private set; }
    public int Y { get; private set; }
    public Special CurrentSpecial { get; private set; }
    public int SpecialIndex { get; private set; }

    public Piece Held { get; private set; }
    public bool HoldUsed { get; private set; }
    public IEnumerable<Piece> Next => _queue.Take(5);

    public long Score { get; private set; }
    public int Lines { get; private set; }
    public int Level { get; private set; } = 1;
    public int Combo { get; private set; } = -1;
    public bool BackToBack { get; private set; }
    public double Time { get; private set; }
    public double SlowLeft { get; private set; }
    public int Energy { get; private set; }
    public Mission? Mission { get; private set; }

    public bool Clearing => _clearTimer > 0;
    public double ClearProgress => 1 - _clearTimer / ClearDuration;
    public double LockProgress => Math.Clamp(_lockTimer / LockDelay, 0, 1);
    public bool Over { get; private set; }
    public bool Finished { get; private set; }

    // Números usados em estatísticas e conquistas.
    public int Pieces { get; private set; }
    public int Tetrises { get; private set; }
    public int TSpins { get; private set; }
    public int MaxCombo { get; private set; }
    public int PerfectClears { get; private set; }
    public int SpecialsTriggered { get; private set; }
    public int PowersUsed { get; private set; }
    public int MissionsDone { get; private set; }

    public bool SoftDrop { get; set; }
    public double ShiftDelay { get; set; } = 0.15;
    public double ShiftRepeat { get; set; } = 0.035;

    private double GarbageInterval => Mode == Mode.Sobrevivencia
        ? Math.Max(3, 10 - Time / 30)
        : RaidInterval;

    private bool GarbageActive => Mode == Mode.Sobrevivencia || (Mode == Mode.Arcade && Level >= 4);

    private double Gravity
    {
        get
        {
            // No Sprint e na Sobrevivência a pressão vem do relógio e do lixo, não da queda.
            var level = Mode is Mode.Sprint or Mode.Sobrevivencia ? 2 : Math.Min(Level, 20);
            var seconds = Math.Pow(0.8 - (level - 1) * 0.007, level - 1);
            return SlowLeft > 0 ? Math.Max(seconds * 3, 0.5) : seconds;
        }
    }

    public void Step(double dt)
    {
        if (Over) return;
        Time += dt;
        SlowLeft = Math.Max(0, SlowLeft - dt);

        if (Mode == Mode.Ultra && Time >= UltraDuration)
        {
            Time = UltraDuration;
            End(finished: true);
            return;
        }

        if (Clearing)
        {
            _clearTimer -= dt;
            if (_clearTimer <= 0) FinishClear();
            return;
        }

        StepGarbage(dt);
        if (Over) return;
        StepShift(dt);
        StepFall(dt);
    }

    // ---- Comandos do jogador ----

    public void PressLeft(bool down) => Press(ref _leftHeld, down, -1, _rightHeld ? 1 : 0);

    public void PressRight(bool down) => Press(ref _rightHeld, down, 1, _leftHeld ? -1 : 0);

    /// <summary>Move uma coluna de uma vez, usado pelos gestos de toque.</summary>
    public bool Shift(int direction)
    {
        if (!CanAct || !TryMove(direction, 0)) return false;
        Emit(GameEventType.Move);
        return true;
    }

    public bool Rotate(int direction)
    {
        if (!CanAct) return false;
        var target = (Rotation + direction + 4) % 4;
        for (var i = 0; i < Game.Pieces.KickCount; i++)
        {
            var (kx, ky) = Game.Pieces.Kick(Current, Rotation, target, i);
            if (Collides(Current, target, X + kx, Y + ky)) continue;
            X += kx;
            Y += ky;
            Rotation = target;
            _lastWasRotation = true;
            _lastKick = i;
            AfterMove();
            Emit(GameEventType.Rotate);
            return true;
        }
        return false;
    }

    public void HardDrop()
    {
        if (!CanAct) return;
        var distance = GhostY() - Y;
        if (distance > 0)
        {
            Y += distance;
            _lastWasRotation = false;
        }
        Score += distance * 2;
        Emit(GameEventType.HardDrop, distance);
        Advance(MissionKind.HardDrop, 1);
        LockPiece();
    }

    public void Hold()
    {
        if (!CanAct) return;
        if (HoldUsed)
        {
            Emit(GameEventType.Denied);
            return;
        }
        var swap = Held;
        Held = Current;
        Spawn(swap == Piece.None ? NextFromQueue() : swap, rollSpecial: false);
        HoldUsed = true;
        Emit(GameEventType.Hold);
    }

    public bool UsePower(Power power)
    {
        if (Mode != Mode.Arcade || !CanAct) return false;
        var cost = Powers.All[(int)power].Cost;
        if (Energy < cost || (power == Power.Swap && Current == Piece.I))
        {
            Emit(GameEventType.Denied);
            return false;
        }

        Energy -= cost;
        PowersUsed++;
        Emit(GameEventType.Power, (int)power, Powers.All[(int)power].Name);
        switch (power)
        {
            case Power.Slow:
                SlowLeft = SlowDuration;
                break;
            case Power.Swap:
                Spawn(Piece.I, rollSpecial: false);
                break;
            case Power.Hammer:
                RemoveRows([Height - 3, Height - 2, Height - 1]);
                Emit(GameEventType.Explosion, 3);
                break;
        }
        return true;
    }

    // ---- Consultas ----

    public int GhostY()
    {
        var y = Y;
        while (!Collides(Current, Rotation, X, y + 1)) y++;
        return y;
    }

    public bool Collides(Piece piece, int rotation, int x, int y)
    {
        foreach (var (cx, cy) in Game.Pieces.Cells(piece, rotation))
        {
            var px = x + cx;
            var py = y + cy;
            if (px < 0 || px >= Width || py >= Height) return true;
            if (py >= 0 && Board[px, py] != Piece.None) return true;
        }
        return false;
    }

    // ---- Passos internos ----

    private bool CanAct => !Over && !Clearing;

    private void Emit(GameEventType type, int value = 0, string text = "") => Events.Add(new(type, value, text));

    private void Press(ref bool held, bool down, int direction, int fallback)
    {
        if (held == down) return;
        held = down;
        _direction = down ? direction : fallback;
        _shiftTimer = 0;
        if (down) Shift(direction);
    }

    private void StepShift(double dt)
    {
        if (_direction == 0) return;
        _shiftTimer += dt;
        while (_shiftTimer >= ShiftDelay)
        {
            _shiftTimer -= ShiftRepeat;
            if (!Shift(_direction))
            {
                _shiftTimer = ShiftDelay;
                break;
            }
        }
    }

    private void StepFall(double dt)
    {
        var interval = SoftDrop ? Math.Min(Gravity, 0.04) : Gravity;
        _fallTimer += dt;
        while (_fallTimer >= interval)
        {
            _fallTimer -= interval;
            if (!TryMove(0, 1))
            {
                _fallTimer = 0;
                break;
            }
            if (SoftDrop) Score++;
            if (Collides(Current, Rotation, X, Y + 1)) Emit(GameEventType.SoftLanding);
        }

        if (!Collides(Current, Rotation, X, Y + 1)) return;
        _lockTimer += dt;
        if (_lockTimer >= LockDelay) LockPiece();
    }

    private void StepGarbage(double dt)
    {
        if (!GarbageActive) return;
        _garbageTimer -= dt;
        if (!_warned && _garbageTimer <= 2 && Mode == Mode.Arcade)
        {
            _warned = true;
            Emit(GameEventType.Warning, 0, "Lixo chegando");
        }
        if (_garbageTimer > 0) return;
        _warned = false;
        _garbageTimer = GarbageInterval;
        PushGarbage();
    }

    private void PushGarbage()
    {
        var overflow = false;
        for (var x = 0; x < Width; x++)
        {
            overflow |= Board[x, 0] != Piece.None;
            for (var y = 0; y < Height - 1; y++)
            {
                Board[x, y] = Board[x, y + 1];
                Specials[x, y] = Specials[x, y + 1];
            }
        }
        if (_random.NextDouble() < 0.35) _garbageHole = _random.Next(Width);
        for (var x = 0; x < Width; x++)
        {
            Board[x, Height - 1] = x == _garbageHole ? Piece.None : Piece.Garbage;
            Specials[x, Height - 1] = Special.None;
        }
        if (Collides(Current, Rotation, X, Y)) Y--;
        Emit(GameEventType.Garbage);
        if (overflow) End(finished: false);
    }

    private bool TryMove(int dx, int dy)
    {
        if (Collides(Current, Rotation, X + dx, Y + dy)) return false;
        X += dx;
        Y += dy;
        _lastWasRotation = false;
        AfterMove();
        return true;
    }

    /// <summary>Reinicia o tempo de trava, com limite para ninguém segurar a peça para sempre.</summary>
    private void AfterMove()
    {
        if (Y > _lowestRow)
        {
            _lowestRow = Y;
            _lockResets = 0;
            _lockTimer = 0;
        }
        else if (_lockTimer > 0 && _lockResets < MaxLockResets)
        {
            _lockResets++;
            _lockTimer = 0;
        }
    }

    private Piece NextFromQueue()
    {
        // Sorteio em sacolas de 7: toda peça aparece uma vez a cada sete.
        while (_queue.Count < 7)
        {
            Piece[] bag = [Piece.I, Piece.O, Piece.T, Piece.S, Piece.Z, Piece.J, Piece.L];
            _random.Shuffle(bag);
            foreach (var piece in bag) _queue.Enqueue(piece);
        }
        return _queue.Dequeue();
    }

    private void Spawn(Piece piece, bool rollSpecial = true)
    {
        Current = piece;
        Rotation = 0;
        X = (Width - Game.Pieces.Size(piece)) / 2;
        Y = Hidden - 1;
        while (Y > Hidden - 3 && Collides(piece, 0, X, Y)) Y--;

        _fallTimer = _lockTimer = 0;
        _lockResets = 0;
        _lowestRow = Y;
        _lastWasRotation = false;
        CurrentSpecial = Special.None;

        if (rollSpecial && Mode == Mode.Arcade && ++_pieceCount % 5 == 0)
        {
            CurrentSpecial = (Special)_random.Next(1, 4);
            SpecialIndex = _random.Next(4);
        }

        if (Collides(piece, 0, X, Y)) End(finished: false);
    }

    private void LockPiece()
    {
        var (spin, mini) = DetectTSpin();
        var visible = false;
        var cells = Game.Pieces.Cells(Current, Rotation);
        for (var i = 0; i < cells.Length; i++)
        {
            var (x, y) = (X + cells[i].X, Y + cells[i].Y);
            visible |= y >= Hidden;
            if (y < 0) continue;
            Board[x, y] = Current;
            Specials[x, y] = i == SpecialIndex ? CurrentSpecial : Special.None;
        }
        Pieces++;
        HoldUsed = false;
        Emit(GameEventType.Lock);

        if (!visible)
        {
            End(finished: false);
            return;
        }

        var rows = Enumerable.Range(0, Height).Where(RowFull).ToArray();
        ScoreLock(rows.Length, spin, mini);
        if (rows.Length == 0)
        {
            Spawn(NextFromQueue());
            return;
        }

        foreach (var y in rows)
            for (var x = 0; x < Width; x++)
                Doom(x, y);
        _clearTimer = ClearDuration;
        Emit(GameEventType.Clear, rows.Length);
    }

    private bool RowFull(int y)
    {
        for (var x = 0; x < Width; x++)
            if (Board[x, y] == Piece.None) return false;
        return true;
    }

    /// <summary>Marca a célula para destruição e dispara, em cadeia, o bloco especial que houver nela.</summary>
    private void Doom(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height) return;
        if (Board[x, y] == Piece.None || !_doomed.Add((x, y))) return;

        var special = Specials[x, y];
        if (special == Special.None) return;
        SpecialsTriggered++;
        Advance(MissionKind.Special, 1);
        switch (special)
        {
            case Special.Bomb:
                Emit(GameEventType.Explosion, 5);
                for (var dx = -2; dx <= 2; dx++)
                    for (var dy = -2; dy <= 2; dy++)
                        Doom(x + dx, y + dy);
                break;
            case Special.Bolt:
                Emit(GameEventType.Explosion, 1);
                for (var row = 0; row < Height; row++) Doom(x, row);
                break;
            case Special.Star:
                AddEnergy(30);
                Emit(GameEventType.Callout, 1, "+30 energia");
                break;
        }
    }

    private void FinishClear()
    {
        _clearTimer = 0;
        var rows = _doomed.GroupBy(c => c.Y).Where(g => g.Count() == Width).Select(g => g.Key).ToHashSet();
        Score += (_doomed.Count - rows.Count * Width) * 20 * Level;
        foreach (var (x, y) in _doomed)
        {
            Board[x, y] = Piece.None;
            Specials[x, y] = Special.None;
        }
        _doomed.Clear();
        RemoveRows(rows);

        if (Board.Cast<Piece>().All(p => p == Piece.None))
        {
            PerfectClears++;
            Score += 2000 * Level;
            Emit(GameEventType.Callout, 3, "Limpeza total!");
        }

        if (Mode == Mode.Sprint && Lines >= SprintGoal)
        {
            End(finished: true);
            return;
        }
        Spawn(NextFromQueue());
    }

    private void RemoveRows(IReadOnlyCollection<int> rows)
    {
        var target = Height - 1;
        for (var y = Height - 1; y >= 0; y--)
        {
            if (rows.Contains(y)) continue;
            for (var x = 0; x < Width; x++)
            {
                Board[x, target] = Board[x, y];
                Specials[x, target] = Specials[x, y];
            }
            target--;
        }
        for (; target >= 0; target--)
            for (var x = 0; x < Width; x++)
            {
                Board[x, target] = Piece.None;
                Specials[x, target] = Special.None;
            }
    }

    /// <summary>T-Spin pela regra dos três cantos, contando a última ação como rotação.</summary>
    private (bool Spin, bool Mini) DetectTSpin()
    {
        if (Current != Piece.T || !_lastWasRotation) return (false, false);
        bool Filled(int x, int y) =>
            X + x < 0 || X + x >= Width || Y + y >= Height || (Y + y >= 0 && Board[X + x, Y + y] != Piece.None);

        bool[] corners = [Filled(0, 0), Filled(2, 0), Filled(2, 2), Filled(0, 2)];
        if (corners.Count(c => c) < 3) return (false, false);
        var front = corners[Rotation] && corners[(Rotation + 1) % 4];
        return (true, !front && _lastKick != 4);
    }

    private void ScoreLock(int lines, bool spin, bool mini)
    {
        if (spin) TSpins++;
        long points = (spin, mini) switch
        {
            (true, false) => 400 * (lines + 1),
            (true, true) => 100 << lines,
            _ => new[] { 0, 100, 300, 500, 800 }[lines],
        };

        if (lines == 0)
        {
            Combo = -1;
            Score += points * Level;
            if (spin) Emit(GameEventType.Callout, 1, mini ? "T-Spin mini" : "T-Spin");
            return;
        }

        var difficult = spin || lines == 4;
        var chained = difficult && BackToBack;
        if (chained) points = points * 3 / 2;
        BackToBack = difficult;

        Combo++;
        MaxCombo = Math.Max(MaxCombo, Combo);
        points += 50 * Combo;
        Score += points * Level;
        Lines += lines;
        if (lines == 4) Tetrises++;

        string[] names = ["", "", "Duplo", "Triplo", "Tetris!"];
        var name = spin ? $"T-Spin {(mini ? "mini" : names[lines].ToLowerInvariant())}".Trim() : names[lines];
        if (chained) name += " em sequência";
        if (name != "") Emit(GameEventType.Callout, difficult ? 3 : lines - 1, name);
        if (Combo > 0) Emit(GameEventType.Callout, 1, $"Combo {Combo}");

        AddEnergy(lines * 6 + (difficult ? 10 : 0) + Combo * 2);
        Advance(MissionKind.Lines, lines);
        if (lines >= 2) Advance(MissionKind.Double, 1);
        if (lines == 4) Advance(MissionKind.Tetris, 1);
        if (Mission?.Kind == MissionKind.Combo) Advance(MissionKind.Combo, Combo - Mission.Progress);

        // Limpar linhas na Sobrevivência compra um pouco de tempo.
        if (Mode == Mode.Sobrevivencia) _garbageTimer = Math.Min(GarbageInterval, _garbageTimer + lines * 0.8);

        var level = Lines / 10 + 1;
        if (level > Level)
        {
            Level = level;
            Emit(GameEventType.LevelUp, level);
        }
    }

    private void AddEnergy(int amount)
    {
        if (Mode == Mode.Arcade) Energy = Math.Min(MaxEnergy, Energy + amount);
    }

    private void Advance(MissionKind kind, int amount)
    {
        if (Mission is null || Mission.Kind != kind || amount <= 0) return;
        Mission.Progress += amount;
        if (Mission.Progress < Mission.Goal) return;
        MissionsDone++;
        Score += 500 * Level;
        AddEnergy(25);
        Emit(GameEventType.Mission, 0, "Missão cumprida");
        Mission = Mission.Create(_random, kind);
    }

    private void End(bool finished)
    {
        Over = true;
        Finished = finished;
        Emit(finished ? GameEventType.Finished : GameEventType.GameOver);
    }
}
