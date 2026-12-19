using SkyCD.Testing;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.Plugin.FileFormat.Playlist.Pls;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Playlist.Tests;

public sealed class PlsCatalogPluginTests
{
    [Fact]
    public async Task ReadAndWriteAsync_RoundTripsPlaylistEntries()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Pls", "catalog-playlist.pls");

        var plugin = new PlsCatalogPlugin();
        using var recordsCatalog = new InMemoryCatalogRepository();
        await plugin.ReadAsync(fixturePath, recordsCatalog);
        var records = await recordsCatalog.Items.GetAll().ToArrayAsync();
        Assert.Equal(3, records.Length);
        var first = Assert.Single(records, entry => entry.Path == @"Music\Archive\Track A.mp3");
        Assert.Equal("Track A", first.Properties["Title"]);
        Assert.Equal(12345L, first.Size);

        var workspace = Directory.CreateTempSubdirectory("skycd-playlist-tests-");
        try
        {
            var target = Path.Combine(workspace.FullName, "output.pls");
            var bytes = await plugin.WriteAsync(target, new InMemoryCatalogRepository(records));
            Assert.Equal(new FileInfo(target).Length, bytes);
            var written = await File.ReadAllTextAsync(target);
            var expected = string.Join(Environment.NewLine,
            [
                "[playlist]",
                @"File1=Music\Archive\Track A.mp3",
                "Title1=Track A",
                "Length1=12345",
                @"File2=Music\Archive\Track B.mp3",
                "Title2=Track B",
                "Length2=0",
                @"File3=Podcasts\Episode-01.mp3",
                "Title3=Episode 01",
                "Length3=777",
                "NumberOfEntries=3",
                "Version=2",
                ""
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

    [Fact]
    public async Task ReadAsync_SortsByPathAndKeepsMetadataWhenKeysAreOutOfOrder()
    {
        var workspace = Directory.CreateTempSubdirectory("skycd-playlist-tests-");
        try
        {
            var source = Path.Combine(workspace.FullName, "unsorted.pls");
            await File.WriteAllTextAsync(source, """
                [playlist]
                Title2=Zeta
                File2=zeta.mp3
                Length2=-1
                File1=alpha.mp3
                Length1=24
                """);

            using var recordsCatalog = new InMemoryCatalogRepository();
            await new PlsCatalogPlugin().ReadAsync(source, recordsCatalog);
            var records = await recordsCatalog.Items.GetAll().ToArrayAsync();

            Assert.Equal(["alpha.mp3", "zeta.mp3"], records.Select(record => record.Path));
            Assert.Equal([24L, 0L], records.Select(record => record.Size));
            Assert.Null(records[0].Properties["Title"]);
            Assert.Equal("Zeta", records[1].Properties["Title"]);
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }
}
