namespace MusicTagger;

public class MusicMetadata
{
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public uint? Year { get; set; }

    public override string ToString()
    {
        return $"{Title} - {Artist} ({Album}, {Year})";
    }
}
