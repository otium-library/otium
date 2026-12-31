# Privacy policy for Otium

Last changed: 27 December 2026 (from version 3.7.0). This applies to Otium for Windows, both from the Microsoft Store and from the installer on GitHub.

## In short

Otium needs no account, and your library is not on any server of ours. There are no usage statistics, no crash reports, no advertisements and no trackers. One small web service of Otium looks up games; what it is sent is described below.

There is one exception, and it is off until you switch it on: **your profile online**. If you make one, the parts of your library you choose are kept on Otium's service, so that other people can see them. [What that means](#your-profile-online) has a part of its own.

## What Otium keeps, and where

Your library, ratings, notes, settings, profile picture and saved covers are files in a folder on your own PC. **Settings**, **Your data and about**, **Open** shows it.

If you connect a site that uses a sign-in, the permission it gives (a token) is saved in the same folder, locked with Windows' own protection, and so are the keys you enter. Only programs that run under your Windows account on this PC can open them; a copy of the file is of no use on another PC or to another account. Otium never asks for or stores the password of another site. **Settings**, **Accounts** disconnects a site and removes its token.

Some sites only let you download your lists as a file. When you press **Get my lists** for one of them, Otium watches your Downloads folder for up to 15 minutes, takes a copy of the files from that site, and leaves the originals where they are. It goes by the names of the files; for IMDb, whose files have no fixed name, it reads the first line of new CSV files to see whether they are IMDb's. At any other time it does not look in that folder.

Otium also reads which games Steam and Epic Games have installed or listed on this PC, so they can appear in your library. When Spotify is on this PC, Otium sees the public name of the profile that is signed in there, so that you need not type it; it is only used once you press **Connect**.

Your recent searches, and what you opened from them, are kept in the same folder on this PC only. Online sync does not carry them along. The cross beside a search and **Clear** remove them.

## What leaves your PC

Otium talks directly to the services below, over the internet, to do what you ask of it. Like any website you open, each of them sees your internet address and what was asked for, and handles that under its own privacy policy.

