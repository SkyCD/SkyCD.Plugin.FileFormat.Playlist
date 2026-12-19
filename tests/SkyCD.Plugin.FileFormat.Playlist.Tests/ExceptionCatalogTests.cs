using SkyCD.Testing;
using SkyCD.SDK.Services;
using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Text.Json;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.Plugin.FileFormat.Playlist.Exceptions;
using SkyCD.Plugin.FileFormat.Playlist.Pls;
using SkyCD.Plugin.FileFormat.Playlist.Xspf;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Playlist.Tests;

public sealed class ExceptionCatalogTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("lt")]
    public void RegistersTranslationsForAllConcreteImportExceptions(string culture)
    {
        var capability = typeof(PlaylistTranslations);
        var constructor = Assert.Single(capability.GetConstructors());
        Assert.Equal(typeof(ITranslationService), Assert.Single(constructor.GetParameters()).ParameterType);
        var registry = new RecordingRegistry();
        _ = new PlaylistTranslations(registry);

        var catalog = Assert.IsType<EmbeddedTranslationCatalog>(registry.Catalog);
        var yaml = Assert.IsType<string>(catalog.GetCatalog(culture));
        var exceptionTypes = capability.Assembly.GetTypes()
            .Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(Exception))).ToArray();
        Assert.NotEmpty(exceptionTypes);
        Assert.All(exceptionTypes, type =>
        {
            var key = JsonNamingPolicy.SnakeCaseLower.ConvertName(type.Name);
            Assert.Contains($" {key}: \"", yaml);
        });
    }

    [Theory]
    [InlineData("invalid header", true)]
    [InlineData("<not-a-playlist />", false)]
    public async Task InvalidPlaylistDataUsesTheFormatSpecificException(string input, bool isPls)
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, input);
            IFileReader importer = isPls ? new PlsCatalogPlugin() : new XspfCatalogPlugin();
            var expected = isPls ? typeof(PlsHeaderException) : typeof(XspfRootException);
            await Assert.ThrowsAsync(expected, async () => await importer.ReadAsync(path, new InMemoryCatalogRepository()));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class RecordingRegistry : ITranslationService
    {
        public EmbeddedTranslationCatalog? Catalog { get; private set; }

        public void RegisterCatalog(EmbeddedTranslationCatalog catalog) => Catalog = catalog;

        public System.Collections.Generic.IReadOnlyList<SkyCD.SDK.Capabilities.AutoTranslation.ConfiguredAutomaticTranslator>
            ConfiguredAutomaticTranslators => [];

        public System.Threading.Tasks.Task<string> DoAutomaticTranslatationAsync(string serviceId, string text,
            string? langFrom, string langTo, System.Threading.CancellationToken cancellationToken = default)
            => throw new System.NotSupportedException();
    }
}
