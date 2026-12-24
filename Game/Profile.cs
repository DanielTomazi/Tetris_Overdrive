using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tetris.Game;

public sealed class Settings
{
    public int Music { get; set; } = 5;
    public int Effects { get; set; } = 7;
    public bool Ghost { get; set; } = true;
    public bool Vibrate { get; set; } = true;
    public bool TouchButtons { get; set; } = true;
    public bool Motion { get; set; } = true;
    public string Theme { get; set; } = "azulejo";
    public int Speed { get; set; } = 1;
}

public sealed record Record(long Score, int Lines, int Level, double Time, DateTime Date);

public sealed class Stats
{
    public int Games { get; set; }
    public int Lines { get; set; }
    public int Pieces { get; set; }
    public int Tetrises { get; set; }
    public int TSpins { get; set; }
    public int BestCombo { get; set; }
    public double Time { get; set; }
}

public sealed record Achievement(string Id, string Name, string Hint, Func<Engine, Stats, bool> Earned)
{
    public static readonly Achievement[] All =
    [
        new("first", "Primeiro azulejo", "Limpe sua primeira linha", (e, _) => e.Lines >= 1),
        new("tetris", "Quatro de uma vez", "Limpe 4 linhas com uma peça", (e, _) => e.Tetrises >= 1),
        new("tspin", "Encaixe torto", "Faça um T-Spin", (e, _) => e.TSpins >= 1),
        new("combo", "Embalado", "Chegue a um combo de 5", (e, _) => e.MaxCombo >= 5),
        new("perfect", "Parede limpa", "Esvazie o tabuleiro", (e, _) => e.PerfectClears >= 1),
        new("special", "Pavio curto", "Ative 5 blocos especiais em uma partida", (e, _) => e.SpecialsTriggered >= 5),
        new("power", "Caixa de ferramentas", "Use 3 poderes em uma partida", (e, _) => e.PowersUsed >= 3),
        new("mission", "Empreiteiro", "Cumpra 5 missões em uma partida", (e, _) => e.MissionsDone >= 5),
        new("level10", "Mestre de obras", "Alcance o nível 10", (e, _) => e.Level >= 10),
        new("sprint", "Contra o relógio", "Termine o Sprint em menos de 2 minutos",
            (e, _) => e is { Mode: Mode.Sprint, Finished: true, Time: < 120 }),
        new("survivor", "Casca grossa", "Resista 3 minutos na Sobrevivência",
            (e, _) => e is { Mode: Mode.Sobrevivencia, Time: >= 180 }),
        new("veteran", "Painel completo", "Some 500 linhas no total", (e, s) => s.Lines + e.Lines >= 500),
    ];
}

[JsonSerializable(typeof(Profile))]
internal sealed partial class ProfileJson : JsonSerializerContext;

/// <summary>Preferências, recordes e conquistas, guardados no próprio navegador.</summary>
public sealed class Profile
{
    private const string Key = "tetris.profile";
    private const int RankingSize = 5;

    public Settings Settings { get; set; } = new();
    public Stats Stats { get; set; } = new();
    public Dictionary<string, List<Record>> Rankings { get; set; } = [];
    public HashSet<string> Achievements { get; set; } = [];

    public static Profile Load()
    {
        try
        {
            var json = Bridge.Load(Key);
            return json is null ? new() : JsonSerializer.Deserialize(json, ProfileJson.Default.Profile) ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    public void Save() => Bridge.Save(Key, JsonSerializer.Serialize(this, ProfileJson.Default.Profile));

    public IReadOnlyList<Record> Ranking(Mode mode) => Rankings.GetValueOrDefault(mode.ToString()) ?? [];

    /// <summary>Registra a partida e devolve a posição no ranking (1 é o topo), ou zero se ficou fora.</summary>
    public int Register(Engine engine)
    {
        Stats.Games++;
        Stats.Lines += engine.Lines;
        Stats.Pieces += engine.Pieces;
        Stats.Tetrises += engine.Tetrises;
        Stats.TSpins += engine.TSpins;
        Stats.BestCombo = Math.Max(Stats.BestCombo, engine.MaxCombo);
        Stats.Time += engine.Time;

        var position = 0;
        // Sprint abandonado no meio não tem tempo válido para comparar.
        if (engine.Score > 0 && (engine.Mode != Mode.Sprint || engine.Finished))
        {
            var record = new Record(engine.Score, engine.Lines, engine.Level, engine.Time, DateTime.Now);
            var list = Ranking(engine.Mode).Append(record);
            var sorted = (ModeInfo.Of(engine.Mode).TimeRanked
                ? list.OrderBy(r => r.Time)
                : list.OrderByDescending(r => r.Score)).Take(RankingSize).ToList();
            Rankings[engine.Mode.ToString()] = sorted;
            position = sorted.IndexOf(record) + 1;
        }
        Save();
        return position;
    }

    /// <summary>Libera e devolve as conquistas alcançadas agora.</summary>
    public List<Achievement> Unlock(Engine engine)
    {
        var earned = Achievement.All.Where(a => !Achievements.Contains(a.Id) && a.Earned(engine, Stats)).ToList();
        foreach (var achievement in earned) Achievements.Add(achievement.Id);
        if (earned.Count > 0) Save();
        return earned;
    }
}
