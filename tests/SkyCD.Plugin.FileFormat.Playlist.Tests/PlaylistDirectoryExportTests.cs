using SkyCD.Testing;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.Playlist.M3u;
using SkyCD.Plugin.FileFormat.Playlist.Pls;
using SkyCD.Plugin.FileFormat.Playlist.Xspf;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Playlist.Tests;

public sealed class PlaylistDirectoryExportTests
{
    [Theory]
    [InlineData("m3u")]
    [InlineData("pls")]
    [InlineData("xspf")]
    public async Task ExportSkipsCatalogContainersButKeepsFiles(string format)
    {
        var plugin = format switch
        {
            "m3u" => (IFileWriter)new M3uCatalogPlugin(),
            "pls" => new PlsCatalogPlugin(),
            _ => new XspfCatalogPlugin()
        };
        var reader = (IFileReader)plugin;
        CatalogRecord[] records =
        [
            new("library", "Library", CatalogRecordKind.Folder),
            new("media", "Disc", CatalogRecordKind.Media) { ParentId = "library" },
            new("folder", "Music", CatalogRecordKind.Folder) { ParentId = "media" },
            new("file", "song.mp3", CatalogRecordKind.File) { ParentId = "folder", Path = "Music/song.mp3" },
            new("stream", "radio", CatalogRecordKind.File) { ParentId = "library", Path = "https://example.com/live" }
        ];
        var workspace = Directory.CreateTempSubdirectory("skycd-playlist-tests-");
        try
        {
            var target = Path.Combine(workspace.FullName, "output." + format);
            var losses = await plugin.AssessDataLossAsync(target, new InMemoryCatalogRepository(records));
            var omitted = Assert.Single(losses, loss => loss.Name == "omittedNonFileEntries");
            Assert.Equal(3, omitted.AffectedCount);
            await plugin.WriteAsync(target, new InMemoryCatalogRepository(records));
            var written = await reader.ReadAsync(target).Records.ToArrayAsync();
            Assert.Equal(new[] { "Music/song.mp3", "https://example.com/live" }, written.Select(record => record.Path));
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }
}