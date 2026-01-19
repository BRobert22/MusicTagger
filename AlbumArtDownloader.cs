using System.Net.Http;
using System.Text.Json;
using MusicTagger.CLI;

namespace MusicTagger;

public class AlbumArtDownloader : IDisposable
{
    private const int MaxRetries = 5;
    private const int InitialDelayMs = 10000; // 10 segundos
    private const int RetryDelayMs = 15000;   // 15 segundos
    private const int NormalDelayMs = 500;
    private const int RateLimitDelayMs = 1000;
    private const int MaxFileNameLength = 100;
    private const string DefaultResolution = "100x100";
    private const string HighResolution = "600x600";

    private readonly HttpClient _httpClient;
    private readonly string _cacheFolder;
    private readonly Dictionary<string, string> _cache;
    private DateTime _lastRateLimitTime = DateTime.MinValue;
    private int _consecutiveRateLimits;
    private readonly object _rateLimitLock = new object();

    public AlbumArtDownloader(string cacheFolder)
    {
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "MusicTagger/1.0");
        _httpClient.Timeout = TimeSpan.FromSeconds(30);
        _cacheFolder = cacheFolder;
        _cache = new Dictionary<string, string>();

        Directory.CreateDirectory(cacheFolder);
    }

    public async Task<byte[]?> DownloadAlbumArt(string artist, string album)
    {
        if (string.IsNullOrWhiteSpace(artist) || string.IsNullOrWhiteSpace(album))
        {
            return null;
        }

        // Verificar cache em memória primeiro
        var cacheKey = GetCacheKey(artist, album);
        if (_cache.TryGetValue(cacheKey, out var cachedPath) && File.Exists(cachedPath))
        {
            OutputFormatter.PrintInfo($"✓ Capa em cache (memória): {Path.GetFileName(cachedPath)}", 4);
            return await File.ReadAllBytesAsync(cachedPath);
        }

        // Verificar cache em disco
        var diskCachePath = GetCachedArtPath(artist, album);
        if (File.Exists(diskCachePath))
        {
            OutputFormatter.PrintInfo($"✓ Capa em cache (disco): {Path.GetFileName(diskCachePath)}", 4);
            _cache[cacheKey] = diskCachePath;
            return await File.ReadAllBytesAsync(diskCachePath);
        }

        // Baixar da iTunes API
        try
        {
            OutputFormatter.PrintInfo($"🔍 Buscando capa no iTunes: {artist} - {album}", 4);

            // Tentar busca combinada
            var imageBytes = await TryiTunesSearch($"{artist} {album}");

            // Se não encontrar, tentar só o álbum
            if (imageBytes == null)
            {
                OutputFormatter.PrintInfo("🔍 Tentando busca alternativa apenas pelo álbum...", 4);
                imageBytes = await TryiTunesSearch(album);
            }

            if (imageBytes != null)
            {
                // Salvar em cache
                await File.WriteAllBytesAsync(diskCachePath, imageBytes);
                _cache[cacheKey] = diskCachePath;

                OutputFormatter.PrintInfo($"✓ Capa baixada: {Path.GetFileName(diskCachePath)} ({imageBytes.Length / 1024} KB)", 4);
                return imageBytes;
            }
            else
            {
                OutputFormatter.PrintInfo("⊘ Capa não encontrada no iTunes", 4);
                return null;
            }
        }
        catch (Exception ex)
        {
            OutputFormatter.PrintInfo($"✗ Erro ao baixar capa: {ex.Message}", 4);
            return null;
        }
    }

    private async Task<byte[]?> TryiTunesSearch(string searchTerm)
    {
        for (int attempt = 0; attempt < MaxRetries; attempt++)
        {
            try
            {
                // Verificar se precisa aguardar devido a rate limiting anterior
                await CheckRateLimitDelay();

                var searchUrl = $"https://itunes.apple.com/search?term={Uri.EscapeDataString(searchTerm)}&entity=album&limit=5";

                var response = await _httpClient.GetAsync(searchUrl);

                // Verificar se recebeu 429 (Too Many Requests) ou 403 (Forbidden)
                if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests ||
                    response.StatusCode == System.Net.HttpStatusCode.Forbidden)
                {
                    lock (_rateLimitLock)
                    {
                        _consecutiveRateLimits++;
                        _lastRateLimitTime = DateTime.Now;
                    }

                    int delayMs = attempt == 0 ? InitialDelayMs : RetryDelayMs;
                    OutputFormatter.PrintInfo($"⚠ Rate limit detectado ({(int)response.StatusCode}). Aguardando {delayMs / 1000}s antes de tentar novamente... (tentativa {attempt + 1}/{MaxRetries})", 4);
                    await Task.Delay(delayMs);
                    continue;
                }

                // Verificar outros códigos de erro HTTP
                if (!response.IsSuccessStatusCode)
                {
                    OutputFormatter.PrintInfo($"⚠ Erro HTTP {(int)response.StatusCode}: {response.ReasonPhrase}", 4);
                    return null;
                }

                // Sucesso - resetar contador de rate limits
                lock (_rateLimitLock)
                {
                    _consecutiveRateLimits = 0;
                }

                var responseBody = await response.Content.ReadAsStringAsync();
                var json = JsonDocument.Parse(responseBody);

                var results = json.RootElement.GetProperty("results");
                if (results.GetArrayLength() == 0)
                {
                    return null;
                }

                // Pegar o primeiro resultado
                var artworkUrl = results[0].GetProperty("artworkUrl100").GetString();

                // Trocar resolução de 100x100 para 600x600 (melhor qualidade)
                artworkUrl = artworkUrl?.Replace(DefaultResolution, HighResolution);

                if (string.IsNullOrEmpty(artworkUrl))
                    return null;

                // Baixar imagem
                var imageResponse = await _httpClient.GetAsync(artworkUrl);

                if (imageResponse.StatusCode == System.Net.HttpStatusCode.TooManyRequests ||
                    imageResponse.StatusCode == System.Net.HttpStatusCode.Forbidden)
                {
                    lock (_rateLimitLock)
                    {
                        _consecutiveRateLimits++;
                        _lastRateLimitTime = DateTime.Now;
                    }

                    int delayMs = attempt == 0 ? InitialDelayMs : RetryDelayMs;
                    OutputFormatter.PrintInfo($"⚠ Rate limit ao baixar imagem ({(int)imageResponse.StatusCode}). Aguardando {delayMs / 1000}s... (tentativa {attempt + 1}/{MaxRetries})", 4);
                    await Task.Delay(delayMs);
                    continue;
                }

                if (!imageResponse.IsSuccessStatusCode)
                {
                    OutputFormatter.PrintInfo($"⚠ Erro ao baixar imagem: HTTP {(int)imageResponse.StatusCode}", 4);
                    return null;
                }

                var imageBytes = await imageResponse.Content.ReadAsByteArrayAsync();

                // Adicionar delay para respeitar rate limiting (menor se não houver problemas)
                int normalDelayMs = _consecutiveRateLimits > 0 ? RateLimitDelayMs : NormalDelayMs;
                await Task.Delay(normalDelayMs);

                return imageBytes;
            }
            catch (HttpRequestException ex)
            {
                OutputFormatter.PrintInfo($"⚠ Erro de rede (tentativa {attempt + 1}/{MaxRetries}): {ex.Message}", 4);

                if (attempt < MaxRetries - 1)
                {
                    await Task.Delay(RetryDelayMs);
                }
            }
            catch (TaskCanceledException)
            {
                OutputFormatter.PrintInfo($"⚠ Timeout na requisição (tentativa {attempt + 1}/{MaxRetries})", 4);

                if (attempt < MaxRetries - 1)
                {
                    await Task.Delay(RetryDelayMs);
                }
            }
            catch (Exception ex)
            {
                OutputFormatter.PrintInfo($"✗ Erro inesperado: {ex.Message}", 4);
                return null;
            }
        }

        OutputFormatter.PrintInfo($"✗ Falha após {MaxRetries} tentativas", 4);
        return null;
    }

    private async Task CheckRateLimitDelay()
    {
        lock (_rateLimitLock)
        {
            if (_consecutiveRateLimits > 0)
            {
                var timeSinceLastLimit = DateTime.Now - _lastRateLimitTime;
                var requiredDelay = TimeSpan.FromSeconds(_consecutiveRateLimits >= 3 ? 20 : 10);

                if (timeSinceLastLimit < requiredDelay)
                {
                    var remainingDelay = requiredDelay - timeSinceLastLimit;
                    if (remainingDelay.TotalMilliseconds > 0)
                    {
                        OutputFormatter.PrintInfo($"⏳ Aguardando {remainingDelay.TotalSeconds:F1}s antes da próxima requisição (rate limit preventivo)...", 4);
                        Task.Delay(remainingDelay).Wait();
                    }
                }
            }
        }

        await Task.CompletedTask;
    }

    private string GetCacheKey(string artist, string album)
    {
        return $"{NormalizeForCache(artist)}_{NormalizeForCache(album)}";
    }

    private string GetCachedArtPath(string artist, string album)
    {
        var fileName = SanitizeFileName($"{artist} - {album}.jpg");
        return Path.Combine(_cacheFolder, fileName);
    }

    private string NormalizeForCache(string text)
    {
        return text.ToLowerInvariant()
            .Trim()
            .Replace(" ", "_");
    }

    private string SanitizeFileName(string fileName)
    {
        var invalids = Path.GetInvalidFileNameChars();
        var sanitized = string.Join("_", fileName.Split(invalids, StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.');

        // Limitar tamanho do nome do arquivo
        if (sanitized.Length > MaxFileNameLength)
        {
            sanitized = sanitized.Substring(0, MaxFileNameLength - 3) + "...";
        }

        return sanitized;
    }

    public void Dispose()
    {
        _httpClient?.Dispose();
    }
}
