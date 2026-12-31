<p align="center"><img src="docs/logo.png" width="128" alt="Otium logo: an amber sun resting in a pale bowl"></p>

<h1 align="center">Otium</h1>

<p align="center">
  <b>Everything you watch, play, read and hear, in one place on your PC.</b><br>
  <i>Otium</i> (OH-tee-um) is the Roman word for time that is your own.
</p>

<p align="center">
  <a href="https://github.com/otium-library/otium/actions/workflows/tests.yml"><img alt="Tests" src="https://github.com/otium-library/otium/actions/workflows/tests.yml/badge.svg"></a>
  <a href="https://github.com/otium-library/otium/releases/latest"><img alt="Latest version" src="https://img.shields.io/github/v/release/otium-library/otium?label=version&color=FFB454"></a>
  <img alt="Windows 10 and 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4">
  <img alt="WinUI 3" src="https://img.shields.io/badge/WinUI-3-005FB8">
  <img alt="C# on .NET 10" src="https://img.shields.io/badge/C%23-.NET%2010-512BD4?logo=dotnet&logoColor=white">
  <img alt="Python 3.10 or newer, standard library only" src="https://img.shields.io/badge/Python-3.10%2B%20%C2%B7%20no%20dependencies-3776AB?logo=python&logoColor=white">
  <a href="LICENSE"><img alt="MIT licence" src="https://img.shields.io/badge/licence-MIT-2EA44F"></a>
</p>

<p align="center">
  <a href="https://otium-library.vercel.app"><b>Website</b></a> ·
  <a href="https://otium-library.vercel.app/download"><b>Download for Windows</b></a> ·
  <a href="https://apps.microsoft.com/detail/9P35J2MG8DQH"><b>Microsoft Store</b></a> ·
  <a href="CHANGELOG.md">What is new</a> ·
  <a href="docs/PRIVACY.md">Privacy policy</a> ·
  <a href="CONTRIBUTING.md">Contributing</a>
</p>

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/light-home.jpg">
  <img src="docs/home.jpg" alt="The home screen of Otium: a big picture of the next episode, and a row of series to carry on with">
</picture>

---

## Table of contents

