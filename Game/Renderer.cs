namespace Tetris.Game;

/// <summary>
/// Desenha tudo em unidades de célula. Cada peça é um azulejo com cor e geometria próprias,
/// de modo que dá para distinguir as peças mesmo sem diferenciar as cores.
/// </summary>
public sealed class Renderer
{
    private const int Ink = 0x0D1B33;
    private const int Line = 0x223556;
    private const int White = 0xFFFFFF;

    private static readonly (int Base, int Shape)[] Palette =
    [
        (0, 0),
        (0x35B8CC, 0xD8F4F4), // I
        (0xF5C02B, 0xFFF1BF), // O
        (0x8C5FD0, 0xD9C6F5), // T
        (0x2FA36B, 0xBDECCB), // S
        (0xE2512F, 0xFFC9B0), // Z
        (0x3466DD, 0xCBDCFF), // J
        (0xF08A2C, 0xFFE0B5), // L
        (0x5B6A84, 0x8493AC), // Lixo
    ];

    private static readonly string[] Logo =
    [
        "111.222.333.4444.5.666",
        ".1..2....3..4..4.5.6..",
        ".1..22...3..444..5.666",
        ".1..2....3..4.4..5...6",
        ".1..222..3..4..4.5.666",
    ];
    private static readonly Piece[] LogoPieces = [Piece.None, Piece.I, Piece.Z, Piece.O, Piece.J, Piece.L, Piece.S];
    public static readonly int LogoWidth = Logo[0].Length;

    private readonly Canvas _board = new("board", Engine.Width, Engine.Height - Engine.Hidden);
    private readonly Canvas _hold = new("hold", 4, 3);
    private readonly Canvas _logo = new("logo", LogoWidth, 5);
    private readonly Canvas[] _next = Enumerable.Range(0, 5).Select(i => new Canvas($"next{i}", 4, 3)).ToArray();
    private readonly List<Particle> _particles = [];
    private readonly Random _random = new();
    private double _shake, _clock;

    private struct Particle
    {
        public double X, Y, Vx, Vy, Life, Size;
        public int Color;
    }

    public void Reset()
    {
        _particles.Clear();
        _shake = 0;
    }

    public void Shake(double strength) => _shake = Math.Max(_shake, strength);

    /// <summary>Espalha cacos a partir das células que estão sendo destruídas.</summary>
    public void Burst(Engine engine)
    {
        foreach (var (x, y) in engine.Doomed)
        {
            if (y < Engine.Hidden) continue;
            for (var i = 0; i < 3 && _particles.Count < 240; i++)
                _particles.Add(new Particle
                {
                    X = x + _random.NextDouble(),
                    Y = y - Engine.Hidden + _random.NextDouble(),
                    Vx = (_random.NextDouble() - 0.5) * 9,
                    Vy = -_random.NextDouble() * 8,
                    Life = 0.5 + _random.NextDouble() * 0.4,
                    Size = 0.1 + _random.NextDouble() * 0.18,
                    Color = Palette[(int)engine.Board[x, y]].Base,
                });
        }
    }

    public void DrawBoard(Engine engine, double dt, bool showGhost, bool hidePieces)
    {
        _clock += dt;
        _shake = Math.Max(0, _shake - dt * 1.2);
        const int rows = Engine.Height - Engine.Hidden;

        _board.Rect(Ink, 1, 0, 0, Engine.Width, rows);
        if (_shake > 0)
            _board.Translate((_random.NextDouble() - 0.5) * _shake, (_random.NextDouble() - 0.5) * _shake);
        for (var x = 1; x < Engine.Width; x++) _board.Rect(Line, 0.6, x - 0.015, 0, 0.03, rows);
        for (var y = 1; y < rows; y++) _board.Rect(Line, 0.6, 0, y - 0.015, Engine.Width, 0.03);

        // Com o jogo pausado as peças somem, para a pausa não virar tempo extra de estudo.
        if (!hidePieces)
        {
            DrawStack(engine);
            if (!engine.Clearing && !engine.Over) DrawCurrent(engine, showGhost);
        }
        if (engine.SlowLeft > 0)
            _board.Outline(Palette[1].Base, 0.6 + 0.3 * Math.Sin(_clock * 6), 0.1, 0.1, Engine.Width - 0.2, rows - 0.2, 0.2);
        DrawParticles(dt);
        _board.Flush();
    }

    public void DrawSide(Engine engine)
    {
        DrawPreview(_hold, engine.Held, engine.HoldUsed ? 0.35 : 1);
        var i = 0;
        foreach (var piece in engine.Next) DrawPreview(_next[i++], piece, 1);
    }

    public void DrawLogo()
    {
        for (var y = 0; y < Logo.Length; y++)
            for (var x = 0; x < LogoWidth; x++)
                if (Logo[y][x] != '.')
                    Tile(_logo, LogoPieces[Logo[y][x] - '0'], x, y, 1);
        _logo.Flush();
    }

    private void DrawStack(Engine engine)
    {
        for (var y = Engine.Hidden; y < Engine.Height; y++)
        {
            for (var x = 0; x < Engine.Width; x++)
            {
                var piece = engine.Board[x, y];
                if (piece == Piece.None) continue;
                var row = y - Engine.Hidden;
                if (engine.Clearing && engine.Doomed.Contains((x, y)))
                {
                    // A linha se apaga do centro para as bordas.
                    var progress = engine.ClearProgress * 1.6 - Math.Abs(x - 4.5) / 9;
                    var size = 1 - Math.Clamp(progress, 0, 1);
                    _board.Rect(White, 0.95, x + (1 - size) / 2, row + (1 - size) / 2, size, size);
                    continue;
                }
                Tile(_board, piece, x, row, 1);
                DrawSpecial(engine.Specials[x, y], x, row);
            }
        }
    }

