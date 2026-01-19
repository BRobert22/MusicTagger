using TagLib;

namespace MusicTagger;

public class AudioTagger
{
    public static void UpdateTags(string audioFilePath, MusicMetadata metadata, byte[]? albumArt = null)
    {
        try
        {
            using var file = TagLib.File.Create(audioFilePath);

            // Atualizar tags
            if (!string.IsNullOrEmpty(metadata.Title))
                file.Tag.Title = metadata.Title;

            if (!string.IsNullOrEmpty(metadata.Artist))
                file.Tag.Performers = new[] { metadata.Artist };

            if (!string.IsNullOrEmpty(metadata.Album))
                file.Tag.Album = metadata.Album;

            if (!string.IsNullOrEmpty(metadata.Genre))
                file.Tag.Genres = new[] { metadata.Genre };

            if (metadata.Year.HasValue)
                file.Tag.Year = metadata.Year.Value;

            // Adicionar capa do álbum se fornecida
            if (albumArt != null && albumArt.Length > 0)
            {
                var picture = new Picture(new ByteVector(albumArt))
                {
                    Type = PictureType.FrontCover,
                    MimeType = "image/jpeg",
                    Description = "Front Cover"
                };
                file.Tag.Pictures = new IPicture[] { picture };
            }

            // Salvar mudanças
            file.Save();

            Console.WriteLine($"✓ Atualizado: {Path.GetFileName(audioFilePath)}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"✗ Erro ao processar {Path.GetFileName(audioFilePath)}: {ex.Message}");
        }
    }

    public static MusicMetadata? ReadCurrentTags(string audioFilePath)
    {
        try
        {
            using var file = TagLib.File.Create(audioFilePath);

            return new MusicMetadata
            {
                Title = file.Tag.Title ?? string.Empty,
                Artist = file.Tag.FirstPerformer ?? string.Empty,
                Album = file.Tag.Album ?? string.Empty,
                Genre = file.Tag.FirstGenre ?? string.Empty,
                Year = file.Tag.Year
            };
        }
        catch
        {
            return null;
        }
    }

    public static bool HasAlbumArt(string audioFilePath)
    {
        try
        {
            using var file = TagLib.File.Create(audioFilePath);
            return file.Tag.Pictures != null && file.Tag.Pictures.Length > 0;
        }
        catch
        {
            return false;
        }
    }
}
