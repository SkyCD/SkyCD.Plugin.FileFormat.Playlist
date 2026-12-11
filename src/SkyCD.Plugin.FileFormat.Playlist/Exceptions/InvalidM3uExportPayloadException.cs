using System;

namespace SkyCD.Plugin.FileFormat.Playlist.Exceptions;

public sealed class InvalidM3uExportPayloadException() : InvalidOperationException("M3U payload must be an M3U playlist document or catalog rows.");
