namespace SkyCD.Plugin.FileFormat.Playlist.Xspf.Models;

internal sealed record XspfPlaylistEntry(string Path, string? Title, string? Creator, int? DurationMilliseconds);
