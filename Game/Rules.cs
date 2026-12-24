namespace Tetris.Game;

public enum Mode { Arcade, Classico, Sprint, Ultra, Sobrevivencia }

public enum Special : byte { None, Bomb, Bolt, Star }

public enum Power { Slow, Swap, Hammer }

public enum GameEventType
{
    Move, Rotate, Hold, SoftLanding, HardDrop, Lock, Clear, Explosion, Callout,
    LevelUp, Garbage, Warning, Power, Denied, Mission, GameOver, Finished,
}

public readonly record struct GameEvent(GameEventType Type, int Value = 0, string Text = "");

/// <summary>Textos e regras fixas de cada modo.</summary>
public sealed record ModeInfo(Mode Mode, string Name, string Summary, bool TimeRanked)
{
    public static readonly ModeInfo[] All =
    [
        new(Mode.Arcade, "Arcade", "Blocos especiais, poderes e missões", false),
        new(Mode.Classico, "Clássico", "Só você, as peças e a velocidade", false),
        new(Mode.Sprint, "Sprint", "Limpe 40 linhas no menor tempo", true),
        new(Mode.Ultra, "Ultra", "Máximo de pontos em 2 minutos", false),
        new(Mode.Sobrevivencia, "Sobrevivência", "O lixo sobe cada vez mais rápido", false),
    ];

    public static ModeInfo Of(Mode mode) => All[(int)mode];
}

public static class Powers
{
    public static readonly (Power Power, string Name, string Hint, int Cost)[] All =
    [
        (Power.Slow, "Câmera lenta", "Peças caem devagar por 10 s", 30),
        (Power.Swap, "Peça I", "Troca a peça atual por uma I", 40),
        (Power.Hammer, "Martelo", "Destrói as 3 linhas de baixo", 60),
    ];
}

public enum MissionKind { Lines, Double, Combo, Special, Tetris, HardDrop }

public sealed class Mission(MissionKind kind, int goal, string text)
{
    public MissionKind Kind { get; } = kind;
    public int Goal { get; } = goal;
    public string Text { get; } = text;
    public int Progress { get; set; }

    public static Mission Create(Random random, MissionKind? previous)
    {
        MissionKind kind;
        do kind = (MissionKind)random.Next(6); while (kind == previous);
        return kind switch
        {
            MissionKind.Lines => new(kind, 8, "Limpe 8 linhas"),
            MissionKind.Double => new(kind, 2, "Limpe 2 linhas juntas, 2 vezes"),
            MissionKind.Combo => new(kind, 2, "Faça um combo de 2"),
            MissionKind.Special => new(kind, 2, "Ative 2 blocos especiais"),
            MissionKind.Tetris => new(kind, 1, "Limpe 4 linhas de uma vez"),
            _ => new(kind, 12, "Use a queda rápida 12 vezes"),
        };
    }
}
