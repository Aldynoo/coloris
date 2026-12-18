namespace Coloris.Core;

public sealed class ActivePiece
{
    public PieceType Type { get; set; }
    public int Rot { get; set; }
    public int Row { get; set; }
    public int Col { get; set; }
    public ColorId[] Colors { get; set; } = [];

    public ActivePiece Clone() => new()
    {
        Type = Type,
        Rot = Rot,
        Row = Row,
        Col = Col,
        Colors = Colors,
    };
}

public static class Shapes
{
    public static readonly (int R, int C)[][][] Table =
    [
        [
            [(1, 0), (1, 1), (1, 2), (1, 3)],
            [(0, 2), (1, 2), (2, 2), (3, 2)],
            [(2, 0), (2, 1), (2, 2), (2, 3)],
            [(0, 1), (1, 1), (2, 1), (3, 1)],
        ],
        [
            [(0, 1), (0, 2), (1, 1), (1, 2)],
            [(0, 1), (0, 2), (1, 1), (1, 2)],
            [(0, 1), (0, 2), (1, 1), (1, 2)],
            [(0, 1), (0, 2), (1, 1), (1, 2)],
        ],
        [
            [(0, 1), (1, 0), (1, 1), (1, 2)],
            [(0, 1), (1, 1), (1, 2), (2, 1)],
            [(1, 0), (1, 1), (1, 2), (2, 1)],
            [(0, 1), (1, 0), (1, 1), (2, 1)],
        ],
        [
            [(0, 1), (0, 2), (1, 0), (1, 1)],
            [(0, 1), (1, 1), (1, 2), (2, 2)],
            [(1, 1), (1, 2), (2, 0), (2, 1)],
            [(0, 0), (1, 0), (1, 1), (2, 1)],
        ],
        [
            [(0, 0), (0, 1), (1, 1), (1, 2)],
            [(0, 2), (1, 1), (1, 2), (2, 1)],
            [(1, 0), (1, 1), (2, 1), (2, 2)],
            [(0, 1), (1, 0), (1, 1), (2, 0)],
        ],
        [
            [(0, 0), (1, 0), (1, 1), (1, 2)],
            [(0, 1), (0, 2), (1, 1), (2, 1)],
            [(1, 0), (1, 1), (1, 2), (2, 2)],
            [(0, 1), (1, 1), (2, 0), (2, 1)],
        ],
        [
            [(0, 2), (1, 0), (1, 1), (1, 2)],
            [(0, 1), (1, 1), (2, 1), (2, 2)],
            [(1, 0), (1, 1), (1, 2), (2, 0)],
            [(0, 0), (0, 1), (1, 1), (2, 1)],
        ],
    ];

    public static readonly Dictionary<string, (int X, int Y)[]> KicksJlstz = new()
    {
        ["0>1"] = [(0, 0), (-1, 0), (-1, 1), (0, -2), (-1, -2)],
        ["1>0"] = [(0, 0), (1, 0), (1, -1), (0, 2), (1, 2)],
        ["1>2"] = [(0, 0), (1, 0), (1, -1), (0, 2), (1, 2)],
        ["2>1"] = [(0, 0), (-1, 0), (-1, 1), (0, -2), (-1, -2)],
        ["2>3"] = [(0, 0), (1, 0), (1, 1), (0, -2), (1, -2)],
        ["3>2"] = [(0, 0), (-1, 0), (-1, -1), (0, 2), (-1, 2)],
        ["3>0"] = [(0, 0), (-1, 0), (-1, -1), (0, 2), (-1, 2)],
        ["0>3"] = [(0, 0), (1, 0), (1, 1), (0, -2), (1, -2)],
    };

    public static readonly Dictionary<string, (int X, int Y)[]> KicksI = new()
    {
        ["0>1"] = [(0, 0), (-2, 0), (1, 0), (-2, -1), (1, 2)],
        ["1>0"] = [(0, 0), (2, 0), (-1, 0), (2, 1), (-1, -2)],
        ["1>2"] = [(0, 0), (-1, 0), (2, 0), (-1, 2), (2, -1)],
        ["2>1"] = [(0, 0), (1, 0), (-2, 0), (1, -2), (-2, 1)],
        ["2>3"] = [(0, 0), (2, 0), (-1, 0), (2, 1), (-1, -2)],
        ["3>2"] = [(0, 0), (-2, 0), (1, 0), (-2, -1), (1, 2)],
        ["3>0"] = [(0, 0), (1, 0), (-2, 0), (1, -2), (-2, 1)],
        ["0>3"] = [(0, 0), (-1, 0), (2, 0), (-1, 2), (2, -1)],
    };

    public static (int R, int C)[] Of(PieceType type, int rot) => Table[(int)type][rot];

    public static List<PlacedCell> CellPositions(ActivePiece piece)
    {
        var shape = Of(piece.Type, piece.Rot);
        var cells = new List<PlacedCell>(shape.Length);
        for (var i = 0; i < shape.Length; i++)
            cells.Add(new PlacedCell(piece.Row + shape[i].R, piece.Col + shape[i].C, piece.Colors[i]));
        return cells;
    }

    public static ActivePiece Create(PieceType type, int level, ModeId mode, Func<double> rng)
    {
        var count = PickWeighted(Rules.ColorCountWeights(level, mode), rng);
        var palette = PickColors(count, rng);
        return new ActivePiece
        {
            Type = type,
            Rot = 0,
            Row = 0,
            Col = type == PieceType.O ? 4 : 3,
            Colors = PaintCells(count, palette, rng),
        };
    }

    private static int PickWeighted((int one, int two, int three) weights, Func<double> rng)
    {
        var total = weights.one + weights.two + weights.three;
        var roll = rng() * total;
        if (roll < weights.one) return 1;
        roll -= weights.one;
        return roll < weights.two ? 2 : 3;
    }

    private static ColorId[] PickColors(int count, Func<double> rng)
    {
        var pool = Rules.Colors.ToArray();
        for (var i = pool.Length - 1; i > 0; i--)
        {
            var j = (int)Math.Floor(rng() * (i + 1));
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }

        return pool[..count];
    }

    private static ColorId[] PaintCells(int count, ColorId[] palette, Func<double> rng)
    {
        if (count == 1)
            return [palette[0], palette[0], palette[0], palette[0]];

        if (count == 2)
        {
            if (rng() < 0.35)
            {
                var major = rng() < 0.5 ? 0 : 1;
                return
                [
                    palette[major],
                    palette[major],
                    palette[major],
                    palette[1 - major],
                ];
            }

            return [palette[0], palette[0], palette[1], palette[1]];
        }

        var order = new[] { 0, 1, 2, 3 };
        for (var i = order.Length - 1; i > 0; i--)
        {
            var j = (int)Math.Floor(rng() * (i + 1));
            (order[i], order[j]) = (order[j], order[i]);
        }

        var painted = new[] { palette[0], palette[0], palette[0], palette[0] };
        painted[order[0]] = palette[0];
        painted[order[1]] = palette[0];
        painted[order[2]] = palette[1];
        painted[order[3]] = palette[2];
        return painted;
    }
}
