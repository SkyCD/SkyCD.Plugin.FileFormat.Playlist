using SkyCD.SDK.Localization;
using System;
using SkyCD.SDK.Plugins;

namespace SkyCD.Plugin.FileFormat.Playlist;

public sealed class PlaylistTranslations : IPluginCapability
{
    public PlaylistTranslations(ITranslationService registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(PlaylistTranslations).Assembly,
            "SkyCD.Plugin.FileFormat.Playlist.Translations."));
    }
}
