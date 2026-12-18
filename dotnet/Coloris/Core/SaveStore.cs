using System.Text.Json;

namespace Coloris.Core;

public sealed class SaveData
{
    public int HighEndless { get; set; }
    public int HighNightmare { get; set; }
    public int CampaignUnlocked { get; set; } = 1;
    public Dictionary<int, int> CampaignStars { get; set; } = [];
    public SaveSettings Settings { get; set; } = new();
}

public sealed class SaveSettings
{
    public bool Mute { get; set; }
}

public static class SaveStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Coloris",
        "save.json");

    public static SaveData Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return new SaveData();

            var raw = File.ReadAllText(FilePath);
            var data = JsonSerializer.Deserialize<SaveData>(raw, JsonOptions) ?? new SaveData();
            data.Settings ??= new SaveSettings();
            data.CampaignStars ??= [];
            if (data.CampaignUnlocked < 1)
                data.CampaignUnlocked = 1;
            return data;
        }
        catch
        {
            return new SaveData();
        }
    }

    public static SaveData Update(SaveData current, Action<SaveData> patch)
    {
        patch(current);
        var dir = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(current, JsonOptions));
        return current;
    }
}
