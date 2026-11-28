# Playlists for SkyCD

Open a playlist as a catalog or save a catalog as a playlist.

## Install and use

In SkyCD 3, open **Options → Plugins → Browse**, search for **Playlists**, and install it. Restart SkyCD to load the plugin.

## Supported formats

[M3U and M3U8](https://en.wikipedia.org/wiki/M3U), [PLS](https://en.wikipedia.org/wiki/PLS_(file_format)), and [XSPF](https://www.xspf.org/spec).

## Run the tests

Run the test suite with the .NET 10 SDK and read access to the SkyCD GitHub Packages NuGet source.

    dotnet test tests/SkyCD.Plugin.FileFormat.Playlist.Tests/SkyCD.Plugin.FileFormat.Playlist.Tests.csproj -c Release

## License

[MIT](LICENSE). The [original SkyCD notice](NOTICE-SkyCD-BSD-2-Clause.txt) accompanies the extracted code.
