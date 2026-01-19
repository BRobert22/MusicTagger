using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Globalization;
using MusicTagger.CLI;

namespace MusicTagger;

public class LoudnessNormalizer
{
    public class NormalizationOptions
    {
        public double TargetLufs { get; set; } = -14.0;
        public double LoudnessRange { get; set; } = 11.0;
        public double TruePeak { get; set; } = -1.5;
        public string OutputFolder { get; set; } = string.Empty;
        public bool DryRun { get; set; } = false;
        public bool SkipIfClose { get; set; } = false;
        public bool OnePass { get; set; } = false;
        public bool SingleThread { get; set; } = false;
        public int MaxThreads { get; set; } = 0; // 0 = auto-detect
    }

    public class LoudnessAnalysis
    {
        public double InputI { get; set; }
        public double InputTp { get; set; }
        public double InputLra { get; set; }
        public double InputThresh { get; set; }
        public double TargetOffset { get; set; }
    }

    private static string? _ffmpegPath = null;

    public static string? GetFFmpegPath()
    {
        if (_ffmpegPath != null)
            return _ffmpegPath;

        // Try common locations
        var commonPaths = new[]
        {
            "ffmpeg",
            "ffmpeg.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ffmpeg", "bin", "ffmpeg.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "ffmpeg", "bin", "ffmpeg.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet", "Packages", "Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe", "ffmpeg-7.1-full_build", "bin", "ffmpeg.exe"),
            @"C:\ffmpeg\bin\ffmpeg.exe",
            @"C:\Program Files\ffmpeg\bin\ffmpeg.exe"
        };

        foreach (var path in commonPaths)
        {
            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = path,
                        Arguments = "-version",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                process.WaitForExit();

                if (process.ExitCode == 0)
                {
                    _ffmpegPath = path;
                    return path;
                }
            }
            catch
            {
                continue;
            }
        }

