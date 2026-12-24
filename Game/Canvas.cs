namespace Tetris.Game;

/// <summary>Acumula comandos de desenho e os envia ao navegador em uma única chamada.</summary>
public sealed class Canvas(string id, double width, double height)
{
    private double[] _data = new double[4096];
    private int _count;

    public void Rect(int color, double alpha, double x, double y, double w, double h) =>
        Write(0, color, alpha, x, y, w, h);

    public void Pie(int color, double alpha, double cx, double cy, double radius, double from = 0, double to = Math.Tau) =>
        Write(1, color, alpha, cx, cy, radius, from, to);

    public void Polygon(int color, double alpha, params ReadOnlySpan<double> points)
    {
        Write(2, color, alpha, points.Length / 2);
        Write(points);
    }

    public void Outline(int color, double alpha, double x, double y, double w, double h, double thickness) =>
        Write(3, color, alpha, x, y, w, h, thickness);

    public void Translate(double x, double y) => Write(4, 0, 1, x, y);

    public void Flush()
    {
        if (OperatingSystem.IsBrowser()) Bridge.Draw(id, width, height, _data.AsSpan(0, _count));
        _count = 0;
    }

    private void Write(params ReadOnlySpan<double> values)
    {
        if (_count + values.Length > _data.Length) Array.Resize(ref _data, _data.Length * 2);
        values.CopyTo(_data.AsSpan(_count));
        _count += values.Length;
    }
}
