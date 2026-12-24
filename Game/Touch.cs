namespace Tetris.Game;

/// <summary>
/// Gestos no tabuleiro: arrastar move, tocar gira, arrastar para baixo acelera,
/// deslizar rápido para baixo derruba e deslizar para cima guarda a peça.
/// </summary>
public sealed class Touch
{
    private const double StepSize = 0.85;

    private double _startX, _startY, _anchorX, _startTime;
    private bool _moved;

    public void Handle(Engine engine, int phase, double x, double y, double time)
    {
        switch (phase)
        {
            case 0:
                (_startX, _startY, _anchorX, _startTime, _moved) = (x, y, x, time, false);
                break;

            case 1:
                while (Math.Abs(x - _anchorX) >= StepSize)
                {
                    var direction = Math.Sign(x - _anchorX);
                    _anchorX += direction * StepSize;
                    _moved = true;
                    engine.Shift(direction);
                }
                engine.SoftDrop = !_moved && y - _startY > 1.2 && time - _startTime > 0.2;
                break;

            case 2:
                var held = engine.SoftDrop;
                engine.SoftDrop = false;
                var (dx, dy, elapsed) = (x - _startX, y - _startY, time - _startTime);
                if (held || _moved || elapsed > 0.35) break;
                if (Math.Abs(dy) > 1.5 && Math.Abs(dy) > Math.Abs(dx))
                {
                    if (dy > 0) engine.HardDrop();
                    else engine.Hold();
                }
                else if (Math.Abs(dx) < 0.6 && Math.Abs(dy) < 0.6)
                {
                    engine.Rotate(1);
                }
                break;
        }
    }
}
