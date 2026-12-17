using System.Text.Json;

public class MenuConfig
{
    public Dictionary<string, object> Rounds { get; set; } = new();
    public Dictionary<string, object> Choices { get; set; } = new();
    public Dictionary<string, object> Hints { get; set; } = new();
    public Dictionary<string, object> Difficulty { get; set; } = new();
    public Dictionary<string, object> Graphics { get; set; } = new();

    public static MenuConfig LoadFromFile(string filePath)
    {
        string fullPath = Path.GetFullPath(filePath);

        if (!File.Exists(fullPath))
        {
            throw new InvalidOperationException(
                $"Menu configuration file not found: '{fullPath}'. "
                + "Restore config/menu-options.json and make sure it is copied with the application.");
        }

        try
        {
            using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(fullPath));
            JsonElement root = jsonDocument.RootElement;

            return new MenuConfig
            {
                Rounds = ParseRequiredMenuSection(root, "rounds"),
                Choices = ParseRequiredMenuSection(root, "choices"),
                Hints = ParseRequiredMenuSection(root, "hints"),
                Difficulty = ParseRequiredMenuSection(root, "difficulty"),
                Graphics = ParseRequiredMenuSection(root, "graphics")
            };
        }
        catch (Exception ex) when (
            ex is JsonException
            or FormatException
            or OverflowException
            or IOException
            or UnauthorizedAccessException
            or InvalidOperationException)
        {
            throw new InvalidOperationException(
                $"Invalid menu configuration file '{fullPath}': {ex.Message} "
                + "Fix the JSON or restore a valid config/menu-options.json file.",
                ex);
        }
    }

    private static Dictionary<string, object> ParseRequiredMenuSection(
        JsonElement root,
        string sectionName)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty(sectionName, out JsonElement element)
            || element.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"Missing object section '{sectionName}'.");
        }

        Dictionary<string, object> section = ParseMenuSection(element);
        if (section.Count == 0)
        {
            throw new InvalidOperationException($"Section '{sectionName}' must contain at least one option.");
        }

        return section;
    }

    private static Dictionary<string, object> ParseMenuSection(JsonElement element)
    {
        var result = new Dictionary<string, object>();
        
        foreach (var property in element.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Number)
            {
                result[property.Name] = property.Value.GetInt32();
            }
            else if (property.Value.ValueKind == JsonValueKind.String)
            {
                result[property.Name] = property.Value.GetString() ?? "";
            }
            else
            {
                throw new InvalidOperationException(
                    $"Menu option '{property.Name}' must be a number or a string.");
            }
        }
        
        return result;
    }

    public static void SaveToFile(string filePath, MenuConfig config)
    {
        try
        {
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var options = new JsonSerializerOptions 
            { 
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            
            string jsonString = JsonSerializer.Serialize(new
            {
                rounds = config.Rounds,
                choices = config.Choices,
                hints = config.Hints,
                difficulty = config.Difficulty,
                graphics = config.Graphics
            }, options);
            
            File.WriteAllText(filePath, jsonString);
        }
        catch (Exception ex)
        {
            ConsoleHelper.PrintMessage($"Error saving menu config: {ex.Message}");
        }
    }

}