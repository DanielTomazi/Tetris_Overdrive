namespace Tetris.Game;

/// <summary>Os sete tetrominós. O valor numérico é o mesmo gravado no tabuleiro.</summary>
public enum Piece : byte { None, I, O, T, S, Z, J, L, Garbage }

/// <summary>Formatos, rotações e tabela de "wall kicks" do Super Rotation System.</summary>
public static class Pieces
{
    private static readonly (int Size, (int X, int Y)[] Cells)[] Base =
    [
        (0, []),
        (4, [(0, 1), (1, 1), (2, 1), (3, 1)]), // I
        (2, [(0, 0), (1, 0), (0, 1), (1, 1)]), // O
        (3, [(1, 0), (0, 1), (1, 1), (2, 1)]), // T
        (3, [(1, 0), (2, 0), (0, 1), (1, 1)]), // S
        (3, [(0, 0), (1, 0), (1, 1), (2, 1)]), // Z
        (3, [(0, 0), (0, 1), (1, 1), (2, 1)]), // J
        (3, [(2, 0), (0, 1), (1, 1), (2, 1)]), // L
    ];

    private static readonly (int X, int Y)[][][] Rotations = Base.Select(BuildRotations).ToArray();

    // Deslocamentos por estado de rotação, com Y para cima. O kick é a diferença origem - destino.
    private static readonly (int X, int Y)[][] Offsets =
    [
        [(0, 0), (0, 0), (0, 0), (0, 0), (0, 0)],
        [(0, 0), (1, 0), (1, -1), (0, 2), (1, 2)],
        [(0, 0), (0, 0), (0, 0), (0, 0), (0, 0)],
        [(0, 0), (-1, 0), (-1, -1), (0, 2), (-1, 2)],
    ];

    private static readonly (int X, int Y)[] KickIA = [(0, 0), (-2, 0), (1, 0), (-2, -1), (1, 2)];
    private static readonly (int X, int Y)[] KickIB = [(0, 0), (-1, 0), (2, 0), (-1, 2), (2, -1)];

    public const int KickCount = 5;

    public static int Size(Piece piece) => Base[(int)piece].Size;

    public static (int X, int Y)[] Cells(Piece piece, int rotation) => Rotations[(int)piece][rotation];

    /// <summary>Deslocamento (já com Y para baixo) da tentativa <paramref name="index"/> ao girar.</summary>
    public static (int X, int Y) Kick(Piece piece, int from, int to, int index)
    {
        if (piece == Piece.O) return (0, 0);
        if (piece == Piece.I)
        {
            var (table, sign) = (from, to) switch
            {
                (0, 1) or (3, 2) => (KickIA, 1),
                (1, 0) or (2, 3) => (KickIA, -1),
                (1, 2) or (0, 3) => (KickIB, 1),
                _ => (KickIB, -1),
            };
            return (table[index].X * sign, -table[index].Y * sign);
        }

        var a = Offsets[from][index];
        var b = Offsets[to][index];
        return (a.X - b.X, -(a.Y - b.Y));
    }

    private static (int X, int Y)[][] BuildRotations((int Size, (int X, int Y)[] Cells) shape)
    {
        var result = new (int X, int Y)[4][];
        result[0] = shape.Cells;
        for (var r = 1; r < 4; r++)
            result[r] = result[r - 1].Select(c => (shape.Size - 1 - c.Y, c.X)).ToArray();
        return result;
    }
}
