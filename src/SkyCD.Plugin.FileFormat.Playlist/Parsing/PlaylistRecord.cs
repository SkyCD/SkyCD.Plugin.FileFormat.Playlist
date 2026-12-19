using System;
using SkyCD.SDK.Models;
using System.Collections.Generic;
using System.Globalization;
using SkyCD.SDK.Capabilities.Catalog;

namespace SkyCD.Plugin.FileFormat.Playlist.Parsing;

internal static class PlaylistRecord
{
    internal const string DurationSeconds = "DurationSeconds";
    internal const string DurationMilliseconds = "DurationMilliseconds";
    private const string PathProperty = "Path";
    private const string TitleProperty = "Title";
    private const string ArtistProperty = "Artist";

    internal static CatalogItem Create(int index, string path, string? title, long size = 0,
        string? artist = null, int? duration = null, string? durationKey = null)
    {
        var properties = new Dictionary<string, object?>
        {
            [PathProperty] = path,
            [TitleProperty] = title
        };
        if (artist is not null)
        {
            properties[ArtistProperty] = artist;
        }

        if (durationKey is not null && duration.HasValue)
        {
            properties[durationKey] = duration.Value;
        }

        var namePath = Uri.TryCreate(path, UriKind.Absolute, out var uri) && !uri.IsFile
            ? uri.AbsolutePath.TrimEnd('/')
            : path.TrimEnd('/', '\\');
        var lastSeparator = Math.Max(namePath.LastIndexOf('/'), namePath.LastIndexOf('\\'));
        var name = namePath.Length == 0 ? path : namePath[(lastSeparator + 1)..];
        return new CatalogItem(FormattableString.Invariant($"playlist-{index}"),
            name, CatalogItemKind.File)
        {
            Path = path,
            Size = size,
            Properties = new SkyCD.SDK.Properties.PropertiesCollection(properties)
        };
    }

    internal static string PathOf(CatalogItem record)
    {
        var savedPath = ReadText(record, PathProperty);
        if (!string.IsNullOrWhiteSpace(savedPath))
        {
            return savedPath;
        }

        return string.IsNullOrWhiteSpace(record.Path) ? record.Name : record.Path;
    }

    internal static string? TitleOf(CatalogItem record) =>
        record.Properties.TryGetValue(TitleProperty, out var title) ? title?.ToString() : record.Name;

    internal static string? ArtistOf(CatalogItem record) => ReadText(record, ArtistProperty);

    internal static int? ReadInt(CatalogItem record, string key) =>
        int.TryParse(ReadText(record, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;

    private static string? ReadText(CatalogItem record, string key) =>
        record.Properties.TryGetValue(key, out var value) ? value?.ToString() : null;
}
