namespace CarbonSim.Web;

/// <summary>A file's length and write time, so a service that keeps its contents reads it again only after a change.</summary>
internal static class FileStamp
{
    /// <summary>A stamp no file can have, so the first look always loads, even with no file there.</summary>
    public static readonly (long Length, DateTime Written) Never = (long.MinValue, DateTime.MinValue);

    /// <summary>The file as it stands now; a missing one has length -1.</summary>
    public static (long Length, DateTime Written) Of(string path)
    {
        FileInfo info = new(path);

        return info.Exists ? (info.Length, info.LastWriteTimeUtc) : (-1, DateTime.MinValue);
    }
}
