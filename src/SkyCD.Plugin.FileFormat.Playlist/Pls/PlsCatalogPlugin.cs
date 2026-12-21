using SkyCD.SDK.Database.Catalog.Queries;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;

using SkyCD.Plugin.FileFormat.Playlist.Exceptions;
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

namespace SkyCD.Plugin.FileFormat.Playlist.Pls;

public sealed class PlsCatalogPlugin : IFileReaderCapability, IFileWriterCapability
{
    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "skycd-pls",
            DisplayName: "PLS Playlist",
            Extensions: [".pls"],
            MimeTypes: ["audio/x-scpls", "audio/scpls"],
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
        var header = await reader.ReadLineAsync(cancellationToken);
        if (!string.Equals(header?.Trim(), "[playlist]", StringComparison.OrdinalIgnoreCase))
        {
            throw new PlsHeaderException();
        }

        var lines = new List<string>();
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            lines.Add(line);
        }

        var values = ParseKeyValue(lines);
        var recordIndex = 0;
        foreach (var (key, value) in values.OrderBy(pair => pair.Value, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!key.StartsWith("File", StringComparison.OrdinalIgnoreCase)
                || !int.TryParse(key.AsSpan("File".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var index)
                || string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            values.TryGetValue(FormattableString.Invariant($"Title{index}"), out var title);
            var size = values.TryGetValue(FormattableString.Invariant($"Length{index}"), out var length)
                && long.TryParse(length, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? Math.Max(0, parsed) : 0;
            yield return PlaylistRecord.Create(++recordIndex, value.Trim(), title, size);
        }

    }

    public async Task<long> WriteAsync(string destinationPath, ICatalog catalog,
        CancellationToken cancellationToken = default)
    {
        var records = catalog.Items.Where(record => record.Kind == CatalogItemKind.File).ToAsyncEnumerable();
        cancellationToken.ThrowIfCancellationRequested();
        await using var target = PlaylistTextWriter.Open(destinationPath);
        await using var writer = PlaylistTextWriter.Create(target);
        await writer.WriteLineAsync("[playlist]".AsMemory(), cancellationToken);

        var count = 0;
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

            count++;
            var fileLine = FormattableString.Invariant($"File{count}={path}");
            await writer.WriteLineAsync(fileLine.AsMemory(), cancellationToken);
            if (PlaylistRecord.TitleOf(record) is { } title && !string.IsNullOrWhiteSpace(title))
            {
                var titleLine = FormattableString.Invariant($"Title{count}={title}");
                await writer.WriteLineAsync(titleLine.AsMemory(), cancellationToken);
            }

            var sizeLine = FormattableString.Invariant($"Length{count}={record.Size}");
            await writer.WriteLineAsync(sizeLine.AsMemory(), cancellationToken);
        }

        var countLine = FormattableString.Invariant($"NumberOfEntries={count}");
        await writer.WriteLineAsync(countLine.AsMemory(), cancellationToken);
        await writer.WriteLineAsync("Version=2".AsMemory(), cancellationToken);
        await writer.FlushAsync(cancellationToken);
        return target.Length;
    }

    private static Dictionary<string, string> ParseKeyValue(IEnumerable<string> lines)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith(';'))
            {
                continue;
            }

            var separator = trimmed.IndexOf('=');
            if (separator <= 0 || separator == trimmed.Length - 1)
            {
                continue;
            }

            values[trimmed[..separator].Trim()] = trimmed[(separator + 1)..].Trim();
        }

        return values;
    }
}
