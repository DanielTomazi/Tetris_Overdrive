namespace Tetris.Game;

public static class Format
{
    public static string Number(long value)
    {
        var text = value.ToString();
        for (var i = text.Length - 3; i > 0; i -= 3) text = text.Insert(i, ".");
        return text;
    }

    public static string Time(double seconds) =>
        $"{(int)seconds / 60}:{(int)seconds % 60:00},{(int)(seconds * 10) % 10}";

    public static string Hours(double seconds) =>
        seconds < 3600 ? $"{(int)seconds / 60} min" : $"{(int)seconds / 3600} h {(int)seconds / 60 % 60} min";

    public static string Best(Mode mode, Record record) =>
        ModeInfo.Of(mode).TimeRanked ? Time(record.Time) : Number(record.Score);
}
