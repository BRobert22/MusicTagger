using MusicTagger.CLI;
using MusicTagger.Utils;
using TagLib;

namespace MusicTagger;

class Program
{
    static async Task Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        var (command, options, error) = CommandLineParser.Parse(args);

        if (command == CommandLineParser.CommandType.Unknown)
        {
            OutputFormatter.PrintHeader("Music Tagger");
            if (error != null)
            {
                OutputFormatter.PrintError(error);
                Console.WriteLine();
            }
            CommandLineParser.PrintUsage();
            return;
        }

        if (command == CommandLineParser.CommandType.NormalizeLoudness)
        {
            await RunNormalizeLoudness((CommandLineParser.NormalizationOptions)options!);
            return;
        }

        if (command == CommandLineParser.CommandType.UpdateMetadata)
        {
            await RunMetadataUpdate((CommandLineParser.MetadataOptions)options!);
            return;
        }
    }

    static async Task RunMetadataUpdate(CommandLineParser.MetadataOptions options)
    {
        OutputFormatter.PrintHeader("Music Tagger");

        if (options.DryRun)
        {
            OutputFormatter.PrintWarning("MODO DRY-RUN: Nenhum arquivo será modificado\n");
        }

        if (options.DownloadArtwork)
        {
            OutputFormatter.PrintInfo("DOWNLOAD DE CAPAS: Ativado\n");
        }

        // Verificar se os caminhos existem
        if (!System.IO.File.Exists(options.ExcelPath))
        {
            OutputFormatter.PrintError($"Planilha não encontrada: {options.ExcelPath}");
            return;
        }

        if (!Directory.Exists(options.MusicFolder))
        {
            OutputFormatter.PrintError($"Pasta de músicas não encontrada: {options.MusicFolder}");
            return;
        }

        try
        {
            // Ler metadados da planilha
            Console.WriteLine($"Lendo planilha: {options.ExcelPath}");
            var metadataList = ExcelReader.ReadMetadata(options.ExcelPath);
            Console.WriteLine($"Encontrados {metadataList.Count} registros na planilha\n");

            // Criar múltiplos índices para busca mais flexível
            var metadataByFullTitle = new Dictionary<string, MusicMetadata>();
            var metadataByCleanTitle = new Dictionary<string, MusicMetadata>();

            foreach (var metadata in metadataList)
            {
                var fullNormalized = TitleMatcher.NormalizeTitle(metadata.Title);
                var cleanNormalized = TitleMatcher.ExtractCoreTitle(metadata.Title, metadata.Artist);

                if (!metadataByFullTitle.ContainsKey(fullNormalized))
                    metadataByFullTitle[fullNormalized] = metadata;

                if (!metadataByCleanTitle.ContainsKey(cleanNormalized))
                    metadataByCleanTitle[cleanNormalized] = metadata;
            }

            // Buscar arquivos de áudio
            var audioExtensions = new[] { "*.m4a", "*.mp4", "*.aac", "*.mp3" };
            var audioFiles = audioExtensions
                .SelectMany(ext => Directory.GetFiles(options.MusicFolder, ext, SearchOption.TopDirectoryOnly))
                .ToList();

            Console.WriteLine($"Encontrados {audioFiles.Count} arquivos de áudio na pasta\n");

            // Criar pasta de saída para arquivos processados
            var processedFolder = Path.Combine(options.MusicFolder, "metadados ok");
            if (!options.DryRun && !Directory.Exists(processedFolder))
                Directory.CreateDirectory(processedFolder);

            // Inicializar downloader de capas
            using var artworkDownloader = options.DownloadArtwork
                ? new AlbumArtDownloader(Path.Combine(options.MusicFolder, ".album_cache"))
                : null;

            int matchesFound = 0;
            int filesUpdated = 0;
            int errors = 0;
            int notFound = 0;

            // Processar cada arquivo
            for (int i = 0; i < audioFiles.Count; i++)
            {
                var filePath = audioFiles[i];
                var fileName = Path.GetFileName(filePath);

                OutputFormatter.PrintProgress(i + 1, audioFiles.Count, fileName);

                try
                {
                    using var file = TagLib.File.Create(filePath);
                    var currentTitle = file.Tag.Title;
                    var currentArtist = file.Tag.FirstPerformer;

                    var (metadata, strategy) = TitleMatcher.FindMatch(
                        fileName,
                        currentTitle,
                        currentArtist,
                        metadataByFullTitle,
                        metadataByCleanTitle,
                        metadataList);

                    if (metadata == null)
                    {
                        var searchTerm = !string.IsNullOrEmpty(currentTitle)
                            ? currentTitle
                            : Path.GetFileNameWithoutExtension(fileName);
                        OutputFormatter.PrintNoMatch(fileName, searchTerm);
                        notFound++;
                        continue;
                    }

                    matchesFound++;

                    var metadataDict = new Dictionary<string, string?>
                    {
                        { "Título", metadata.Title },
                        { "Artista", metadata.Artist },
                        { "Álbum", metadata.Album },
                        { "Gênero", metadata.Genre },
                        { "Ano", metadata.Year?.ToString() }
                    };

                    OutputFormatter.PrintMatchInfo(strategy, Path.GetFileNameWithoutExtension(fileName), metadataDict);

                    if (!options.DryRun)
                    {
                        // Atualizar tags
                        if (!string.IsNullOrWhiteSpace(metadata.Title))
                            file.Tag.Title = metadata.Title;

                        if (!string.IsNullOrWhiteSpace(metadata.Artist))
                            file.Tag.Performers = new[] { metadata.Artist };

                        if (!string.IsNullOrWhiteSpace(metadata.Album))
                            file.Tag.Album = metadata.Album;

                        if (!string.IsNullOrWhiteSpace(metadata.Genre))
                            file.Tag.Genres = new[] { metadata.Genre };

                        if (metadata.Year.HasValue)
                            file.Tag.Year = metadata.Year.Value;

                        // Baixar capa se habilitado
                        if (artworkDownloader != null && !string.IsNullOrWhiteSpace(metadata.Artist) && !string.IsNullOrWhiteSpace(metadata.Album))
                        {
                            var artworkBytes = await artworkDownloader.DownloadAlbumArt(metadata.Artist, metadata.Album);
                            if (artworkBytes != null)
                            {
                                var picture = new Picture(artworkBytes)
                                {
                                    Type = PictureType.FrontCover,
                                    Description = "Cover"
                                };
                                file.Tag.Pictures = new IPicture[] { picture };
                            }
                        }

                        file.Save();
                        filesUpdated++;

                        // Mover para pasta de processados
                        var destPath = Path.Combine(processedFolder, fileName);
                        if (System.IO.File.Exists(destPath))
                            System.IO.File.Delete(destPath);
                        System.IO.File.Move(filePath, destPath);

                        OutputFormatter.PrintSuccess($"Atualizado: {fileName}");
                    }
                }
                catch (Exception ex)
                {
                    OutputFormatter.PrintError($"Erro ao processar {fileName}: {ex.Message}");
                    errors++;
                }
            }

            // Resumo final
            OutputFormatter.PrintSummary("Resumo", new Dictionary<string, object>
            {
                { "Total de arquivos:", audioFiles.Count },
                { "Matches encontrados:", matchesFound },
                { "Arquivos atualizados:", filesUpdated },
                { "Erros:", errors },
                { "Não encontrados:", notFound }
            });
        }
        catch (Exception ex)
        {
            OutputFormatter.PrintError($"Erro: {ex.Message}");
        }
    }

    static async Task RunNormalizeLoudness(CommandLineParser.NormalizationOptions options)
    {
        OutputFormatter.PrintHeader("Music Tagger - Normalização de Loudness");

        var loudnessOptions = new LoudnessNormalizer.NormalizationOptions
        {
            TargetLufs = options.TargetLufs,
            LoudnessRange = options.LoudnessRange,
            TruePeak = options.TruePeak,
            OutputFolder = options.OutputFolder,
            DryRun = options.DryRun,
            SkipIfClose = options.SkipIfClose,
            OnePass = options.OnePass,
            SingleThread = options.SingleThread,
            MaxThreads = options.MaxThreads
        };

        await LoudnessNormalizer.ProcessFolder(options.MusicFolder, loudnessOptions);
    }
}