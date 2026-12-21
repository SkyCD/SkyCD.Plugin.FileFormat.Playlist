using SkyCD.SDK.Database.Catalog.Queries;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;

using SkyCD.Plugin.FileFormat.Playlist.Exceptions;
using SkyCD.Plugin.FileFormat.Playlist.Export;
using SkyCD.Plugin.FileFormat.Playlist.Parsing;
using SkyCD.Plugin.FileFormat.Playlist.Xspf.Models;

using SkyCD.SDK.FileFormats;
using SkyCD.SDK.FileFormats.DataLoss;
using SkyCD.SDK.FileFormats.Reading;
using SkyCD.SDK.FileFormats.Writing;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Threading;
using System.Xml.Linq;
using System;

namespace SkyCD.Plugin.FileFormat.Playlist.Xspf;

public sealed class XspfCatalogPlugin : IFileReaderCapability, IFileWriterCapability
{
    private static readonly XNamespace XspfNamespace = "http://xspf.org/ns/0/";

    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "skycd-xspf",
            DisplayName: "XSPF Playlist",
            Extensions: [".xspf"],
            MimeTypes: ["application/xspf+xml"],
            CanRead: true,
            CanWrite: true);

    public async Task<FileFormatDataLossCollection> AssessDataLossAsync(string fileName,
        ICatalog catalog, CancellationToken cancellationToken = default)
    {
        var loss = new FileFormatDataLossCollection();
        loss.Add(FileFormatDataLossCategories.CatalogMetadata, catalog.Properties.Count);
        await foreach (var record in catalog.Items.GetAll(cancellationToken).WithCancellation(cancellationToken))
        {
            loss.Add(FileFormatDataLossCategories.EntryIds);
            if (!string.IsNullOrEmpty(record.ParentId)) loss.Add(FileFormatDataLossCategories.EntryParentIds);
            loss.Add(FileFormatDataLossCategories.EntryKinds);
            if (record.Size > 0) loss.Add(FileFormatDataLossCategories.EntrySizes);
            if (!string.IsNullOrWhiteSpace(record.Status)) loss.Add(FileFormatDataLossCategories.EntryStatuses);
            if (record.Properties.Count > 0) loss.Add(FileFormatDataLossCategories.EntryProperties, record.Properties.Count);
            if (record.Kind != CatalogItemKind.File) loss.Add(FileFormatDataLossCategories.Entries);
        }

        return loss;
    }

    public async Task ReadAsync(string sourcePath, ICatalog catalog, CancellationToken cancellationToken = default)
    {
        await catalog.Items.ReplaceAsync(ReadRecordsAsync(sourcePath, cancellationToken), cancellationToken);
    }

    private async IAsyncEnumerable<CatalogItem> ReadRecordsAsync(string sourcePath,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var source = File.OpenRead(sourcePath);
        var document = await XDocument.LoadAsync(source, LoadOptions.None, cancellationToken);
        var root = document.Root;
        if (root is null || root.Name != XspfNamespace + "playlist")
        {
            throw new XspfRootException();
        }

        var index = 0;
        foreach (var track in root.Element(XspfNamespace + "trackList")?.Elements(XspfNamespace + "track") ?? [])
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ParseTrack(track) is { } entry)
            {
                yield return PlaylistRecord.Create(++index, entry.Path, entry.Title, artist: entry.Creator,
                    duration: entry.DurationMilliseconds, durationKey: PlaylistRecord.DurationMilliseconds);
            }
        }

    }

    public async Task<long> WriteAsync(string destinationPath, ICatalog catalog,
        CancellationToken cancellationToken = default)
    {
        var records = catalog.Items.Where(record => record.Kind == CatalogItemKind.File).ToAsyncEnumerable();
        cancellationToken.ThrowIfCancellationRequested();
        var tracks = new XElement(XspfNamespace + "trackList");
        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (record.Kind != CatalogItemKind.File)
            {
                continue;
            }

            var path = PlaylistRecord.PathOf(record);
            if (!string.IsNullOrWhiteSpace(path))
            {
                tracks.Add(BuildTrackElement(new XspfPlaylistEntry(path, PlaylistRecord.TitleOf(record),
                    PlaylistRecord.ArtistOf(record), PlaylistRecord.ReadInt(record, PlaylistRecord.DurationMilliseconds))));
            }
        }

        var xml = new XDocument(new XDeclaration("1.0", "UTF-8", null),
            new XElement(XspfNamespace + "playlist", new XAttribute("version", "1"), tracks));
        await using var target = PlaylistTextWriter.Open(destinationPath);
        await using var writer = PlaylistTextWriter.Create(target);
        await writer.WriteAsync(xml.ToString(SaveOptions.None).AsMemory(), cancellationToken);
        await writer.FlushAsync(cancellationToken);
        return target.Length;
    }

    private static XElement BuildTrackElement(XspfPlaylistEntry entry)
    {
        var track = new XElement(XspfNamespace + "track");
        track.Add(new XElement(XspfNamespace + "location", entry.Path));
        if (!string.IsNullOrWhiteSpace(entry.Title))
        {
            track.Add(new XElement(XspfNamespace + "title", entry.Title));
        }

        if (!string.IsNullOrWhiteSpace(entry.Creator))
        {
            track.Add(new XElement(XspfNamespace + "creator", entry.Creator));
        }

        if (entry.DurationMilliseconds.HasValue)
        {
            track.Add(new XElement(XspfNamespace + "duration", entry.DurationMilliseconds.Value));
        }

        return track;
    }

    private static XspfPlaylistEntry? ParseTrack(XElement track)
    {
        var location = track.Element(XspfNamespace + "location")?.Value?.Trim();
        if (string.IsNullOrWhiteSpace(location))
        {
            return null;
        }

        if (Uri.TryCreate(location, UriKind.Absolute, out var locationUri) && locationUri.IsFile)
        {
            location = PlaylistPathNormalizer.NormalizeFileUri(locationUri);
        }

        var title = track.Element(XspfNamespace + "title")?.Value?.Trim();
        var creator = track.Element(XspfNamespace + "creator")?.Value?.Trim();
        var durationValue = track.Element(XspfNamespace + "duration")?.Value?.Trim();
        var duration = int.TryParse(durationValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedDuration) ? Math.Max(0, parsedDuration) : (int?)null;

        return new XspfPlaylistEntry(location, EmptyAsNull(title), EmptyAsNull(creator), duration);
    }

    private static string? EmptyAsNull(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
