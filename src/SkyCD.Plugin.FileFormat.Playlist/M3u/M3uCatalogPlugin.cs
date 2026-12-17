using SkyCD.SDK.Extensions;
using SkyCD.SDK.Services;
using SkyCD.Plugin.FileFormat.Playlist.Export;
using SkyCD.Plugin.FileFormat.Playlist.Parsing;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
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

public sealed class M3uCatalogPlugin : IFileReader, IFileWriter
{
    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "skycd-m3u",
            DisplayName: "M3U Playlist",
            Extensions: [".m3u", ".m3u8"],
            MimeTypes: ["audio/x-mpegurl", "application/x-mpegURL"],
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

    public async Task<long> WriteAsync(string destinationPath, ICatalogReadRepository catalog,
        IReadOnlyDictionary<string, object?>? metadata = null, CancellationToken cancellationToken = default)
    {
        var records = catalog.QueryDocuments().Where(record => record.Kind == CatalogRecordKind.File).ToAsyncEnumerable();
        cancellationToken.ThrowIfCancellationRequested();
        await using var target = PlaylistTextWriter.Open(destinationPath);
        await using var writer = PlaylistTextWriter.Create(target);
        await writer.WriteLineAsync("#EXTM3U".AsMemory(), cancellationToken);
        await writer.WriteLineAsync(ReadOnlyMemory<char>.Empty, cancellationToken);

        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (record.Kind != CatalogRecordKind.File)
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