- **Titles, pictures, scores and descriptions:** TMDB, TVmaze, Simkl, AniList, Kitsu, MangaDex, Steam, SteamSpy, GOG, Epic Games, the Microsoft Store, Open Library, Apple (iTunes, Books, Music), Deezer, Spotify, Wikipedia and Wikidata. They are asked for titles you search for or open, for titles in your library, and for charts and suggestions. When you fill a tier list, they are asked for the title, person or studio you type there and the filters you set; the list itself is not sent to them. Wikipedia and Wikidata are also told the name of the app and the address of this project, as they ask of every program; that says nothing about you.
- **Games from IGDB:** IGDB, the catalogue of games owned by Twitch, only answers to a key that must stay secret, so it cannot be put in the app. Otium therefore asks a small service of its own at `otium-library.vercel.app`, which asks IGDB. It is sent the words you type in the search, and the name, year or Steam number of a game whose page you open, and of games on your shelves that came without a cover, a year or a kind. It is not sent your name, your lists or anything that says which copy of Otium asks. The service keeps answers about games so that IGDB need not be asked twice, and keeps no record of who asked. Vercel, the company that runs it, sees your internet address as any website does, and keeps technical logs for a short time ([its privacy policy](https://vercel.com/legal/privacy-policy)). IGDB sees the question, not you. The code of the service is public, in the folder `service`.
- **Profiles of other people:** when you search in "Everything" or "Profiles", the words are also sent to that service, which looks for public profiles with that name. When you open a profile, it is asked for that one. It is not told who asks, and you need no account for it. A link somebody sent you goes to that service and to no catalogue, and is not kept in your recent searches.
- **News of games:** when you open the page of a game, and from then on for the games you follow, Otium asks Steam, Apple's App Store or the public news page of the maker (Supercell) for the latest news. They are asked for the name or number of the game. Which games you follow is part of your library, so online sync carries it along if you use that.
- **Accounts you connect:** the site is asked for your lists, with the public name you typed or the permission you gave.
- **Signing in to MyAnimeList:** MyAnimeList gives an app a secret that must not be in the app either, so the same service of Otium takes part when you press **Connect**, and again when the permission has to be renewed. You sign in on MyAnimeList's own page. The service swaps MyAnimeList's answer for the permission and hands that to your PC, where it stays. It passes through the service and is not stored there. The service never sees your password or your lists; Otium asks MyAnimeList for those directly.
- **Sending changes:** only for a site where you switch it on, your ratings and list changes are sent to that site.
- **Notifications:** off until you switch them on. The services above are then asked, now and then, about titles on your list, the artists you play most, and what is given away. The comparing is done on your PC, and the messages are shown by Windows on your PC; no message goes through a server of Otium.
- **Online sync:** off until you sign in with Google under **Settings**, **Online sync**. Otium then keeps a copy of your library, ratings, notes, plans, diary, tier lists, what it wrote down for "Your year", settings, your profile picture and banner, covers of your own, and the name of each PC, in a hidden folder of your own Google Drive, so your other PCs can read it. Otium asks Google for access to that one folder for your email address, which it only shows to you and keeps on your PC, and for your name and photo, which become your name and picture in Otium if you have none there yet. It cannot see any other file in your Drive. Sign-ins, keys and the names of your accounts on other sites are never put there. **Delete the online copy** in the same place empties the folder and gives the permission back. Nobody but you and Google, which stores your Drive, has this copy, and it is used for nothing else.
- **Your profile online:** off until you sign in for it, choose an address and switch it on. See the next part.
- **Trailers:** played by YouTube's own player, or by Steam. YouTube may set cookies in the player.
- **New versions:** the copy from the installer asks GitHub whether there is a newer version. The copy from the Microsoft Store does not; the Store updates it.

Links you open go to your browser or to the app they belong to.

## Your profile online

A profile is a page with what you watch, play, read and hear, at an address you can send to a friend. Nothing of it exists until you make it under **Settings**, **Your profile online**.

**Signing in.** You sign in on Google's own page. Otium asks Google for one thing: the number of your account, so that the profile is yours on every PC and nobody else can change it. It does not ask for your name, your email address or your files. The number itself is not kept either. The service turns it into a code with a secret of its own, and that code cannot be turned back into the number.

**Who can see it.** You choose one of two: only people who have your link, or everybody. With "everybody" the profile can also be found by its address and its name, in the search of Otium and by search engines. A link can be replaced by a new one at any time; the old one then stops working.

**What is kept on the service,** for as long as the profile is on:

- the address you chose, the name and the line about you from your profile in Otium, and your picture and your banner, if you show them. Details a camera writes into a photo, such as the place, are taken out before it is sent. A banner of your own is only sent once you switch it on; a scene from one of your favourites stays an address at the site it belongs to
- the parts you switched on, and only those: a few numbers, your favourites with your ratings, the games you played most with the hours, your game achievements and the rarest among them, how often you give each rating and your average, the genres you watch most, your best rated titles of each kind, what you finished lately with the day, what you plan, and your languages with their points. The order you put them in is kept too
- if you switch on "Everything you have": the whole list of each kind you leave on, up to 3,000 titles each. Of a title it has the name, year, cover, genres and whether you finished it. Your rating, the hours, the day and what you plan are only in it when the part they belong to is on as well
- for your achievements: each one you unlocked in the 60 Steam games you played most, with its text and the day
- when it was last changed, and a scrambled form of the key each of your PCs signs in with

**What is never sent:** your notes, your email address, the names of your accounts on other sites, titles you removed, titles you chose to keep off the profile, titles marked as adult, and games that are private on Steam. Otium learns from Steam which games are private when it has your Steam key, and a game Steam has not been asked about yet waits until it has. Without a key Otium cannot know it; then use "Keep off my profile" for such a game.

**Keeping it up to date.** While it is on, Otium sends the page again when something on it has changed.

**Taking it back.** Switching a part off removes that part from the service. Switching the profile off empties it; only the address and your choices stay, so that it is still yours. **Delete my profile** removes everything about it from the database at once, and signs out all your PCs. If a profile was taken down because of the [rules](https://otium-library.vercel.app/rules), only that fact stays, with the code. The company that runs the database may hold deleted data in its own short-term backups for some days. What others have already seen or copied cannot be called back.

**Who looks after it.** The service runs at Vercel and its database at Neon, a part of Databricks, both on our behalf ([Vercel's privacy policy](https://vercel.com/legal/privacy-policy), [Neon's](https://neon.com/privacy-policy)). Nobody is sold or given anything, and it is used for nothing but showing your profile.

**People who look at a profile** need no account, in the app or in a browser. The page has no scripts, no cookies and no counter. Its covers come straight from the sites they belong to, such as TMDB or Steam, which see the internet address of the visitor as with any picture on the web, but not which page it was on.

**Reports.** Everybody can report a profile. The reason and the words typed there are kept until the report has been dealt with; who sent it is not.

## Removing everything

The Microsoft Store copy: uninstalling Otium removes its folder and everything in it. The copy from the installer: tick the box to remove your library when you uninstall, or delete the folder yourself. What you sent to another site stays there until you remove it on that site. If you have a profile online, delete it in Otium **before** you uninstall. If Otium is already gone, install it again and sign in with the same Google account.

## Children

Otium is not directed at children under 13. A profile online is only for people of 13 and older, or older still where their country asks for it.

## Questions and changes

Ask at [github.com/otium-library/otium/issues](https://github.com/otium-library/otium/issues). That page is public, so leave out anything private. Changes to this policy appear on this page with a new date.
