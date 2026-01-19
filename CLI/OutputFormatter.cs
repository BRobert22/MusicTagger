namespace MusicTagger.CLI;

public static class OutputFormatter
{
    public static void PrintHeader(string title)
    {
        Console.WriteLine($"\n=== {title} ===\n");
    }

    public static void PrintSection(string title)
    {
        Console.WriteLine($"\n{title}");
    }

    public static void PrintSummary(string title, Dictionary<string, object> values)
    {
        Console.WriteLine("\n" + new string('═', 60));
        Console.WriteLine($"{"",20}{title}");
        Console.WriteLine(new string('═', 60));

        foreach (var kvp in values)
        {
            Console.WriteLine($"{kvp.Key,-22} {kvp.Value}");
        }

        Console.WriteLine(new string('═', 60));
    }

    public static void PrintProgress(int current, int total, string fileName)
    {
        Console.WriteLine($"\n[{current}/{total}] {fileName}");
    }

    public static void PrintProgressWithETA(int current, int total, TimeSpan eta, double successRate, string fileName)
    {
        Console.WriteLine($"\n━━━ [{current}/{total}] - ETA: {FormatETA(eta)} - Taxa de sucesso: {successRate:F1}% ━━━");
        Console.WriteLine($"📁 {fileName}");
    }

    public static void PrintSuccess(string message)
    {
        Console.WriteLine($"✓ {message}");
    }

    public static void PrintError(string message)
    {
        Console.WriteLine($"❌ {message}");
    }

    public static void PrintWarning(string message)
    {
        Console.WriteLine($"⚠ {message}");
    }

    public static void PrintInfo(string message, int indent = 0)
    {
        var indentStr = new string(' ', indent);
        Console.WriteLine($"{indentStr}{message}");
    }

    public static void PrintMatchInfo(string matchType, string searchTerm, Dictionary<string, string?> metadata)
    {
        Console.WriteLine($"  Match encontrado ({matchType})");
        Console.WriteLine($"  Arquivo buscado como: '{searchTerm}'");

        foreach (var kvp in metadata)
        {
            if (!string.IsNullOrWhiteSpace(kvp.Value))
            {
                Console.WriteLine($"  {kvp.Key}: {kvp.Value}");
            }
        }
    }

    public static void PrintNoMatch(string fileName, string searchTerm)
    {
        Console.WriteLine($"⊘ Sem match: {fileName} (buscado como: '{searchTerm}')");
    }

    public static string FormatETA(TimeSpan eta)
    {
        if (eta.TotalHours >= 1)
            return $"{(int)eta.TotalHours}h {eta.Minutes}m";
        if (eta.TotalMinutes >= 1)
            return $"{(int)eta.TotalMinutes}m {eta.Seconds}s";
        return $"{(int)eta.TotalSeconds}s";
    }

    public static string FormatFileSize(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB" };
        double len = bytes;
        int order = 0;

        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }

        return $"{len:0.##} {sizes[order]}";
    }

    public static void PrintLoudnessInfo(double inputI, double inputLra, double inputTp, int indent = 2)
    {
        var indentStr = new string(' ', indent);
        Console.WriteLine($"{indentStr}📊 LUFS atual: {inputI:F1} | LRA: {inputLra:F1} | True Peak: {inputTp:F1} dBTP");
    }

    public static void PrintAdjustmentNeeded(double adjustment, int indent = 2)
    {
        var indentStr = new string(' ', indent);
        Console.WriteLine($"{indentStr}🎚 Ajuste necessário: {adjustment:+0.0;-0.0} LUFS");
    }
}