        return null;
    }

    public static bool CheckFFmpegAvailable()
    {
        var path = GetFFmpegPath();
        return path != null;
    }

    public static async Task<LoudnessAnalysis?> AnalyzeLoudness(string filePath)
    {
        var ffmpegPath = GetFFmpegPath();
        if (ffmpegPath == null)
        {
            Console.WriteLine("  ❌ FFmpeg não encontrado");
            return null;
        }

        try
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = ffmpegPath,
                    Arguments = $"-i \"{filePath}\" -af loudnorm=I=-14:TP=-1.5:LRA=11:print_format=json -f null -",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();

            var stderr = await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();

            if (process.ExitCode != 0)
            {
                Console.WriteLine($"  ❌ FFmpeg retornou erro ao analisar arquivo");
                return null;
            }

            // Parse JSON output from stderr
            var jsonMatch = Regex.Match(stderr, @"\{[^}]*""input_i""[^}]*\}", RegexOptions.Singleline);
            if (!jsonMatch.Success)
            {
                Console.WriteLine("  ❌ Não foi possível encontrar dados LUFS no output do FFmpeg");
                return null;
            }

            try
            {
                var json = jsonMatch.Value;
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                return new LoudnessAnalysis
                {
                    InputI = double.Parse(root.GetProperty("input_i").GetString()!, CultureInfo.InvariantCulture),
                    InputTp = double.Parse(root.GetProperty("input_tp").GetString()!, CultureInfo.InvariantCulture),
                    InputLra = double.Parse(root.GetProperty("input_lra").GetString()!, CultureInfo.InvariantCulture),
                    InputThresh = double.Parse(root.GetProperty("input_thresh").GetString()!, CultureInfo.InvariantCulture),
                    TargetOffset = double.Parse(root.GetProperty("target_offset").GetString()!, CultureInfo.InvariantCulture)
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  ❌ Erro ao parsear dados LUFS: {ex.Message}");
                return null;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  ❌ Erro ao executar FFmpeg: {ex.Message}");
            return null;
        }
    }

    public static async Task<bool> NormalizeFile(
        string inputPath,
        string outputPath,
        LoudnessAnalysis analysis,
        NormalizationOptions options)
    {
        try
        {
            var ffmpegPath = GetFFmpegPath();
            if (ffmpegPath == null)
            {
                Console.WriteLine("  ❌ FFmpeg não encontrado");
                return false;
            }

            var loudnormFilter = string.Format(CultureInfo.InvariantCulture,
                "loudnorm=I={0}:TP={1}:LRA={2}",
                options.TargetLufs, options.TruePeak, options.LoudnessRange);

            if (!options.OnePass)
            {
                // Two-pass normalization (more accurate)
                loudnormFilter += string.Format(CultureInfo.InvariantCulture,
                    ":measured_I={0}:measured_TP={1}:measured_LRA={2}:measured_thresh={3}:offset={4}:linear=true:print_format=summary",
                    analysis.InputI, analysis.InputTp, analysis.InputLra, analysis.InputThresh, analysis.TargetOffset);
            }

            // Determine output codec based on file extension
            var extension = Path.GetExtension(inputPath).ToLower();
            string codecArgs = extension == ".mp3"
                ? "-c:a libmp3lame -b:a 256k -vn"
                : "-c:a aac -b:a 256k -vn";

            var arguments = $"-i \"{inputPath}\" -af \"{loudnormFilter}\" {codecArgs} -y \"{outputPath}\"";

            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = ffmpegPath,
                    Arguments = arguments,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            var stderr = await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();

            if (process.ExitCode != 0)
            {
                Console.WriteLine($"  ❌ Erro ao normalizar arquivo");
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  ❌ Erro ao normalizar: {ex.Message}");
            return false;
        }
    }

    public static async Task<int> ProcessFolder(string folderPath, NormalizationOptions options)
    {
        var ffmpegPath = GetFFmpegPath();
        if (ffmpegPath == null)
        {
            Console.WriteLine("❌ Erro: FFmpeg não encontrado");
            Console.WriteLine("\nPara instalar o FFmpeg:");
            Console.WriteLine("  Windows: winget install Gyan.FFmpeg");
            Console.WriteLine("           ou baixe em https://ffmpeg.org e adicione ao PATH");
            Console.WriteLine("  macOS: brew install ffmpeg");
            Console.WriteLine("  Linux: sudo apt install ffmpeg");
            Console.WriteLine("\nLocais verificados:");
            Console.WriteLine("  - PATH do sistema");
            Console.WriteLine("  - C:\\Program Files\\ffmpeg\\bin\\");
            Console.WriteLine("  - C:\\ffmpeg\\bin\\");
            Console.WriteLine("  - Pasta de instalação do WinGet");
            Console.WriteLine("\nApós instalar, reinicie o terminal e tente novamente.");
            return 0;
        }

        Console.WriteLine($"✓ FFmpeg encontrado: {ffmpegPath}\n");

        // Setup output folder
        var outputFolder = string.IsNullOrEmpty(options.OutputFolder)
            ? Path.Combine(folderPath, "normalized")
            : options.OutputFolder;

        if (!options.DryRun && !Directory.Exists(outputFolder))
            Directory.CreateDirectory(outputFolder);

        // Find M4A and MP3 files
        var audioExtensions = new[] { "*.m4a", "*.mp3" };
        var audioFiles = audioExtensions
            .SelectMany(ext => Directory.GetFiles(folderPath, ext, SearchOption.TopDirectoryOnly))
            .ToList();

        // Determine thread count
        int maxThreads = options.SingleThread ? 1 :
                        (options.MaxThreads > 0 ? options.MaxThreads : Environment.ProcessorCount);

        Console.WriteLine($"Encontrados {audioFiles.Count} arquivos de áudio (M4A e MP3)");
        Console.WriteLine($"LUFS alvo: {options.TargetLufs} | LRA: {options.LoudnessRange} | True Peak: {options.TruePeak} dBTP");
        Console.WriteLine($"Modo: {(options.OnePass ? "1-pass (rápido)" : "2-pass (preciso)")}");
        Console.WriteLine($"Threads: {maxThreads} {(options.SingleThread ? "(single-thread)" : $"(CPU: {Environment.ProcessorCount} cores)")}");

        if (options.DryRun)
            Console.WriteLine("⚠ MODO DRY-RUN - Nenhum arquivo será processado\n");
        else
            Console.WriteLine($"Pasta de saída: {outputFolder}\n");

        int processedCount = 0;
        int skippedCount = 0;
        int errorCount = 0;
        int currentIndex = 0;
        var startTime = DateTime.Now;
        var lockObj = new object();

        // Process files with parallelism
        var semaphore = new SemaphoreSlim(maxThreads, maxThreads);
        var tasks = audioFiles.Select(async (file, index) =>
        {
            await semaphore.WaitAsync();
            try
            {
                var fileName = Path.GetFileName(file);
                int fileIndex;

                lock (lockObj)
                {
                    currentIndex++;
                    fileIndex = currentIndex;
                }

                // Calculate progress (thread-safe)
                double eta = 0;
                double successRate = 0;
                lock (lockObj)
                {
                    var elapsed = DateTime.Now - startTime;
                    var avgTimePerFile = fileIndex > 1 ? elapsed.TotalSeconds / (fileIndex - 1) : 0;
                    var remainingFiles = audioFiles.Count - fileIndex + 1;
                    eta = avgTimePerFile * remainingFiles;
                    successRate = fileIndex > 1 ? (processedCount * 100.0 / (fileIndex - 1)) : 0;
                }

                // Thread-safe console output
                lock (lockObj)
                {
                    OutputFormatter.PrintProgressWithETA(fileIndex, audioFiles.Count, TimeSpan.FromSeconds(eta), successRate, fileName);
                    OutputFormatter.PrintInfo("🔍 Analisando loudness...", 2);
                }

                try
                {
                    // Analyze loudness
                    var analysis = await AnalyzeLoudness(file);

                    if (analysis == null)
                    {
                        lock (lockObj)
                        {
                            Console.WriteLine($"  ❌ Erro ao analisar arquivo");
                            errorCount++;
                        }
                        return;
                    }

                    lock (lockObj)
                    {
                        OutputFormatter.PrintLoudnessInfo(analysis.InputI, analysis.InputLra, analysis.InputTp);
                    }

                    // Check if already normalized
                    if (options.SkipIfClose && Math.Abs(analysis.InputI - options.TargetLufs) < 0.5)
                    {
                        lock (lockObj)
                        {
                            Console.WriteLine($"  ⏭ Pulado (já normalizado, diferença: {Math.Abs(analysis.InputI - options.TargetLufs):F2} LUFS)");
                            skippedCount++;
                        }
                        return;
                    }

                    var adjustmentNeeded = options.TargetLufs - analysis.InputI;
                    lock (lockObj)
                    {
                        OutputFormatter.PrintAdjustmentNeeded(adjustmentNeeded);
                    }

                    if (options.DryRun)
                    {
                        lock (lockObj)
                        {
                            Console.WriteLine("  ⚠ DRY-RUN: arquivo não será processado");
                            processedCount++;
                        }
                        return;
                    }

                    // Normalize
                    var outputPath = Path.Combine(outputFolder, fileName);
                    lock (lockObj)
                    {
                        Console.WriteLine($"  ⚙️ Normalizando ({(options.OnePass ? "1-pass" : "2-pass")})...");
                    }

                    var success = await NormalizeFile(file, outputPath, analysis, options);

                    lock (lockObj)
                    {
                        if (success)
                        {
                            Console.WriteLine("  ✅ Normalizado com sucesso");
                            processedCount++;
                        }
                        else
                        {
                            Console.WriteLine("  ❌ Erro ao normalizar");
                            errorCount++;
                        }
                    }
                }
                catch (Exception ex)
                {
                    lock (lockObj)
                    {
                        Console.WriteLine($"  ❌ Erro: {ex.Message}");
                        errorCount++;
                    }
                }
            }
            finally
            {
                semaphore.Release();
            }
        }).ToArray();

        await Task.WhenAll(tasks);

        // Final summary
        var totalElapsed = DateTime.Now - startTime;
        OutputFormatter.PrintSummary("RESUMO FINAL", new Dictionary<string, object>
        {
            { "Total de arquivos:", audioFiles.Count },
            { "Processados:", processedCount },
            { "Pulados:", skippedCount },
            { "Erros:", errorCount },
            { "Tempo total:", $"{totalElapsed:hh\\:mm\\:ss}" },
            { "Tempo médio/arquivo:", $"{(audioFiles.Count > 0 ? totalElapsed.TotalSeconds / audioFiles.Count : 0):F1}s" }
        });

        return processedCount;
    }

}
