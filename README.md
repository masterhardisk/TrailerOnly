# TrailerOnly

A small Jellyfin plugin that creates movie entries for folders containing **only local trailers**.

Downloaded a trailer with Trailarr, but the movie does not appear in Jellyfin until the full film arrives? TrailerOnly makes that folder appear in your Movies library, with its local trailers and metadata from your enabled Jellyfin providers.

**Jellyfin 10.11.x / 12.4.x · Native API builds · No extra Docker container · No dummy video files**

[Descargar / Download](https://github.com/masterhardisk/TrailerOnly/releases/latest) · [Español](docs/README.es.md) · [Report an issue](https://github.com/masterhardisk/TrailerOnly/issues)

## What it does

- Recognizes local trailers next to a movie, or inside its `trailers/` subfolder.
- Creates a standard Jellyfin **Movie** entry, marked as a virtual placeholder because the full movie is unavailable.
- Filters Jellyfin's native **Recently Added** responses to exclude trailer-only movies and series without playable episodes, even if placeholder classification is missing.
- Uses Jellyfin's metadata and image providers for the title, synopsis and artwork.
- Exposes local trailers through Jellyfin's normal trailer API.
- Updates trailers during library scans. When the full film arrives, Jellyfin's normal movie scanner takes over.

TrailerOnly does not download trailers or movies, manage Radarr, or add its own upcoming-releases screen. Trailarr is optional: any tool can create the supported folder layout.

## Install

### Jellyfin plugin repository — recommended

After the first release has been published:

1. Open **Dashboard → Plugins → Repositories** in Jellyfin.
2. Add a repository named **TrailerOnly** with this URL:

   ```text
   https://github.com/masterhardisk/TrailerOnly/releases/latest/download/manifest.json
   ```

3. Open **Catalog**, find **TrailerOnly** and install it.
4. Restart Jellyfin.
5. Run **Scan All Libraries**, or scan the relevant Movies library.

If upgrading from version 0.1.0.1, restart Jellyfin and scan your Movies library. Existing trailer-only entries are reclassified as virtual without changing their IDs.

If an existing placeholder has no local trailers after a metadata replacement, restart with the updated plugin and scan the Movies library. TrailerOnly recovers trailer anchors even when their custom provider marker was lost, preserving the movie ID and rebuilding its native trailer entries.

Jellyfin 12.4 removed the old `ExtraIds` API. Updating from an earlier TrailerOnly build requires a restart and a Movies library scan to register the owned trailers correctly.

No plugin configuration is needed. Keep your usual movie metadata and image providers enabled if you want automatic descriptions and artwork.

### Manual installation

1. Download `TrailerOnly_<version>.zip` from [Releases](https://github.com/masterhardisk/TrailerOnly/releases/latest).
2. Stop Jellyfin.
3. Extract `Jellyfin.Plugin.TrailerOnly.dll` into a `TrailerOnly_<version>` subfolder of Jellyfin's **plugins directory**.
4. Start Jellyfin and scan your Movies library.

For the official Jellyfin Docker image, this is usually `/config/plugins/TrailerOnly_<version>/`. Replace `<version>` with the downloaded version, for example `TrailerOnly_0.1.0.12`. The directory can differ for other installations. Install the plugin in Jellyfin's configuration volume, not in the movie library. Do not copy Jellyfin's own DLLs alongside the plugin.

## Folder layout

Use a library with content type **Movies** and a separate folder for each movie.

Either layout works:

```text
Movies/
├── Voltron (2027)/
│   ├── Voltron (2027)-trailer.mkv
│   └── Voltron (2027) 2-trailer.mkv
└── Narnia (2027)/
    └── trailers/
        ├── Official Trailer.mp4
        └── Teaser.mp4
```

Jellyfin's naming rules also recognize `trailer.mp4`, `Movie.trailer.mp4`, `Movie_trailer.mp4` and `Movie- trailer.mp4`. Files directly in the movie folder need a recognized trailer name; files inside `trailers/` can have any video filename. Use a video format supported by Jellyfin. Empty files and incomplete downloads such as `.part` do not count as trailers.

A clear movie title and year improve identification. You can disambiguate a title using Jellyfin's folder ID syntax:

```text
Movies/Example (2027) [tmdbid-12345]/trailers/Official.mp4
Movies/Example (2027) [imdbid-tt1234567]/Example-trailer.mkv
```

The IDs above are examples; replace them with the actual movie ID. You can also use **Identify** in Jellyfin after the entry appears.

## Watching and updates

Open the movie and choose its trailer action. The button's name and placement depend on your Jellyfin client. Clients that exclude virtual items will also exclude these entries from their normal catalog. The Recently Added filter does not hide these entries from detail or local-trailer requests. A client must support local movie trailers; the plugin cannot add a missing button to a client. The main movie remains a placeholder until the full film is available.

When a full movie file is added to the same folder, scan the library again. TrailerOnly leaves that folder to Jellyfin's normal scanner. The full movie entry can have a different item ID, so favorites, playlists and other per-item state are not guaranteed to transfer from the placeholder.

New or removed trailers are picked up by library scans. Automatic monitoring depends on Jellyfin and the underlying filesystem; use a scheduled library scan if filesystem notifications are unavailable.

Plugin updates are delivered through Jellyfin's plugin repository. Restart Jellyfin after installing an update. Manual installations can replace the DLL while Jellyfin is stopped.

## Scope and limitations

- Ships separate native API builds for Jellyfin **10.11.x** (.NET 9) and **12.4.x** (.NET 10). Jellyfin selects the compatible archive automatically from the repository manifest. For manual installation, the ZIP with `_Jellyfin12` is for 12.4; the other ZIP is for 10.11. Other API versions are not verified.
- Creates entries only in Movies libraries with one folder per film. Mixed-content libraries, loose trailers at the library root, and arbitrary nested movie layouts are outside its scope. The Recently Added filter also handles existing TV series; it does not create series or episode entries.
- A folder containing a normal movie video, a `.disc` stub, or an unrecognized subdirectory is left to Jellyfin. Recognized extras folders and `extrafanart` / `extrathumbs` are allowed.
- Normal metadata downloads require an enabled provider, a matching movie record and network access. A future movie may have incomplete provider data.
- TrailerOnly uses an existing trailer file as the placeholder's internal path. It creates no `.disc`, dummy video or sidecar file, and does not rename or move media. Adding another trailer keeps the existing anchor; deleting that anchor can change the movie ID.
- Placeholder metadata lookup uses the movie folder's title and supported IDs. Standard `movie.nfo` and generic `poster.jpg` beside the movie are not imported by the plugin; use remote providers or Jellyfin's metadata/image editor for the placeholder.
- Uninstalling the plugin and scanning again removes trailer-only entries from the library. Your trailer files remain. Do not use Jellyfin's **Delete media** command as an uninstall procedure: that is a request to delete media files.

## Troubleshooting

**The movie does not appear:** confirm the plugin is active after a restart, the library type is Movies, the files are nonempty videos, and the naming matches an example above. Then scan the library. Check Jellyfin's logs for `TrailerOnly` or resolver errors.

**The entry appears but has no artwork:** check metadata/image providers and the title/year or ID. Use **Identify**, then refresh metadata.

**No trailer button:** check whether `/Items/<movie-id>/LocalTrailers` returns trailers, or try another client with local-trailer support. The plugin supplies native trailer entries, while clients decide how to display them.

When reporting a problem, include Jellyfin and plugin versions, the client, an example folder tree, and relevant logs with private information removed.

## Build and contribute

Install the .NET 9 and .NET 10 SDKs, then run:

```sh
dotnet test tests/TrailerOnly.Tests.csproj --configuration Release
python3 -m unittest discover -s tests -p 'test_*.py' -v
dotnet build Jellyfin.Plugin.TrailerOnly.csproj --configuration Release
dotnet test tests/TrailerOnly.Tests.csproj --configuration Release -p:JellyfinVersion=12.4.0
dotnet build Jellyfin.Plugin.TrailerOnly.csproj --configuration Release -p:JellyfinVersion=12.4.0
python3 scripts/package.py --version 0.1.0.0 --jellyfin12-dll bin/Release/net10.0/Jellyfin.Plugin.TrailerOnly.dll
```

The assembly is in `bin/Release/net9.0/`. Packaging writes an install ZIP and `manifest.json` to `artifacts/`.

The optional integration smoke test starts a disposable Jellyfin server and creates synthetic videos. It does not connect to your existing server:

```sh
python3 tests/smoke_test.py --server /path/to/jellyfin.dll --ffmpeg /path/to/ffmpeg --dotnet dotnet
```

Use a Jellyfin 10.11.0 or 12.4.0 server distribution, including its dependencies, and a compatible Jellyfin FFmpeg. For 12.4, add `--server-version 12.4.0 --plugin bin/Release/net10.0/Jellyfin.Plugin.TrailerOnly.dll` and use the .NET 10 host. Build the plugin before running this test. It checks movie visibility, local trailer playback information, repeat scans, trailer additions/removals, full-movie arrival and persistence after a server restart. Pass `--legacy-plugin /path/to/old/Jellyfin.Plugin.TrailerOnly.dll` to also verify an upgrade from 0.1.0.1, including removal from Recently Added without changing existing IDs. It does not test client UI or remote metadata services.

### Releases with GitHub Actions

Pull requests run tests and build a downloadable workflow artifact. Each push to `main` runs tests, builds the plugin and publishes a GitHub Release containing the ZIP and repository manifest. A manual workflow run on `main` can publish a release too. Version numbers follow `0.1.<run / 65535>.<run % 65535>`. No server credentials or external release service are needed; the release job uses GitHub's built-in token with repository-content write permission.

The first successful workflow creates the download and repository URLs used above. Until then, those URLs will not have release assets.

## License

[GNU GPL v3.0 or later](LICENSE).
