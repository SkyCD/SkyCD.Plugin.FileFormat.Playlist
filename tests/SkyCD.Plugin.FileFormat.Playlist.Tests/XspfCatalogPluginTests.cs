using SkyCD.Testing;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.Plugin.FileFormat.Playlist.Xspf;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Playlist.Tests;

public sealed class XspfCatalogPluginTests
{
    [Fact]
    public async Task ReadAndWriteAsync_RoundTripsPlaylistEntries()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Xspf", "catalog-playlist.xspf");

        var plugin = new XspfCatalogPlugin();
        using var recordsCatalog = new InMemoryCatalogRepository();
        await plugin.ReadAsync(fixturePath, recordsCatalog);
        var records = await recordsCatalog.Items.GetAll().ToArrayAsync();
        Assert.Equal(3, records.Length);
        Assert.Contains(records, entry => entry.Path == @"C:\Music\Archive\Track A.mp3");
        Assert.Contains(records, entry => entry.Path == "../shared/song3.ogg");
        var radio = Assert.Single(records, entry => entry.Path == "https://radio.example.com/live.mp3");
        Assert.Equal("Example Radio", radio.Properties["Title"]);
        Assert.Equal("SkyCD FM", radio.Properties["Artist"]);
        Assert.Equal(0, radio.Properties["DurationMilliseconds"]);

        var workspace = Directory.CreateTempSubdirectory("skycd-playlist-tests-");
        try
        {
            var target = Path.Combine(workspace.FullName, "output.xspf");
            var bytes = await plugin.WriteAsync(target, new InMemoryCatalogRepository(records));
            Assert.Equal(new FileInfo(target).Length, bytes);
            var written = await File.ReadAllTextAsync(target);
            var expected = string.Join(Environment.NewLine,
            [
                "<playlist version=\"1\" xmlns=\"http://xspf.org/ns/0/\">",
                "  <trackList>",
                "    <track>",
                @"      <location>C:\Music\Archive\Track A.mp3</location>",
                "      <title>Track A</title>",
                "      <creator>SkyCD Artist</creator>",
                "      <duration>187000</duration>",
                "    </track>",
                "    <track>",
                "      <location>../shared/song3.ogg</location>",
                "    </track>",
                "    <track>",
                "      <location>https://radio.example.com/live.mp3</location>",
                "      <title>Example Radio</title>",
                "      <creator>SkyCD FM</creator>",
                "      <duration>0</duration>",
                "    </track>",
                "  </trackList>",
                "</playlist>"
            ]);
            Assert.Equal(expected, written);

            using var roundTripCatalog = new InMemoryCatalogRepository();
            await plugin.ReadAsync(target, roundTripCatalog);
            var roundTrip = await roundTripCatalog.Items.GetAll().ToArrayAsync();
            Assert.Equal(records.Select(entry => (entry.Id, entry.Path, entry.Size)),
                roundTrip.Select(entry => (entry.Id, entry.Path, entry.Size)));
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }
}
