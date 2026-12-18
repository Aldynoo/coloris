using System.Reflection;
using System.Text.Json;

namespace Coloris.Core;

public abstract record Objective;

public sealed record ClearLines(int Count) : Objective;

public sealed record SurviveDrops(int Count) : Objective;

public sealed record ScoreTarget(int Target) : Objective;

public sealed record ClearCells(int Count) : Objective;

public sealed record ClearColor(ColorId Color, int Count) : Objective;

public sealed record StarGoals(int Score2, int Score3);

public sealed record CampaignLevel(
    int Id,
    string Title,
    int Tier,
    int ClearLen,
    int StartLevel,
    Objective Objective,
    PieceType[] PieceQueue,
    ColorId?[][]? Board,
    ColorId[] ColorPool,
    StarGoals Stars,
    string Hint);

public static class CampaignCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public static IReadOnlyList<CampaignLevel> Levels { get; } = Load();

    public static string Describe(Objective objective) => objective switch
    {
        ClearLines lines => $"Clear {lines.Count} lines",
        SurviveDrops drops => $"Survive {drops.Count} drops",
        ScoreTarget score => $"Score {score.Target}",
        ClearCells cells => $"Clear {cells.Count} cells",
        ClearColor color => $"Clear {color.Count} {Rules.Token(color.Color)}",
        _ => "",
    };

    private static List<CampaignLevel> Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("campaign-levels.json")
            ?? throw new InvalidOperationException("Campaign data was not embedded.");
        var file = JsonSerializer.Deserialize<CampaignFileDto>(stream, JsonOptions)
            ?? throw new InvalidOperationException("Campaign data is empty.");

        return file.Levels.Select(Map).ToList();
    }

    private static CampaignLevel Map(LevelDto dto)
    {
        ColorId?[][]? board = null;
        if (dto.Board.ValueKind == JsonValueKind.Array)
        {
            var rows = dto.Board.GetArrayLength();
            board = new ColorId?[rows][];
            var r = 0;
            foreach (var row in dto.Board.EnumerateArray())
            {
                var line = new ColorId?[Rules.Cols];
                var c = 0;
                foreach (var cell in row.EnumerateArray())
                {
                    if (c >= Rules.Cols)
                        break;
                    if (cell.ValueKind == JsonValueKind.String && Rules.TryParseColor(cell.GetString(), out var color))
                        line[c] = color;
                    c++;
                }

                board[r++] = line;
            }
        }

        return new CampaignLevel(
            dto.Id,
            dto.Title,
            dto.Tier,
            dto.ClearLen,
            dto.StartLevel,
            MapObjective(dto.Objective),
            dto.PieceQueue.Select(token => Enum.Parse<PieceType>(token)).ToArray(),
            board,
            dto.ColorPool.Where(token => Rules.TryParseColor(token, out _)).Select(token =>
            {
                Rules.TryParseColor(token, out var color);
                return color;
            }).ToArray(),
            new StarGoals(dto.Stars.Score2, dto.Stars.Score3),
            dto.Hint);
    }

    private static Objective MapObjective(JsonElement element)
    {
        var type = element.GetProperty("type").GetString();
        return type switch
        {
            "clear_lines" => new ClearLines(element.GetProperty("count").GetInt32()),
            "survive_drops" => new SurviveDrops(element.GetProperty("count").GetInt32()),
            "score" => new ScoreTarget(element.GetProperty("target").GetInt32()),
            "clear_cells" => new ClearCells(element.GetProperty("count").GetInt32()),
            "clear_color" => new ClearColor(
                Rules.TryParseColor(element.GetProperty("color").GetString(), out var color) ? color : ColorId.Teal,
                element.GetProperty("count").GetInt32()),
            _ => throw new InvalidOperationException($"Unknown objective '{type}'."),
        };
    }

    private sealed class CampaignFileDto
    {
        public int Version { get; set; }
        public List<LevelDto> Levels { get; set; } = [];
    }

    private sealed class LevelDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public int Tier { get; set; }
        public int ClearLen { get; set; }
        public int StartLevel { get; set; }
        public JsonElement Objective { get; set; }
        public List<string> PieceQueue { get; set; } = [];
        public JsonElement Board { get; set; }
        public List<string> ColorPool { get; set; } = [];
        public StarsDto Stars { get; set; } = new();
        public string Hint { get; set; } = "";
    }

    private sealed class StarsDto
    {
        public bool Complete { get; set; }
        public int Score2 { get; set; }
        public int Score3 { get; set; }
    }
}
