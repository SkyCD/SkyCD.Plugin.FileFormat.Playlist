[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.FileFormat.Playlist?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.FileFormat.Playlist?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Playlist/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.FileFormat.Playlist/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Playlist/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.FileFormat.Playlist/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Playlist/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# Playlists

A playlist is a small text file that lists the tracks you want to hear. This plugin lets SkyCD open
playlist files as a catalog, so you can browse and search the tracks in one, and it lets you save a
catalog back as a playlist. SkyCD reads [M3U](https://en.wikipedia.org/wiki/M3U), which stores one
file location per line, [PLS](https://en.wikipedia.org/wiki/PLS_(file_format)), which stores numbered
entries, and [XSPF](https://www.xspf.org/spec), short for XML Shareable Playlist Format, which stores
the same list as an XML document. A playlist holds file locations and a few details per entry, so an
imported playlist is a flat list rather than a catalog with folders, notes and tags.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "Playlists" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download the latest `SkyCD.Plugin.FileFormat.Playlist.<version>.nupkg` from the
   [releases page](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Playlist/releases).
2. A `.nupkg` file is a ZIP archive: extract it and copy the files from `lib/net10.0/` (the plugin
   assembly and its `.deps.json`) into a new folder under your SkyCD plugin folder (set under
   **Options → Plugins → Plugin folder**). The package carries no copy of the SkyCD SDK assembly,
   because SkyCD provides that one itself.
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

The same package is published to the SkyCD GitHub Packages feed, and the marketplace feed lists
every released version, so the marketplace route is the simplest one.

## Opening and saving

Choose **File → Open...** (`Ctrl+O`), set the file type list to **M3U Playlist**, **PLS Playlist**
or **XSPF Playlist**, and pick a file such as `my-tracks.m3u`. SkyCD loads it as a catalog. To save
a catalog in one of these formats, choose **File → Save as...** (`F12`) and keep the type you want.
The plugin adds no settings page and no window of its own.

## What this plugin supports

Opening a playlist:

- **Tracks**: each entry in the playlist becomes one file entry, named after the file part of its
  location, for example `around_the_world.mp3`. Entries arrive in a flat list, because a playlist
  has no folders.
- **Internet radio**: an entry can be a web address instead of a file, for example
  `https://radio.example.com/live.mp3`. Those open too.
- **Titles and playing time**: on Properties (`Alt+Enter`), every entry carries `Path`, the text
  taken from the playlist, plus `Title` when the playlist had one. An M3U file keeps the playing
  time in whole seconds as `DurationSeconds`, and an XSPF file keeps it in milliseconds as
  `DurationMilliseconds`.
- **Artist**: only XSPF has a place for one, stored as `Artist`.
- **File size**: only PLS records one, from the `Length` value of each entry. M3U and XSPF entries
  arrive with no size.
- **Order**: an M3U file keeps the order of its lines. A PLS file numbers its entries, and those
  numbers do not have to follow the order in the file, so SkyCD sorts PLS entries by their path.
- **Accented names**: M3U and PLS files are read as UTF-8, including files that start with a byte
  order mark, so names with accents come through. A `file://` address in an XSPF file becomes a
  normal path.

Saving a catalog as a playlist:

- SkyCD writes the entries that point at a file. Before it writes, it shows you what the playlist
  cannot hold and lets you cancel.
- **M3U**: a `#EXTM3U` header, then each entry as a `#EXTINF` line holding the title and the playing
  time in seconds when the entry has one, followed by its path. An entry with neither is written as
  its path alone.
- **PLS**: a `[playlist]` header, then `File`, `Title` and `Length` lines per entry, with the entry
  count and the format version at the end.
- **XSPF**: one `<track>` per entry with its location, plus the title, the artist and the playing
  time when the entry has them.
- All three are written as UTF-8 text. Saving over an existing file replaces that file.

Not supported:

- **Folders, discs and other non-file entries**: a playlist holds a flat list of files, so those
  entries are left out of the saved file.
- **Catalog details a playlist cannot hold**: statuses, notes, tags, custom properties and the folder
  structure are not written. SkyCD lists them before saving.
- **Fields the format does not have**: M3U and PLS carry no artist, PLS carries no playing time, and
  M3U and XSPF carry no file size.
- **Extra XSPF values**: album, image, annotation and the other XSPF elements are ignored when
  opening.
- **Extra M3U lines**: comment lines other than `#EXTINF`, such as a group or album tag, are ignored.
- **Relative paths**: an entry stored as a relative path keeps that text after opening, because
  SkyCD does not resolve it against the playlist's own folder.
- **Broken files**: a PLS file that does not start with `[playlist]`, or an XSPF file whose root
  element is not a playlist in the `http://xspf.org/ns/0/` namespace, produces an error message
  instead of a half imported catalog.

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Playlist/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK, at the version pinned in `global.json`. The plugin and
  its tests build from the published `SkyCD.SDK` and `SkyCD.Testing` packages, so no SkyCD checkout
  is needed. Restore needs access to the SkyCD GitHub Packages feed configured in `NuGet.Config`.
- Build and test. The repository has no solution file, so build the projects directly:

      dotnet build src/SkyCD.Plugin.FileFormat.Playlist/SkyCD.Plugin.FileFormat.Playlist.csproj -c Release
      dotnet test tests/SkyCD.Plugin.FileFormat.Playlist.Tests/SkyCD.Plugin.FileFormat.Playlist.Tests.csproj -c Release

  The tests use sample playlist files kept in the repository and write their own output files.

Licensed under [MIT](LICENSE). The plugin bundles no third-party code, artwork or native library.