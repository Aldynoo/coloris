namespace Coloris.Core;

public enum ColorId
{
    Teal,
    Coral,
    Amber,
    Mint,
    Sky,
}

public enum PieceType
{
    I,
    O,
    T,
    S,
    Z,
    J,
    L,
}

public enum ModeId
{
    Endless,
    Nightmare,
    Campaign,
}

public static class Rules
{
    public const int Cols = 10;
    public const int Rows = 20;
    public const int HiddenRows = 2;
    public const int TotalRows = Rows + HiddenRows;
    public const int LockDelayMs = 500;
    public const int DasMs = 160;
    public const int ArrMs = 40;

    public const int SoftDropScore = 1;
    public const int HardDropScore = 2;
    public const int ClearBase = 100;
    public const double CascadeMult = 1.5;
    public const int CellBonus = 12;

    public static readonly ColorId[] Colors = [ColorId.Teal, ColorId.Coral, ColorId.Amber, ColorId.Mint, ColorId.Sky];
    public static readonly PieceType[] PieceTypes = [PieceType.I, PieceType.O, PieceType.T, PieceType.S, PieceType.Z, PieceType.J, PieceType.L];

    public static int ClearLen(ModeId mode) => mode switch
    {
        ModeId.Nightmare => 8,
        _ => 7,
    };

    public static int DropIntervalMs(int level)
    {
        var l = Math.Max(1, Math.Min(level, 20));
        return (int)Math.Round(800 * Math.Pow(0.88, l - 1), MidpointRounding.AwayFromZero);
    }

    public static (int one, int two, int three) ColorCountWeights(int level, ModeId mode)
    {
        if (mode == ModeId.Nightmare)
            return level <= 6 ? (15, 70, 15) : (0, 50, 50);

        if (level <= 6) return (75, 25, 0);
        if (level <= 12) return (15, 70, 15);
        return (0, 50, 50);
    }

    public static int LevelFromLines(int linesCleared) => linesCleared / 8 + 1;

    public static string Token(ColorId color) => color switch
    {
        ColorId.Teal => "teal",
        ColorId.Coral => "coral",
        ColorId.Amber => "amber",
        ColorId.Mint => "mint",
        ColorId.Sky => "sky",
        _ => "teal",
    };

    public static bool TryParseColor(string? token, out ColorId color)
    {
        switch (token)
        {
            case "teal": color = ColorId.Teal; return true;
            case "coral": color = ColorId.Coral; return true;
            case "amber": color = ColorId.Amber; return true;
            case "mint": color = ColorId.Mint; return true;
            case "sky": color = ColorId.Sky; return true;
            default: color = ColorId.Teal; return false;
        }
    }

    public static Func<double> Mulberry32(uint seed)
    {
        var a = seed;
        return () =>
        {
            var t = a += 0x6D2B79F5;
            t = (uint)((int)(t ^ (t >> 15)) * (int)(t | 1));
            t ^= t + (uint)((int)(t ^ (t >> 7)) * (int)(t | 61));
            return (t ^ (t >> 14)) / 4294967296.0;
        };
    }
}
