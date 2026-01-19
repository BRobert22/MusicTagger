namespace MusicTagger.CLI;

public class CommandLineParser
{
    public class MetadataOptions
    {
        public string ExcelPath { get; set; } = string.Empty;
        public string MusicFolder { get; set; } = string.Empty;
        public bool DryRun { get; set; }
        public bool DownloadArtwork { get; set; }
    }

    public class NormalizationOptions
    {
        public string MusicFolder { get; set; } = string.Empty;
        public double TargetLufs { get; set; } = -14.0;
        public double LoudnessRange { get; set; } = 11.0;
        public double TruePeak { get; set; } = -1.5;
        public string OutputFolder { get; set; } = string.Empty;
        public bool DryRun { get; set; }
        public bool SkipIfClose { get; set; }
        public bool OnePass { get; set; }
        public bool SingleThread { get; set; }
        public int MaxThreads { get; set; }
    }

    public enum CommandType
    {
        Unknown,
        UpdateMetadata,
        NormalizeLoudness
    }

    public static (CommandType command, object? options, string? error) Parse(string[] args)
    {
        if (args.Length == 0)
        {
            return (CommandType.Unknown, null, "Nenhum argumento fornecido");
        }

        // Check for normalize-loudness command
        if (args[0] == "normalize-loudness")
        {
            if (args.Length < 2)
            {
                return (CommandType.Unknown, null, "Pasta de música não especificada para normalização");
            }

            var options = ParseNormalizationOptions(args);
            return (CommandType.NormalizeLoudness, options, null);
        }

        // Otherwise, assume metadata update command
        if (args.Length < 2)
        {
            return (CommandType.Unknown, null, "Planilha Excel e pasta de música são obrigatórios");
        }

        var metadataOptions = ParseMetadataOptions(args);
        return (CommandType.UpdateMetadata, metadataOptions, null);
    }

    private static MetadataOptions ParseMetadataOptions(string[] args)
    {
        var options = new MetadataOptions
        {
            ExcelPath = args[0],
            MusicFolder = args[1]
        };

        for (int i = 2; i < args.Length; i++)
        {
            switch (args[i].ToLower())
            {
                case "--dry-run":
                    options.DryRun = true;
                    break;
                case "--download-artwork":
                    options.DownloadArtwork = true;
                    break;
            }
        }

        return options;
    }

    private static NormalizationOptions ParseNormalizationOptions(string[] args)
    {
        var options = new NormalizationOptions
        {
            MusicFolder = args[1],
            TargetLufs = -14.0,
            LoudnessRange = 11.0,
            TruePeak = -1.5,
            SingleThread = false,
            MaxThreads = 0
        };

        for (int i = 2; i < args.Length; i++)
        {
            switch (args[i].ToLower())
            {
                case "--lufs":
                    if (i + 1 < args.Length && double.TryParse(args[i + 1], out var lufs))
                    {
                        options.TargetLufs = lufs;
                        i++;
                    }
                    break;
                case "--lra":
                    if (i + 1 < args.Length && double.TryParse(args[i + 1], out var lra))
                    {
                        options.LoudnessRange = lra;
                        i++;
                    }
                    break;
                case "--tp":
                    if (i + 1 < args.Length && double.TryParse(args[i + 1], out var tp))
                    {
                        options.TruePeak = tp;
                        i++;
                    }
                    break;
                case "--output":
                    if (i + 1 < args.Length)
                    {
                        options.OutputFolder = args[i + 1];
                        i++;
                    }
                    break;
                case "--dry-run":
                    options.DryRun = true;
                    break;
                case "--skip-if-close":
                    options.SkipIfClose = true;
                    break;
                case "--one-pass":
                    options.OnePass = true;
                    break;
                case "--single-thread":
                    options.SingleThread = true;
                    break;
                case "--threads":
                    if (i + 1 < args.Length && int.TryParse(args[i + 1], out var threads))
                    {
                        options.MaxThreads = threads;
                        i++;
                    }
                    break;
            }
        }

        return options;
    }

    public static void PrintUsage()
    {
        Console.WriteLine("=== Music Tagger - Uso ===\n");
        Console.WriteLine("Modo 1: Atualizar Metadados");
        Console.WriteLine("  dotnet run -- <planilha.xlsx> <pasta-musicas> [--dry-run] [--download-artwork]\n");
        Console.WriteLine("Modo 2: Normalizar Loudness (LUFS)");
        Console.WriteLine("  dotnet run -- normalize-loudness <pasta-musicas> [opções]\n");
        Console.WriteLine("Opções de Normalização:");
        Console.WriteLine("  --lufs <valor>         LUFS alvo (padrão: -14)");
        Console.WriteLine("  --lra <valor>          Loudness Range (padrão: 11)");
        Console.WriteLine("  --tp <valor>           True Peak em dBTP (padrão: -1.5)");
        Console.WriteLine("  --output <pasta>       Pasta de saída");
        Console.WriteLine("  --dry-run              Simular sem processar");
        Console.WriteLine("  --skip-if-close        Pular arquivos já normalizados");
        Console.WriteLine("  --one-pass             Usar 1 pass (rápido)");
        Console.WriteLine("  --single-thread        Processar em thread única");
        Console.WriteLine("  --threads <n>          Número de threads (padrão: auto)");
    }
}
