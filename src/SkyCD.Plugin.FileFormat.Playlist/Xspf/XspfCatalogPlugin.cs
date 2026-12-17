using SkyCD.SDK.Extensions;
using SkyCD.SDK.Services;
using SkyCD.Plugin.FileFormat.Playlist.Exceptions;
using SkyCD.Plugin.FileFormat.Playlist.Export;
using SkyCD.Plugin.FileFormat.Playlist.Parsing;
using SkyCD.Plugin.FileFormat.Playlist.Xspf.Models;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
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

public sealed class XspfCatalogPlugin : IFileReader, IFileWriter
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

    public async Task<IReadOnlyList<FileFormatDataLossItem>> AssessDataLossAsync(string fileName,
        ICatalogReadRepository catalog, CancellationToken cancellationToken = default)
    {
        var records = catalog.ReadDocumentsAsync(cancellationToken);
        var entries = await records.Select(static record => new FileFormatDataLossEntry(record.Id, record.ParentId,
                record.Name, record.Kind.ToString(), record.Size, record.Status,
                record.Properties.ToDictionary(static pair => pair.Key, static _ => (string?)null)))
            .ToArrayAsync(cancellationToken);
        var request = new FileFormatDataLossRequest(SupportedFormat.FormatId, fileName, entries, [], "en");
        var loss = FileFormatDataLossAssessmentBuilder.AssessEntries(request, FileFormatEntryFieldSupport.None).ToList();
        var omitted = entries.Where(entry => !string.Equals(entry.Kind, nameof(CatalogRecordKind.File), StringComparison.OrdinalIgnoreCase)).ToArray();
        if (omitted.Length > 0)
        {
            loss.Add(new FileFormatDataLossItem(FileFormatDataLossCategories.Entries, "omittedNonFileEntries", omitted.Length, omitted[0].Name));
        }

        return loss;
    }

    public FileReadResult ReadAsync(string sourcePath, CancellationToken cancellationToken = default)
        => new(ReadRecordsAsync(sourcePath, cancellationToken), ReadOnlyDictionary<string, object?>.Empty);

    private async IAsyncEnumerable<CatalogRecord> ReadRecordsAsync(string sourcePath,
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

    public async Task<long> WriteAsync(string destinationPath, ICatalogReadRepository catalog,
        IReadOnlyDictionary<string, object?>? metadata = null, CancellationToken cancellationToken = default)
    {
        var records = catalog.QueryDocuments().Where(record => record.Kind == CatalogRecordKind.File).ToAsyncEnumerable();
        cancellationToken.ThrowIfCancellationRequested();
        var tracks = new XElement(XspfNamespace + "trackList");
        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (record.Kind != CatalogRecordKind.File)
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
