using System.IO;

namespace SkyCD.Plugin.FileFormat.Playlist.Exceptions;

public sealed class PlsHeaderException() : IOException("PLS file must start with [playlist] header.");
