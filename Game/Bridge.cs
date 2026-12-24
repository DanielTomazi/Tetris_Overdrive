using System.Runtime.InteropServices.JavaScript;

namespace Tetris.Game;

/// <summary>
/// Única fronteira com o navegador. O JavaScript só repassa eventos e executa ordens;
/// toda decisão (regras, desenho, som, gestos) acontece em C#.
/// </summary>
public static partial class Bridge
{
    private const string Module = "bridge";

    public static event Action<double>? Frame;
    public static event Action? Blurred;
    public static event Action<int, double, double, double>? Pointer;
    public static Func<string, bool, bool>? Key { get; set; }

    public static async Task LoadAsync()
    {
        await JSHost.ImportAsync(Module, "../js/bridge.js");
        await Start();
    }

    [JSImport("start", Module)]
    private static partial Task Start();

    [JSImport("draw", Module)]
    public static partial void Draw(string canvasId, double width, double height,
        [JSMarshalAs<JSType.MemoryView>] Span<double> commands);

    [JSImport("tone", Module)]
    public static partial void Tone(double frequency, double duration, double volume, string wave, double delay, double glide);

    [JSImport("noise", Module)]
    public static partial void Noise(double duration, double volume, double cutoff);

    [JSImport("vibrate", Module)]
    public static partial void Vibrate(int milliseconds);

    [JSImport("load", Module)]
    public static partial string? Load(string key);

    [JSImport("save", Module)]
    public static partial void Save(string key, string value);

    [JSImport("setTheme", Module)]
    public static partial void SetTheme(string theme);

    [JSExport]
    internal static void OnFrame(double seconds) => Frame?.Invoke(seconds);

    [JSExport]
    internal static bool OnKey(string code, bool down) => Key?.Invoke(code, down) ?? false;

    [JSExport]
    internal static void OnBlur() => Blurred?.Invoke();

    /// <summary>Fase 0 = toque iniciado, 1 = movimento, 2 = fim. Coordenadas em células do tabuleiro.</summary>
    [JSExport]
    internal static void OnPointer(int phase, double x, double y, double seconds) =>
        Pointer?.Invoke(phase, x, y, seconds);
}
