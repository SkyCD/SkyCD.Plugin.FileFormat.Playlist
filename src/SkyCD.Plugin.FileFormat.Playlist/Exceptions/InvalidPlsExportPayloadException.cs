using System;

namespace SkyCD.Plugin.FileFormat.Playlist.Exceptions;

public sealed class InvalidPlsExportPayloadException() : InvalidOperationException("PLS payload must be a PLS playlist document or catalog rows.");
