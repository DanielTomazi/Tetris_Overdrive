namespace Tetris.Game;

/// <summary>Jogador automático do modo demonstração: avalia todos os encaixes e escolhe o melhor.</summary>
public sealed class Bot(Engine engine)
{
    private const double Pace = 0.07;

    private double _timer;
    private int _plannedPiece = -1;
    private int _targetX, _targetRotation;

    public void Step(double dt)
    {
        if (engine.Over || engine.Clearing) return;
        _timer += dt;
        if (_timer < Pace) return;
        _timer = 0;

        if (_plannedPiece != engine.Pieces)
        {
            _plannedPiece = engine.Pieces;
            Plan();
            return;
        }

        if (engine.Energy >= 90 && engine.UsePower(Power.Slow)) return;
        if (engine.Rotation != _targetRotation && engine.Rotate(_targetRotation == 3 ? -1 : 1)) return;
        var dx = Math.Sign(_targetX - engine.X);
        if (dx != 0 && engine.Shift(dx)) return;
        engine.HardDrop();
    }

    private void Plan()
    {
        var best = double.MaxValue;
        for (var rotation = 0; rotation < 4; rotation++)
        {
            for (var x = -2; x < Engine.Width; x++)
            {
                var y = engine.Y;
                if (engine.Collides(engine.Current, rotation, x, y)) continue;
                while (!engine.Collides(engine.Current, rotation, x, y + 1)) y++;
                var cost = Evaluate(rotation, x, y);
                if (cost >= best) continue;
                best = cost;
                (_targetX, _targetRotation) = (x, rotation);
            }
        }
    }

    /// <summary>Custo do encaixe: altura, buracos e irregularidade pesam contra; linhas pesam a favor.</summary>
    private double Evaluate(int rotation, int px, int py)
    {
        var filled = new bool[Engine.Width, Engine.Height];
        for (var x = 0; x < Engine.Width; x++)
            for (var y = 0; y < Engine.Height; y++)
                filled[x, y] = engine.Board[x, y] != Piece.None;
        foreach (var (cx, cy) in Pieces.Cells(engine.Current, rotation))
            if (py + cy >= 0) filled[px + cx, py + cy] = true;

        var lines = 0;
        for (var y = 0; y < Engine.Height; y++)
        {
            var full = true;
            for (var x = 0; x < Engine.Width && full; x++) full = filled[x, y];
            if (full) lines++;
        }

        int total = 0, holes = 0, bumps = 0, previous = -1;
        for (var x = 0; x < Engine.Width; x++)
        {
            var top = 0;
            while (top < Engine.Height && !filled[x, top]) top++;
            var height = Engine.Height - top;
            for (var y = top; y < Engine.Height; y++)
                if (!filled[x, y]) holes++;
            total += height;
            if (previous >= 0) bumps += Math.Abs(height - previous);
            previous = height;
        }
        return total * 0.51 + holes * 0.9 + bumps * 0.18 - lines * 0.76;
    }
}
