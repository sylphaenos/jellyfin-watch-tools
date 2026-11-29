# Watch Tools for Jellyfin

Watch Tools adds Watchlist, Watch History, Ratings, Hidden, and TV Recommendations (on web) to Jellyfin.

## Screenshots

<details>
<summary>Click to expand</summary>

![Jellyfin home screen showing a Watchlist row (using Home Screen Sections)](screenshot.webp)

|                                                                   |                                                             |
| ----------------------------------------------------------------- | ----------------------------------------------------------- |
| ![Watch Tools page with the Watchlist tab active](watchlist.webp) | ![Watch Tools page with the Hidden tab active](hidden.webp) |

</details>

## Features

- **Watchlist** – Save movies, shows, and episodes to watch later. Supports Home Screen Sections.
- **Watch History** – Keep track of movies and episodes you've watched.
- **My Ratings** – Rate movies, shows, seasons, and episodes using a 5-star version of Jellyfin's native rating system. When Jellyfin eventually implements their rating UI, these should transfer over cleanly.
- **Hidden List** – Hide movies, shows, and episodes you don't want to see.
- **TV Recommendations** – Get personalized TV show recommendations with new rows "Because you watched..." and "Because you like...", just like Jellyfin already does for Movies.

## Requirements

Before installing Watch Tools, make sure you have:

- Jellyfin 12.x
- [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation)
- [Plugin Pages](https://github.com/IAmParadox27/jellyfin-plugin-pages)

Optional:

- [Home Screen Sections](https://github.com/IAmParadox27/jellyfin-plugin-home-sections) – adds a Watchlist row to the home screen.

## Installation

1. Make sure you have File Transformation and Plugin Pages installed.
2. Download the [latest release](/releases).
3. Create a folder named `WatchTools_1.0.0.0` inside your Jellyfin plugins directory.
4. Copy `Jellyfin.Plugin.WatchTools.dll`, `meta.json` and `logo.png` into that folder.
5. Remove any older Watch Tools plugin folders.
6. Restart your Jellyfin server.
7. Hard-refresh your browser.

Once installed, you can find Watch Tools under **Dashboard → Plugins → Watch Tools**.

## Settings

Go to **Dashboard → Plugins → Watch Tools** to enable or disable individual features:

- Watchlist
- Watch History
- My Ratings
- Hidden List

Disabling features won't delete any data, so you can always re-enable them later.

## Known Limitations

- **Plugin Pages:** Without the Plugin Pages plugin, the Watch Tools page will not be available.
- **Hidden items:** Hiding only affects the Jellyfin web interface. Hidden items may still appear in native apps/other clients (although I confirmed Moonfin successfully hides them).
- **TV recommendations:** Only available in the Jellyfin web interface, under the Suggestions tab of TV libraries.
- **Language:** Currently supports English only.

## Building from Source

Requires the .NET 10 SDK, or Docker:

```bash
docker run --rm -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:10.0 \
  dotnet publish src/Jellyfin.Plugin.WatchTools.csproj -c Release -o out
```
## AI Usage
I'm an experienced software developer who is new to C#. I used AI chatbot tools to help develop the code in this plugin. All of it was carefully directed and reviewed by me, a human.
