using System;
using SkyCD.SDK.Capabilities;
using SkyCD.SDK.Localization;

namespace SkyCD.Plugin.FileFormat.Playlist;

public sealed class PlaylistTranslations : IPluginCapability
{
    public PlaylistTranslations(ITranslationRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(PlaylistTranslations).Assembly,
            "SkyCD.Plugin.FileFormat.Playlist.Translations."));
    }
}
