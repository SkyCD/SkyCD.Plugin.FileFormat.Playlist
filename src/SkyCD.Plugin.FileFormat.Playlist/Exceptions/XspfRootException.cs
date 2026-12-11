using System.IO;

namespace SkyCD.Plugin.FileFormat.Playlist.Exceptions;

public sealed class XspfRootException() : IOException("XSPF root element must be <playlist xmlns='http://xspf.org/ns/0/'>.");
