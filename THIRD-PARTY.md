# Third-party software and data

Otium itself is MIT licensed (see `LICENSE`). The installer also carries, or the app relies on, the following.

## Shipped with the app

| Part | Licence |
|---|---|
| .NET runtime | MIT, (c) .NET Foundation and contributors |
| Windows App SDK, WinUI 3 | Microsoft Software License Terms for the Windows App SDK |
| Microsoft Edge WebView2 loader | BSD 3-Clause style, (c) Microsoft Corporation |
| Python runtime and standard library | Python Software Foundation License 2 (full text in `engine/python/PYTHON-LICENSE.txt`) |
| OpenSSL | Apache License 2.0 |
| libffi | MIT, (c) Anthony Green, Red Hat, Inc. and others |
| zlib, bzip2, liblzma, expat | zlib licence, bzip2 licence, public domain, MIT |
| Barlow Condensed | SIL Open Font License 1.1, (c) The Barlow Project Authors (full text in `Assets/BarlowCondensed-OFL.txt`) |

## Logos

Otium shows the logo of a service in one place, beside its name in the list of accounts you can connect, so that you find the one you mean. It says where your lists come from and nothing more.

- Every logo and name is a trademark of its owner. None of them is covered by Otium's licence, and you may not reuse them because of it.
- Otium is not made, sponsored or endorsed by any of these services, and is not affiliated with them.
- The logos are not used in Otium's own name, icon, website or Store pictures.
- **Do you own one of them and want it changed or removed?** Open an [issue](https://github.com/otium-library/otium/issues) and it is gone with the next version. Without its file in `native/Otium/Assets/Brands` the app shows a plain icon instead.

| Logo | From |
|---|---|
| "Sign in with Google" button | Google's own pictures, unchanged: [branding guidelines](https://developers.google.com/identity/branding-guidelines). Google is a trademark of Google LLC |
| Spotify | The black icon Spotify offers: [design guidelines](https://developer.spotify.com/documentation/design) |
| Simkl | The mark Simkl names for apps that use its API, in one colour: [API rules](https://api.simkl.org/api-rules) |
| TMDB | The logo TMDB offers to apps that use its API, in its own colours beside the credit and in one colour in the list: [logos and attribution](https://www.themoviedb.org/about/logos-attribution) |
| Steam | (c) 2026 Valve Corporation. Steam and the Steam logo are trademarks and/or registered trademarks of Valve Corporation in the U.S. and/or other countries: [branding guidelines](https://partner.steamgames.com/doc/marketing/branding) |
| MyAnimeList | Shown as the source of the lists that come from there. A trademark of MyAnimeList Co., Ltd. |
| AniList, Epic Games, IMDb, Letterboxd, Duolingo | Trademarks of their owners |

The one-colour drawings of Steam, AniList, MyAnimeList, Epic Games, IMDb, Letterboxd, Duolingo and TMDB come from [Simple Icons](https://github.com/simple-icons/simple-icons) 16.42.0 (CC0 1.0 for the collection; the marks in it stay with their owners).

## Used by the service (`service/`), not in the app

| Part | Licence |
|---|---|
| `@neondatabase/serverless` | MIT, (c) Neon |
| Barlow Condensed | SIL Open Font License 1.1 (full text beside it in `service/look`) |

## Data shown by the app

Otium asks these services directly from your computer. None of them endorses or certifies Otium. Titles, descriptions, covers and pictures belong to their owners.

| Service | Used for | Note |
|---|---|---|
| TMDB | Films, series, people, pictures | This product uses the TMDB API but is not endorsed or certified by TMDB. |
| JustWatch | Where a film or series streams, through TMDB | Named under "Where to watch" and in notifications about it |
| TVmaze | Series, episodes, cast | Data licensed under CC BY-SA 4.0, tvmaze.com |
| Simkl | Your lists, charts, scores | simkl.com |
| AniList | Anime, manga, characters | anilist.co |
| Kitsu | Descriptions of anime episodes, covers | kitsu.app |
| MangaDex | Covers of manga volumes, when you choose one | mangadex.org |
| Steam | Games, prices, reviews | Not affiliated with Valve |
| GOG | Covers of games | gog.com |
| Microsoft Store | Pictures, trailers and ratings of games that also came out for Xbox | microsoft.com |
| Open Library, Apple Books, Apple Music | Books, manga volumes, covers of songs | openlibrary.org, books.apple.com, music.apple.com |
| Deezer | Songs, albums, 30-second previews | deezer.com |
| IGDB | Games: descriptions, pictures, trailers, scores, series, how long they take | igdb.com, free for non-commercial use under the Twitch Developer Services Agreement |
| Wikipedia, Wikidata | What no other catalogue has | Text under CC BY-SA 4.0 |
| YouTube | Trailers, played by YouTube's own player | YouTube Terms of Service apply |
