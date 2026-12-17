using SkyCD.Testing;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.Plugin.FileFormat.Playlist.M3u;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Playlist.Tests;

public sealed class M3uCatalogPluginTests
{
    [Fact]
    public async Task ReadAndWriteAsync_RoundTripsPlaylistEntries()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "M3u", "catalog-playlist.m3u8");

        var plugin = new M3uCatalogPlugin();
        var records = await plugin.ReadAsync(fixturePath).Records.ToArrayAsync();
        Assert.Equal(4, records.Length);
        Assert.Contains(records, entry => entry.Path == "../shared/song3.ogg" &&
                                          entry.Properties["Title"] is null);
        var radio = Assert.Single(records, entry => entry.Path == "https://radio.example.com/live.mp3");
        Assert.Equal("Example Radio", radio.Properties["Title"]);
        Assert.Equal(-1, radio.Properties["DurationSeconds"]);

        var workspace = Directory.CreateTempSubdirectory("skycd-playlist-tests-");
        try
        {
            var target = Path.Combine(workspace.FullName, "output.m3u8");
            var bytes = await plugin.WriteAsync(target, new InMemoryCatalogRepository(records));
            Assert.Equal(new FileInfo(target).Length, bytes);
            var written = await File.ReadAllTextAsync(target);
            var expected = string.Join(Environment.NewLine,
            [
                "#EXTM3U",
                "",
                "#EXTINF:213,Daft Punk - Around the World",
                "music/around_the_world.mp3",
                "",
                "#EXTINF:187,The Prodigy - Firestarter",
                "music/firestarter.flac",
                "",
                "#EXTINF:-1,Example Radio",
                "https://radio.example.com/live.mp3",
                "",
                "../shared/song3.ogg",
                "",
                ""
            ]);
            Assert.Equal(expected, written);

            var roundTrip = await plugin.ReadAsync(target).Records.ToArrayAsync();
            Assert.Equal(records.Select(entry => (entry.Id, entry.Path, entry.Size)),
                roundTrip.Select(entry => (entry.Id, entry.Path, entry.Size)));
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }
}
