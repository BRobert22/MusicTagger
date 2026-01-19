using System.Text.RegularExpressions;

namespace MusicTagger.Utils;

public static class TitleMatcher
{
    public static string NormalizeTitle(string title)
    {
        if (string.IsNullOrEmpty(title))
            return string.Empty;

        // Remove acentos, converte para minúscula, remove caracteres especiais
        var normalized = title.ToLowerInvariant()
            .Trim()
            .Replace("á", "a").Replace("é", "e").Replace("í", "i").Replace("ó", "o").Replace("ú", "u")
            .Replace("â", "a").Replace("ê", "e").Replace("ô", "o")
            .Replace("ã", "a").Replace("õ", "o")
            .Replace("à", "a").Replace("ç", "c");

        // Remove caracteres especiais e espaços extras
        normalized = new string(normalized.Where(c => char.IsLetterOrDigit(c) || char.IsWhiteSpace(c)).ToArray());
        normalized = Regex.Replace(normalized, @"\s+", " ").Trim();

        return normalized;
    }

    public static string ExtractCoreTitle(string title, string? artist = null)
    {
        if (string.IsNullOrEmpty(title))
            return string.Empty;

        var clean = title;

        // Se temos o nome do artista, tentar removê-lo do início do título
        if (!string.IsNullOrEmpty(artist))
        {
            var normalizedArtist = NormalizeTitle(artist);
            var normalizedTitle = NormalizeTitle(clean);

            // Verificar se o título começa com o artista
            if (normalizedTitle.StartsWith(normalizedArtist))
            {
                // Remover o artista do início
                clean = clean.Substring(artist.Length).TrimStart();

                // Remover separadores comuns que ficam após remover o artista
                if (clean.StartsWith("-") || clean.StartsWith("–") || clean.StartsWith("—"))
                    clean = clean.Substring(1).TrimStart();
            }
        }
        // Caso contrário, tentar remover artista genérico do início (apenas se estiver na primeira metade)
        else
        {
            var dashIndex = clean.IndexOf(" - ");
            if (dashIndex > 0 && dashIndex < clean.Length / 2)
            {
                clean = clean.Substring(dashIndex + 3);
            }
        }

        // Remover informações entre parênteses e colchetes
        clean = Regex.Replace(clean, @"\([^)]*\)", "");
        clean = Regex.Replace(clean, @"\[[^\]]*\]", "");

        // Remover palavras comuns de versão/edição
        var removePatterns = new[]
        {
            @"\s*-?\s*remaster(ed)?(\s+\d{4})?",
            @"\s*-?\s*digital\s+remaster",
            @"\s*-?\s*\d{4}\s+remaster(ed)?",
            @"\s*-?\s*remix",
            @"\s*-?\s*live\s+(version|at)?",
            @"\s*-?\s*radio\s+edit",
            @"\s*-?\s*extended\s+(version|mix)?",
            @"\s*-?\s*acoustic(\s+version)?",
            @"\s*-?\s*single\s+version",
            @"\s*-?\s*album\s+version",
            @"\s*-?\s*mtv\s+unplugged"
        };

        foreach (var pattern in removePatterns)
        {
            clean = Regex.Replace(clean, pattern, "", RegexOptions.IgnoreCase);
        }

        // Normalizar
        return NormalizeTitle(clean);
    }

    public static MusicMetadata? FindBestMatch(string searchTitle, string? searchArtist, List<MusicMetadata> metadataList)
    {
        var searchWords = ExtractCoreTitle(searchTitle, searchArtist)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2) // Ignorar palavras muito curtas
            .ToHashSet();

        if (searchWords.Count == 0)
            return null;

        MusicMetadata? bestMatch = null;
        double bestScore = 0;

        foreach (var metadata in metadataList)
        {
            var titleWords = ExtractCoreTitle(metadata.Title, metadata.Artist)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length > 2)
                .ToHashSet();

            if (titleWords.Count == 0)
                continue;

            // Calcular Jaccard similarity (palavras em comum / total de palavras únicas)
            var intersection = searchWords.Intersect(titleWords).Count();
            var union = searchWords.Union(titleWords).Count();
            double score = union > 0 ? (double)intersection / union : 0;

            // Exigir pelo menos 50% de similaridade
            if (score > bestScore && score >= 0.5)
            {
                bestScore = score;
                bestMatch = metadata;
            }
        }

        return bestMatch;
    }

    public static (MusicMetadata? metadata, string strategy) FindMatch(
        string fileName,
        string? currentTitle,
        string? currentArtist,
        Dictionary<string, MusicMetadata> metadataByFullTitle,
        Dictionary<string, MusicMetadata> metadataByCleanTitle,
        List<MusicMetadata> allMetadata)
    {
        // Estratégia 1: Buscar pelo título atual do arquivo (se disponível)
        if (!string.IsNullOrEmpty(currentTitle))
        {
            var normalizedCurrentTitle = NormalizeTitle(currentTitle);
            if (metadataByFullTitle.TryGetValue(normalizedCurrentTitle, out var exactMatch))
            {
                return (exactMatch, "exato");
            }
        }

        // Estratégia 2: Buscar pelo nome do arquivo
        var fileNameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
        var normalizedFileName = NormalizeTitle(fileNameWithoutExt);

        if (metadataByFullTitle.TryGetValue(normalizedFileName, out var fileNameMatch))
        {
            return (fileNameMatch, "exato");
        }

        // Estratégia 3: Buscar pelo núcleo do título (sem informações extras)
        var coreFileName = ExtractCoreTitle(fileNameWithoutExt, currentArtist);
        if (metadataByCleanTitle.TryGetValue(coreFileName, out var coreMatch))
        {
            return (coreMatch, "núcleo do título");
        }

        // Estratégia 4: Busca por similaridade
        var similarityMatch = FindBestMatch(fileNameWithoutExt, currentArtist, allMetadata);
        if (similarityMatch != null)
        {
            return (similarityMatch, "similaridade");
        }

        return (null, "nenhum");
    }
}