    private void DrawCurrent(Engine engine, bool showGhost)
    {
        var cells = Pieces.Cells(engine.Current, engine.Rotation);
        var color = Palette[(int)engine.Current].Base;
        if (showGhost)
        {
            var ghost = engine.GhostY() - Engine.Hidden;
            foreach (var (x, y) in cells)
            {
                _board.Rect(color, 0.16, engine.X + x + 0.04, ghost + y + 0.04, 0.92, 0.92);
                _board.Outline(color, 0.85, engine.X + x + 0.08, ghost + y + 0.08, 0.84, 0.84, 0.07);
            }
        }
        for (var i = 0; i < cells.Length; i++)
        {
            var x = engine.X + cells[i].X;
            var y = engine.Y + cells[i].Y - Engine.Hidden;
            Tile(_board, engine.Current, x, y, 1);
            if (engine.LockProgress > 0) _board.Rect(White, engine.LockProgress * 0.35, x, y, 1, 1);
            if (i == engine.SpecialIndex) DrawSpecial(engine.CurrentSpecial, x, y);
        }
    }

    private void DrawSpecial(Special special, double x, double y)
    {
        if (special == Special.None) return;
        var pulse = 0.36 + 0.04 * Math.Sin(_clock * 7);
        _board.Pie(Ink, 1, x + 0.5, y + 0.5, pulse + 0.06);
        switch (special)
        {
            case Special.Bomb:
                _board.Pie(0xFF6A45, 1, x + 0.47, y + 0.55, 0.22);
                _board.Polygon(0xFFE08A, 1, x + 0.56, y + 0.36, x + 0.72, y + 0.2, x + 0.7, y + 0.42);
                break;
            case Special.Bolt:
                _board.Polygon(0xFFE24A, 1, x + 0.58, y + 0.18, x + 0.3, y + 0.55, x + 0.48, y + 0.55,
                    x + 0.42, y + 0.84, x + 0.7, y + 0.44, x + 0.52, y + 0.44);
                break;
            case Special.Star:
                _board.Polygon(0x9BF0C0, 1, x + 0.5, y + 0.17, x + 0.59, y + 0.41, x + 0.83, y + 0.5,
                    x + 0.59, y + 0.59, x + 0.5, y + 0.83, x + 0.41, y + 0.59, x + 0.17, y + 0.5, x + 0.41, y + 0.41);
                break;
        }
    }

    private void DrawParticles(double dt)
    {
        for (var i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life -= dt;
            if (p.Life <= 0)
            {
                _particles.RemoveAt(i);
                continue;
            }
            p.Vy += 26 * dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            _particles[i] = p;
            _board.Rect(p.Color, Math.Min(1, p.Life * 3), p.X, p.Y, p.Size, p.Size);
        }
    }

    private static void DrawPreview(Canvas canvas, Piece piece, double alpha)
    {
        if (piece != Piece.None)
        {
            var cells = Pieces.Cells(piece, 0);
            var left = (4 - cells.Max(c => c.X) - cells.Min(c => c.X) - 1) / 2.0;
            var top = (3 - cells.Max(c => c.Y) - cells.Min(c => c.Y) - 1) / 2.0;
            foreach (var (x, y) in cells) Tile(canvas, piece, left + x, top + y, alpha);
        }
        canvas.Flush();
    }

    /// <summary>Um azulejo: base lisa e uma forma geométrica que muda de peça para peça.</summary>
    private static void Tile(Canvas c, Piece piece, double x, double y, double alpha)
    {
        const double m = 0.03;
        const double s = 1 - 2 * m;
        var (color, shape) = Palette[(int)piece];
        var (l, t) = (x + m, y + m);
        var (r, b) = (l + s, t + s);
        c.Rect(color, alpha, l, t, s, s);
        switch (piece)
        {
            case Piece.I:
                c.Pie(shape, alpha, l, b, s * 0.78, -Math.PI / 2, 0);
                c.Pie(color, alpha, l, b, s * 0.4, -Math.PI / 2, 0);
                break;
            case Piece.O:
                c.Pie(shape, alpha, x + 0.5, y + 0.5, 0.31);
                break;
            case Piece.T:
                c.Polygon(shape, alpha, l, b, x + 0.5, t + 0.2, r, b);
                break;
            case Piece.S:
                c.Pie(shape, alpha, l, t, s / 2, 0, Math.PI / 2);
                c.Pie(shape, alpha, r, b, s / 2, Math.PI, Math.PI * 1.5);
                break;
            case Piece.Z:
                c.Polygon(shape, alpha, l, t, l + s * 0.42, t, r, b - s * 0.42, r, b, r - s * 0.42, b, l, t + s * 0.42);
                break;
            case Piece.J:
                c.Pie(shape, alpha, x + 0.5, t, s / 2, 0, Math.PI);
                break;
            case Piece.L:
                c.Rect(shape, alpha, l, t + s * 0.2, s, s * 0.2);
                c.Rect(shape, alpha, l, t + s * 0.6, s, s * 0.2);
                break;
            case Piece.Garbage:
                c.Rect(shape, alpha, x + 0.38, y + 0.38, 0.24, 0.24);
                break;
        }
    }
}
