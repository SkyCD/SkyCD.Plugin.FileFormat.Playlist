using System.IO;
using System.Text;

namespace SkyCD.Plugin.FileFormat.Playlist.Export;

internal static class PlaylistTextWriter
{
    public static FileStream Open(string destinationPath) =>
        new(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 4096, useAsync: true);

    public static StreamWriter Create(Stream target)
    {
        return new StreamWriter(target, new UTF8Encoding(false), leaveOpen: true);
    }
}
