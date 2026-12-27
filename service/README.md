# Otium's small service

The part of Otium that cannot live on somebody's PC. It runs at https://otium-library.vercel.app on Vercel's free plan, with a free Postgres database from Neon.

| What | Files |
|---|---|
| Profiles online: pages, sign-in, search, reports | `api/people.js`, `people.js`, `store.js`, `clean.js`, `page.js`, `look/`, `rules.html` |
| The website: what Otium is and where to get it | `index.html`, `look/home.css`, `look/play.js`, `look/play.css`, `look/data.js`, `look/play/`, `look/card.jpg` (the picture of a shared link) |
| The download page, and `/get` and `/get/beta`, which always lead to the newest installer | `download.html`, `look/get.css`, `api/get.js`, `get.js` |
| Games out of IGDB | `api/games/`, `games.js` |
| Signing in to MyAnimeList | `api/mal/`, `mal.js` |

## Settings

They live only in Vercel. Never put a value into the repository, an issue or a chat.

| Name | What it is for |
|---|---|
| `BOX_KEY` | Seals sign-ins and turns the number of a Google account into a code. Changing it cuts everybody off from their profile. |
| `MAL_CLIENT_ID`, `MAL_CLIENT_SECRET` | Otium's registration at MyAnimeList |
| `IGDB_CLIENT_ID`, `IGDB_CLIENT_SECRET` | Otium's registration at Twitch, for IGDB |
| `DATABASE_URL` | The database of the profiles. Set by Neon, for production only. |
| `GOOGLE_CLIENT_ID` | Which sign-ins are meant for Otium |
| `DESK_KEY` | Opens `/desk`, where reports are handled. At least 24 characters; without it the desk is closed. |

A changed setting counts from the next deployment on.

## Working on it

- A push to `main` that changes something in this folder goes live by itself. Look at the site afterwards.
- `python -m unittest discover -s tests -p "test_people.py"` runs it on your PC with a database in memory and a stand-in for Google. Never test against the real database.
- The statements in `store.js` have to work in Postgres and in SQLite, which the tests use. Postgres returns times as text, so they go through `Number()`.
- The website asks for nothing from other sites and keeps nothing. What can be tried on it is made by `look/play.js` with the example data in `look/data.js`. After a change to either, run `python tests/site.py` (needs Playwright): it writes the first state of each piece into `index.html`. Raise the number after `?` in `index.html` when a style sheet or the script changes. The two places that say "beta" (profiles, news of games) change with the stable 3.7.0.
- The free plan allows 12 functions. All of profiles is one, and `vercel.json` sends the addresses there.
