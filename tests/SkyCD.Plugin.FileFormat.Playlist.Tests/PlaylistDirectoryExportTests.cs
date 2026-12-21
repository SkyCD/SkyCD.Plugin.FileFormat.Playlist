using SkyCD.SDK.FileFormats.DataLoss;
using SkyCD.Testing;
using SkyCD.SDK.Database.Catalog.Items;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.Playlist.M3u;
using SkyCD.Plugin.FileFormat.Playlist.Pls;
using SkyCD.Plugin.FileFormat.Playlist.Xspf;

using SkyCD.SDK.FileFormats.Reading;
using SkyCD.SDK.FileFormats.Writing;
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
            "m3u" => (IFileWriterCapability)new M3uCatalogPlugin(),
            "pls" => new PlsCatalogPlugin(),
            _ => new XspfCatalogPlugin()
        };
        var reader = (IFileReaderCapability)plugin;
        CatalogItem[] records =
        [
            new("library", "Library", CatalogItemKind.Folder),
            new("media", "Disc", CatalogItemKind.Media) { ParentId = "library" },
            new("folder", "Music", CatalogItemKind.Folder) { ParentId = "media" },
            new("file", "song.mp3", CatalogItemKind.File) { ParentId = "folder", Path = "Music/song.mp3" },
            new("stream", "radio", CatalogItemKind.File) { ParentId = "library", Path = "https://example.com/live" }
        ];
        var workspace = Directory.CreateTempSubdirectory("skycd-playlist-tests-");
        try
        {
            var target = Path.Combine(workspace.FullName, "output." + format);
            var losses = await plugin.AssessDataLossAsync(target, new InMemoryCatalogRepository(records));
            Assert.Equal(3, losses[FileFormatDataLossCategories.Entries]);
            await plugin.WriteAsync(target, new InMemoryCatalogRepository(records));
            using var writtenCatalog = new InMemoryCatalogRepository();
            await reader.ReadAsync(target, writtenCatalog);
            var written = await writtenCatalog.Items.GetAll().ToArrayAsync();
            Assert.Equal(new[] { "Music/song.mp3", "https://example.com/live" }, written.Select(record => record.Path));
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }
}