- [Get Otium](#get-otium)
- [Overview](#overview)
- [The problem](#the-problem)
- [How Otium works](#how-otium-works)
- [Screenshots](#screenshots)
- [Features](#features)
- [Connect your accounts](#connect-your-accounts)
- [One title, one page](#one-title-one-page)
- [Where suggestions come from](#where-suggestions-come-from)
- [Keys](#keys)
- [Privacy](#privacy)
- [Architecture](#architecture)
- [Tech stack](#tech-stack)
- [For developers](#for-developers)
- [Settings for testing](#settings-for-testing)
- [Project structure](#project-structure)
- [The engine's interface](#the-engines-interface)
- [Your files](#your-files)
- [Testing and quality](#testing-and-quality)
- [Releases](#releases)
- [Good to know](#good-to-know)
- [Contributing](#contributing)
- [Licence](#licence)

---

## Get Otium

Both ways are free. Choose one of them: each keeps a library of its own.

| | Microsoft Store | Installer |
|---|---|---|
| **Get it** | [Otium Library](https://apps.microsoft.com/detail/9P35J2MG8DQH) | [Download it](https://otium-library.vercel.app/get), or take `Otium-Setup-<version>.exe` from the [latest release](https://github.com/otium-library/otium/releases/latest) |
| **Updates** | By the Store. New versions arrive there later | By Otium itself, put in when you close the app |
| **Beta versions** | No | Yes, under **Settings**, **Updates** |
| **Signed** | By Microsoft, so Windows asks nothing | Not yet: Windows may say it does not know the publisher. *More info*, then *Run anyway*, continues |

You need 64-bit Windows 10 (version 2004 or newer) or Windows 11 and about 100 MB of disk space. There is nothing else to install first, and the installer needs no administrator rights. The SHA-256 of every installer is on its release page, if you want to check the file.

To remove it: Windows Settings, Apps, Otium. With the installer version your library stays unless you tick the box that says otherwise. The Store version takes its library with it.

---

## Overview

Your films are on Letterboxd, your series on Simkl, your anime on MyAnimeList, your games on Steam and your music on Spotify. **Otium** reads them all, puts them together in one library, and shows what is worth your time next.

1. **It gathers.** Lists, ratings, hours and progress come from the sites and apps you already use. Nothing has to be typed in again.
2. **It joins.** A title that is on three of your sites appears once, with each site's rating beside it.
3. **It suggests.** Picks from outside your library, each with a plain reason, next to what is popular with everybody.
4. **It keeps your sites up to date**, as far as each of them allows, and only where you switched it on.

It works without any account as well: say what you like, or just start adding.

> **Your library is a folder on your own PC.** You need no account, there are no statistics and there are no ads.

---

## The problem

| What happens today | What Otium does about it |
|---|---|
| Every kind of thing has its own site, and none of them knows the others | One library for films, series, anime, games, manga, books and music |
| The same film is rated on one site and still "to watch" on another | The sites are compared title by title, and you see what each of them lacks |
| Suggestions come with no reason, or with something to sell | Every suggestion says why it is there, and nothing is sponsored |
| A list that lives on somebody else's site is gone when the site is | Your library is made of plain files in your own folder, with daily copies |
| Choosing takes longer than watching | The Lounge picks something for tonight |

---

## How Otium works

```mermaid
flowchart LR
    A["<b>Read</b><br/>Accounts you connect,<br/>Steam and Epic on this PC,<br/>files you exported"] --> B["<b>Join</b><br/>One entry for each title,<br/>every rating kept"]
    B --> C["<b>Enrich</b><br/>Covers, episodes, cast,<br/>trailers, scores"]
    C --> D["<b>Show</b><br/>Your library, what is next,<br/>suggestions with a reason"]
    D --> E["<b>Give back</b><br/>Changes go to your sites,<br/>if you switched that on"]
```

Lists are read again once they are 12 hours old, when Otium starts and while it stays open. *Update now* does it at once. Whatever you change shows at once on every screen.

---

## Screenshots

**A series.** Every season and episode, with pictures and scores.
![The page of a series with its seasons and episodes](docs/series.jpg)

**The ratings map.** How good each episode was, season by season.
![A grid of episode ratings, season by season](docs/ratings-map.jpg)

| A film, and what you thought of it | An album you can listen into |
|---|---|
| ![The page of a film with your rating](docs/film.jpg) | ![The page of an album with its songs](docs/album.jpg) |

| A game, also one Steam does not sell | The Lounge, when you cannot decide |
|---|---|
| ![The page of a game with scores and trailers](docs/game.jpg) | ![The shuffle has picked a title](docs/lounge.jpg) |

**The light theme.** As rich as the dark one: the picture melts into a light page.

| A section | A title |
|---|---|
| ![The anime section in the light theme](docs/light.jpg) | ![The page of a series in the light theme](docs/light-series.jpg) |

---

## Features

**Your library**
- Films, series, anime, games, manga, books and music, each with a section of its own
- Add, rate, finish or plan anything with a right click, whether you have an account somewhere or not
- Favourites and notes, and a plan of what you want to get to
- Tier lists of your own, as many as you like: give one a name, find titles by director, genre, years and more, collect them under "Unranked", drag the covers between S and F, and save the list as a picture
- Your year: what you finished, played, heard and learned, month by month, and as a story that plays by itself over the whole window and whose last page you can save as a picture. Otium writes down what grows on your PC, because most sites only know totals.
- Your own order of sections, your accent colour, dark or light, and the cover you like best for any title

**A real page for every title**
- Seasons and episodes with pictures and scores, trailers, screenshots, posters, cast, reviews and where to watch
- The rest of the series, and what is like it
- Pages for people and albums, with what you already know of them
- For Steam games: your achievements with the day you got each, how rare they are, how close you are to the next, and what the game itself counted

**Finding something**
- One search that asks many catalogues at once, for titles, people, artists and albums
- Browse by genre, or by language: 34 of them, those spoken where you are first
- Suggestions from outside your library, and lists of the best and the most popular
- What is coming up, and games that are given away, checked again the minute Epic changes them
- Your recent searches, and what you opened from them
- Mobile games too: what is popular on phones, and news of the games you follow, such as Clash Royale and Clash of Clans

**The Lounge**
- A shuffle through your plan, or through what you do not know yet, by kind, genre and mood
- Three small games: two titles meet, a scene that gets clearer, a song one second at a time

**Notifications, if you want them**
- Games given away, sales on your wishlist, new episodes, release days, updates of games you follow, titles you can now watch at home, sequels of what you liked, new albums and milestones
- A bell beside the search shows how many you have not read. Read them all, clear them all, or dismiss one at a time
- Off until you switch them on, each kind by itself, quiet at night, never twice

**On several PCs, if you want it**
- Online sync through a hidden folder in your own Google Drive, which only Otium can open

**A profile to show, if you want one**
- A page of your own with your favourites, ratings, playtime, achievements and what you finished lately. It opens in any browser
- Everything you have, if you like: a shelf of films, series, anime, games, books, manga and songs, each with "See all", a search and a sort
- A click on a title shows what that person did with it: their rating, when they finished it, their hours, and each achievement they unlocked
- You choose every part of it, their order, the banner and what stands first, and whether everybody can open it or only people with your link. Off until you switch it on, and deleted with one button

**Part of Windows**
- Links to Steam, Spotify and Epic Games open the app when you have it, and the web page when you do not
- Everything works with the mouse, with the keys alone, or with an Xbox, PlayStation or Switch controller, on a desk or on a television
- About 110 to 200 MB of memory for the window and 50 to 65 MB for the engine while in use. Minimized, the window gives nearly all of it back

---

## Connect your accounts

Press your picture (top right), then **Accounts**. Otium never asks for the password of another site.

| Account | How to connect | What you get |
|---|---|---|
| **Simkl** | Press *Connect*. simkl.com opens with the code filled in, and you accept | Films, series and anime, with ratings and episodes |
| **AniList** | Sign in there and accept, or type your name if the list is public | Anime and manga |
| **MyAnimeList** | Press *Connect* and accept there | Anime and manga |
| **IMDb** | Press *Get my lists* and export them there. Otium takes the files by itself | Ratings and watchlist |
| **Letterboxd** | Press *Get my lists* and export your data there. Otium takes the ZIP by itself | Films, ratings, dates, likes, watchlist |
| **Steam** | Nothing to do: it is read from Steam on this PC | Games, hours, wishlist |
| **Epic Games** | Nothing to do: it is read from the Epic launcher on this PC | Your games |
| **Spotify** | One click when Spotify is on this PC, or paste the link to your profile | Public playlists |
| **Duolingo** | Type your name there | Courses and XP |
| **TMDB** (optional) | Paste a free key | The whole catalogue in every language, more about people, trailers, and where to watch |

### When you change something in Otium

Everything you add, rate or finish is saved in Otium at once. Where it goes from there depends on what each site allows.

| Site | What happens |
|---|---|
| **Simkl** | Sent by itself, once you have switched that on |
| **AniList, MyAnimeList** | Sent by itself, once you have signed in to it from Otium and switched that on |
| **Letterboxd** | It takes no changes from other apps, but it takes a file. One button on *Your sites* makes it, with everything new, and opens the right page |
| **IMDb** | It takes neither. *Your sites* goes through what is missing, one page and one click for each title |
| **Steam, Epic Games** | They accept no such changes from other apps. One button opens the exact page |

*Your sites* is in the menu under your picture: a card for each site with one button, and *Sync everything* for all of them. Rate in stars out of five or in numbers out of ten; under your rating you see what each site gets, in its own way of counting, and choose which ones get it. Nothing is sent until you press a button for it or switch *Keep my sites in step* on. Otium never deletes anything on a site.

---

## One title, one page

Sites do not agree on names, years or even on what is a game and what is a series. This is how Otium decides, in [`scripts/core.py`](scripts/core.py):

| Question | Answer |
|---|---|
| **Are these two the same title?** | Yes, if they share a number (IMDb, TMDB, MyAnimeList, AniList, Steam and others), or the same kind, name and year. For games the name is enough |
| **What if a film was made twice?** | Films and series are only matched by name alone when neither a year nor a number is known. Remakes stay apart |
| **Which rating counts?** | All of them are kept, side by side. The one you gave in Otium comes first |
| **Finished on one site, planned on another?** | The stronger word wins: finished beats planned |
| **Anime on one site, a TV series on another?** | Anime |
| **What if you correct something?** | Your own change outweighs every site, and stays when the lists are read again |

---

## Where suggestions come from

There is no AI model behind them, only arithmetic you can read in [`scripts/world.py`](scripts/world.py). It weighs four things: what you rated 8 or higher or marked as a favourite, how far each genre sits above or below your own average, how other people rated a title and how many of them there were, and, for games, what you put hours into.

Each card then says the plainest true reason:

> *Because you liked Dark and Arrival* · *You rate Mystery 8.4 on average* · *Strategy and Simulation, like games you put hours into* · *Loved by the few who found it*

- Only true statements about your own list are used as a reason.
- A title without a rating does not count as one you disliked.
- A later season is only suggested to somebody who saw the one before.
- *Not for me* takes a title out of every row. The search still finds it.

---

## Keys

| | |
|---|---|
| Arrow keys, Enter, Esc | Move, open, go back |
| Ctrl+F | Search |
| 1 to 9 | The sections in the top bar, from the left |
| F11 | Full screen |
| Shift+F10 on a cover | Its menu |
| K, J, L in a video | Pause, 10 seconds back, 10 seconds on |
| F1 | All keys and buttons |
| Right click | Add, rate, put in a tier list or set a status without opening the title |
| S, A, B, C, D, F or U (unranked) on a cover in a tier list | Move it to that row. Shift and an arrow move it by one, Delete takes it out |

## Controller

| Xbox | PlayStation | |
|---|---|---|
| Left stick or arrows | Left stick or arrows | Move |
| Right stick | Right stick | Scroll |
| A | Cross | Open or press. In a text box it opens letters on the screen |
| B | Circle | Back |
| X | Square | What you can do with a cover. In a video: pause. On a notification: dismiss |
| Y | Triangle | Search |
| LB, RB | L1, R1 | The section before or after |
| LT, RT | L2, R2 | Scroll by a page. In a video: 10 seconds back or on |
| Menu | Options | Your profile, settings and accounts |
| View | Create | Full screen |

Otium shows the signs of the controller you hold. It runs on Windows; it is not an app for the consoles themselves.

---

## Privacy

- **On your PC.** Your library, settings and sign-ins are in a folder of your own, `%APPDATA%\Otium` for the installer version. No account is needed, and there are no statistics and no ads.
- **Locked.** Sign-ins and keys are locked with Windows' own protection. A copy of the file is of no use on another PC.
- **Looked after.** What only you can make (ratings, notes, added titles, settings) has daily copies in `backups`, and a damaged file is repaired from them by itself.
- **Online sync is off** until you sign in with Google. It then keeps a copy in a hidden folder of your own Google Drive, which only Otium can open. Your sign-ins and keys stay on each PC. If you have no name or picture in Otium yet, it takes those of your Google account.
- **Your profile online is off** until you make one. Then the parts you choose, and nothing else, are kept on Otium's service so that others can see them. Switching it off empties it, and *Delete my profile* removes it from the database at once. Google only confirms that it is you: Otium does not learn your name or email address from it.
- **Who Otium talks to:** the accounts you connect, public catalogues and their picture servers, and GitHub to look for a new version. The catalogues receive what you search for or open: a name, a tag or a public number.
- **One small service.** IGDB and MyAnimeList want a secret that cannot be put in an app, so a service of Otium keeps it. Profiles are kept there as well. For games it is sent what you type in the search and the name or number of a game, and nothing about you. For MyAnimeList it passes the permission on to your PC and keeps nothing of it. Its code is in [`service/`](service).
- **Trailers** are played by YouTube's own player inside the app, only after you press it.

The whole [privacy policy](docs/PRIVACY.md) is one page. The full list of services and licences is in [THIRD-PARTY.md](THIRD-PARTY.md).

---

## Architecture

```mermaid
flowchart TB
    subgraph PC["Your PC"]
      W["<b>Window</b><br/>WinUI 3 and C#, compiled ahead of time<br/>draws and asks, stores nothing itself"]
      E["<b>Engine</b><br/>Python, standard library only<br/>reads, joins, suggests, sends"]
      F[("<b>Your folder</b><br/>JSON files and pictures")]
      L["Steam and Epic Games<br/>on this PC"]
      W <-->|"127.0.0.1:8765"| E
      E <--> F
      L --> E
    end
    S["<b>Otium's small service</b><br/>keeps two secrets, and the profiles<br/>people chose to show"]
    A["<b>Your accounts</b><br/>Simkl, AniList, MyAnimeList,<br/>Spotify, Duolingo"]
    C["<b>Public catalogues</b><br/>TMDB, TVmaze, Steam, Deezer,<br/>Open Library, Wikipedia and more"]
    D["<b>Your Google Drive</b><br/>hidden folder, only if you want sync"]
    E <--> A
    E --> C
    E --> S
    S --> I["IGDB and MyAnimeList's sign-in"]
    E <-.-> D
    S <-.-> B[("Profiles, only if you make one")]
    V["Friends, in any browser"] -.-> S
```

- **Two programs, one app.** The window starts the engine hidden and talks to it on an address only this PC can reach. The Store version uses port 8766, so both can be installed.
- **The engine decides, the window draws.** What a screen shows arrives ready-made, so the window never has to hold a whole library.
- **Every site can fail.** Each one is asked by itself. If one is down, its last answer stays and the others go on.
- **No database on your PC.** The library is built from the sites' lists and your own changes. Lose it, and it is built again.

---

## Tech stack

| Layer | Technology |
|---|---|
| Window | C#, .NET 10, WinUI 3 (Windows App SDK), Native AOT, WebView2 for trailers |
| Engine | Python 3.10 or newer, standard library only: no packages to install or keep safe |
| Storage | JSON files and pictures in your own folder; Windows' DPAPI for sign-ins and keys |
| Sync | Google Drive's app folder, in the person's own account |
| Service | JavaScript functions on Vercel; a Postgres database at Neon for profiles, with its driver as the only dependency |
| Installer | Its own, in C#, with a trimmed copy of Python inside; MSIX for the Microsoft Store |
| Tests | Python's `unittest`, and a tour through every main screen of the real window; GitHub Actions |
| Type | Barlow Condensed for titles, Segoe UI for everything else |

---

## For developers

### What you need

- Windows 10 or 11, 64-bit
- Python 3.10 or newer
- To build the window: the .NET 10 SDK and the C++ build tools of Visual Studio
- Node.js 22.13 or newer, only for the tests of the service

### Start

```powershell
git clone https://github.com/otium-library/otium.git
cd otium

# The tests need no internet and no real library
python -m unittest discover -s tests

# Build the app into native/out/app
native/Otium/build.ps1
```

### Everything else

```
python tests/window.py <build> <pics>    open every main screen of a debug build in both themes (works on a locked PC)
python native/pack.py --no-sync          build the installer into native/out, without online sync
python native/store.py                   then the Microsoft Store package from the same files
python scripts/sync.py                   update the library from the command line
```

Without `--no-sync` the installer needs a registration at Google, which is not part of the public code: Google forbids that.

---

## Settings for testing

Always work on a copy of a library, never on your real one. These environment variables make that possible:

| Variable | What it does |
|---|---|
| `EH_HOME` | The data folder. Usually `%APPDATA%\Otium` |
| `EH_CONFIG` | Another place for `config.json` |
| `EH_PORT` | The port of the engine. Usually 8765 |
| `EH_NO_AUTOSYNC=1` | The copy does not read any site by itself |
| `OTIUM_QUIET=1` | The window stays behind others, never takes the keyboard and opens nothing outside itself |
| `OTIUM_GAMES=` `OTIUM_DOOR=` | Left empty, they switch off Otium's service for games and for signing in to MyAnimeList |
| `OTIUM_FEED` | A test feed instead of the releases on GitHub |
| `OTIUM_SETUP_ROOT` | The installer writes into this folder instead of the real places |
| `EH_AUDIT` | A debug build walks through its own screens, saves pictures here and reports what cannot be read, overlaps or is cut off |

---

## Project structure

```
otium/
├── native/
│   ├── Otium/          The window: WinUI 3 and C#
│   ├── Setup/          The installer
│   ├── brand/          The logo and the scripts that draw it
│   ├── pack.py         Builds the installer
│   └── store.py        Builds the Microsoft Store package
├── tracker.py          The engine: starts here, answers the window
├── scripts/            What the engine can do
│   ├── core.py         The library: reading, joining, saving, repairing
│   ├── connectors.py   One function for each site
│   ├── world.py        Suggestions from outside your library
│   └── ...             See the table below
├── service/            The website, and the small service for IGDB, MyAnimeList and profiles
├── app/                The browser version from before 3.0, on the same engine
├── tests/              All tests, and the tour through the window
└── docs/               Pictures and the privacy policy
```

| Files in `scripts/` | What they do |
|---|---|
| `core.py`, `connectors.py`, `accounts.py` | Reading, joining and connecting accounts |
| `actions.py`, `outbox.py`, `crosssync.py` | What you change, and what each of your sites still needs |
| `catalog.py`, `lookup.py`, `episodes.py`, `people.py` | The public catalogues behind the search and the pages |
| `gamebook.py`, `filmbook.py`, `feats.py`, `igdb.py` | Games Steam does not sell, films without a TMDB key, your progress in Steam games, games from IGDB |
| `art.py`, `facts.py`, `images.py`, `covers.py` | Covers and facts a site left out, and covers of your choice |
| `shelves.py`, `pages.py`, `world.py`, `radar.py` | What the screens show, the suggestions, and what is coming |
| `fun.py`, `tunes.py` | The Lounge, and what kind of music an artist makes |
| `patches.py`, `recent.py` | News of the games you follow, and your recent searches |
| `tiers.py` | Your tier lists, and the search that fills them |
| `yearbook.py` | Your year: what has grown and when, and the pages of its story |
| `sift.py` | The filters of that search: who made it, genre, years, score and more |
| `notices.py` | What is worth telling you, and when |
| `online.py` | Your profile online: what is shown, and keeping it up to date |
| `others.py` | Profiles of other people in the app: the search for them, and their page |
| `cloud.py`, `vault.py`, `updates.py`, `prefs.py`, `me.py` | Online sync, locked sign-ins, new versions, your settings, and your plans and history |

[AI-CONTEXT.md](AI-CONTEXT.md) goes deeper: how the parts work together, and the rules that are easy to miss.

---

## The engine's interface

The window talks to the engine over HTTP with JSON. It only listens on your own PC and may change with any version, so it is meant for Otium itself and not as a public interface. The addresses you will meet most often:

| Address | What it answers |
|---|---|
| `GET /api/state` | Who you are here, your settings, and what is going on |
| `GET /api/shelves` | A whole section, ready to draw |
| `GET /api/list` | The long list behind *See all* |
| `GET /api/page` | Everything about one title |
| `GET /api/episodes` | Seasons and episodes of a series |
| `GET /api/tiers`, `/api/tier`, `/api/tieradd`, `/api/tierwho` | All your tier lists, one of them row by row, what can be put into it, and who is meant by a name |
| `GET /api/year` | One year (`?y=2027`), counted, with the pages of its story |
| `GET /api/search` | Your library first, then every catalogue |
| `GET /api/accounts` | What is connected, and how to connect the rest |
| `POST /api/do` | Add, rate, finish, plan or remove a title |
| `POST /api/connect`, `/api/disconnect` | Connect a site, or let go of it |
| `POST /api/sync` | Read all lists again |
| `POST /api/look`, `/api/profile` | Change how Otium looks, and who you are in it |

---

## Your files

The installer version keeps everything in `%APPDATA%\Otium`, the Store version in the folder Windows gives it. **Settings**, **Your data and about**, **Open** takes you there.

| Path | What is in it |
|---|---|
| `data/library.json` | The library, joined from all sites. Built again whenever something changes |
| `data/sources/` | What each site said the last time |
| `data/overrides.json` | Your own ratings, notes, favourites and corrections |
| `data/tiers.json` | Your tier lists |
| `data/years.json` | What belongs to which year |
| `data/personal.json` | Your plans, your history and what you turned down |
| `data/secrets/` | Sign-ins, locked by Windows |
| `config.json` | Settings, names of accounts, and keys (locked as well) |
| `exports/` | Files you exported from IMDb, Letterboxd and others |
| `backups/` | The last good state of everything only you can make, and one copy a day for ten days |
| `app.log` | What happened, if something went wrong |

---

## Testing and quality

- **About 450 tests** for the engine and the service. They need no internet, no account and no real library.
- **The real window** is opened on a made-up library and goes through its main screens in both themes, after every push.
- **Two versions of Python**, the oldest supported one and the newest, run on GitHub for every push and pull request.
- **Updates are checked twice.** A download is only used if its size and SHA-256 are the ones GitHub states, and it is checked again right before it starts.
- **Damaged files are expected.** The tests break them on purpose and check that the last good copy comes back.

---

## Releases

New work goes out as a **beta** first and is used for a few days. A **stable** version follows with what held up. Only what crashes, loses data or breaks updating is fixed at once. The Microsoft Store gets stable versions, a little later.

Every version and what changed in it is in the [changelog](CHANGELOG.md).

---

## Good to know

- Spotify's Liked Songs and play counts are private and cannot be read.
- IMDb and Letterboxd change only when you bring in a newer file. They have no sign-in for apps like this one.
- Otium is for 64-bit Windows, and its own words are in English. Titles can be found in any script.
- Some networks filter YouTube. A trailer that is refused there says so and offers the next one.
- Something wrong? `%APPDATA%\Otium\app.log` says what happened. Please leave out anything private when you share it.

---

## Contributing

Bug reports, ideas and code are all welcome.

- [Report a problem or suggest something](https://github.com/otium-library/otium/issues/new/choose)
- [Discussions](https://github.com/otium-library/otium/discussions): questions, ideas, and how you use Otium
- [CONTRIBUTING.md](CONTRIBUTING.md): how to set things up, and what must stay true

---

## Licence

[MIT](LICENSE). This product uses the TMDB API but is not endorsed or certified by TMDB. Otium is not affiliated with any of the sites and shops it reads. Titles, covers, pictures, names and logos belong to their owners; see [THIRD-PARTY.md](THIRD-PARTY.md).
