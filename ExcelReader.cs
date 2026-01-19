using OfficeOpenXml;

namespace MusicTagger;

public class ExcelReader
{
    public static List<MusicMetadata> ReadMetadata(string excelFilePath)
    {
        var metadataList = new List<MusicMetadata>();

        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

        using var package = new ExcelPackage(new FileInfo(excelFilePath));
        var worksheet = package.Workbook.Worksheets[0];

        int rowCount = worksheet.Dimension?.Rows ?? 0;

        // Encontrar as colunas pelo cabeçalho (linha 1)
        var headers = new Dictionary<string, int>();
        for (int col = 1; col <= worksheet.Dimension?.Columns; col++)
        {
            var headerValue = worksheet.Cells[1, col].Value?.ToString()?.Trim().ToLower();
            if (!string.IsNullOrEmpty(headerValue))
            {
                headers[headerValue] = col;
            }
        }

        // Buscar índices das colunas uma única vez antes de iterar
        var titleCol = FindColumnIndex(headers, "titulo", "título", "title", "nome", "track name");
        var artistCol = FindColumnIndex(headers, "artista", "artist", "artists", "artist name(s)");
        var albumCol = FindColumnIndex(headers, "album", "álbum", "album name");
        var genreCol = FindColumnIndex(headers, "genero", "gênero", "genre", "genres");
        var yearCol = FindColumnIndex(headers, "ano", "year", "data", "release date", "release");

        // Validar coluna obrigatória de título
        if (titleCol == null)
        {
            throw new InvalidOperationException(
                "Coluna de título não encontrada na planilha. " +
                "Certifique-se de que há uma coluna com um dos seguintes nomes: " +
                "titulo, título, title, nome, track name");
        }

        // Processar cada linha (começando da linha 2)
        for (int row = 2; row <= rowCount; row++)
        {
            var metadata = new MusicMetadata();

            // Título (obrigatório)
            metadata.Title = worksheet.Cells[row, titleCol.Value].Value?.ToString()?.Trim() ?? string.Empty;

            // Artista
            if (artistCol.HasValue)
            {
                metadata.Artist = worksheet.Cells[row, artistCol.Value].Value?.ToString()?.Trim() ?? string.Empty;
            }

            // Álbum
            if (albumCol.HasValue)
            {
                metadata.Album = worksheet.Cells[row, albumCol.Value].Value?.ToString()?.Trim() ?? string.Empty;
            }

            // Gênero
            if (genreCol.HasValue)
            {
                metadata.Genre = worksheet.Cells[row, genreCol.Value].Value?.ToString()?.Trim() ?? string.Empty;
            }

            // Ano/Data de lançamento
            if (yearCol.HasValue)
            {
                var yearValue = worksheet.Cells[row, yearCol.Value].Value?.ToString()?.Trim();
                if (!string.IsNullOrEmpty(yearValue))
                {
                    // Tenta extrair o ano de diferentes formatos
                    if (uint.TryParse(yearValue, out uint year))
                    {
                        metadata.Year = year;
                    }
                    else if (DateTime.TryParse(yearValue, out DateTime date))
                    {
                        metadata.Year = (uint)date.Year;
                    }
                    else
                    {
                        // Tenta pegar os primeiros 4 dígitos
                        var yearMatch = System.Text.RegularExpressions.Regex.Match(yearValue, @"\d{4}");
                        if (yearMatch.Success && uint.TryParse(yearMatch.Value, out uint extractedYear))
                        {
                            metadata.Year = extractedYear;
                        }
                    }
                }
            }

            // Só adiciona se tiver pelo menos o título
            if (!string.IsNullOrEmpty(metadata.Title))
            {
                metadataList.Add(metadata);
            }
        }

        return metadataList;
    }

    private static int? FindColumnIndex(Dictionary<string, int> headers, params string[] possibleNames)
    {
        foreach (var name in possibleNames)
        {
            if (headers.TryGetValue(name.ToLower(), out int columnIndex))
            {
                return columnIndex;
            }
        }
        return null;
    }
}
