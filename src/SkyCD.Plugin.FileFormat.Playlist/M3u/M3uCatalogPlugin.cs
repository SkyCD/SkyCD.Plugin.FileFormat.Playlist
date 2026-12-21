using SkyCD.SDK.Database.Catalog.Queries;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;

using SkyCD.Plugin.FileFormat.Playlist.Export;
using SkyCD.Plugin.FileFormat.Playlist.Parsing;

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
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using System;

namespace SkyCD.Plugin.FileFormat.Playlist.M3u;

public sealed class M3uCatalogPlugin : IFileReaderCapability, IFileWriterCapability
{
    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "skycd-m3u",
            DisplayName: "M3U Playlist",
            Extensions: [".m3u", ".m3u8"],
            MimeTypes: ["audio/x-mpegurl", "application/x-mpegURL"],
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
        using var reader = new StreamReader(sourcePath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        string? pendingTitle = null;
        int? pendingDuration = null;
        var index = 0;
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (trimmed.StartsWith('#'))
            {
                if (TryParseExtInf(trimmed, out var title, out var duration))
                {
                    pendingTitle = title;
                    pendingDuration = duration;
                }

                continue;
            }

            yield return PlaylistRecord.Create(++index, trimmed, pendingTitle,
                duration: pendingDuration, durationKey: PlaylistRecord.DurationSeconds);
            pendingTitle = null;
            pendingDuration = null;
        }

    }

    public async Task<long> WriteAsync(string destinationPath, ICatalog catalog,
        CancellationToken cancellationToken = default)
    {
        var records = catalog.Items.Where(record => record.Kind == CatalogItemKind.File).ToAsyncEnumerable();
        cancellationToken.ThrowIfCancellationRequested();
        await using var target = PlaylistTextWriter.Open(destinationPath);
        await using var writer = PlaylistTextWriter.Create(target);
        await writer.WriteLineAsync("#EXTM3U".AsMemory(), cancellationToken);
        await writer.WriteLineAsync(ReadOnlyMemory<char>.Empty, cancellationToken);

        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (record.Kind != CatalogItemKind.File)
            {
                continue;
            }

            var path = PlaylistRecord.PathOf(record);
            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            var title = PlaylistRecord.TitleOf(record);
            var duration = PlaylistRecord.ReadInt(record, PlaylistRecord.DurationSeconds);
            if (!string.IsNullOrWhiteSpace(title) || duration.HasValue)
            {
                var info = FormattableString.Invariant($"#EXTINF:{duration.GetValueOrDefault(-1)},{title}");
                await writer.WriteLineAsync(info.AsMemory(), cancellationToken);
            }

            await writer.WriteLineAsync(path.AsMemory(), cancellationToken);
            await writer.WriteLineAsync(ReadOnlyMemory<char>.Empty, cancellationToken);
        }

        await writer.FlushAsync(cancellationToken);
        return target.Length;
    }

    private static bool TryParseExtInf(string value, out string? title, out int? durationSeconds)
    {
        title = null;
        durationSeconds = null;
        if (!value.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var payload = value["#EXTINF:".Length..];
        var commaIndex = payload.IndexOf(',');
        if (commaIndex < 0)
        {
            return false;
        }

        var durationText = payload[..commaIndex].Trim();
        var titleText = payload[(commaIndex + 1)..].Trim();
        if (int.TryParse(durationText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var duration))
        {
            durationSeconds = duration;
        }

        if (!string.IsNullOrWhiteSpace(titleText))
        {
            title = titleText;
        }

        return true;
    }
}
