// The pages people see in a browser. Plain HTML without a single script: every word on it was typed by a stranger, so all of them go through h().
const h = (x) => String(x ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
const n = (x) => Number(x || 0).toLocaleString("en-US");
const frame = (title, body, about = "", image = "", more = "") => `<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><meta name="color-scheme" content="dark">
<title>${h(title)}</title>${about ? `<meta name="description" content="${h(about)}"><meta property="og:title" content="${h(title)}"><meta property="og:description" content="${h(about)}">` : ""}${image ? `<meta property="og:image" content="${h(image)}">` : ""}
<link rel="icon" href="/look/otium.svg"><link rel="stylesheet" href="/look/profile.css?3">${more}</head><body>${body}</body></html>`;
const plain = (title, body) => frame(title, `<main class="plain"><p><a class="home" href="/"><img src="/look/otium.svg" width="36" height="36" alt="">Otium</a></p>${body}</main>`);
const foot = (more = "") => `<footer><p><a href="/">Made with Otium</a>, a library for everything you watch, play, read and hear.</p><p>${more}<a href="/rules">Rules</a> <a href="https://github.com/otium-library/otium/blob/main/docs/PRIVACY.md">Privacy</a></p>
<p class="small">Covers and names come from TMDB, IGDB, AniList, Steam and other catalogues and belong to their owners. Otium uses the TMDB API but is not endorsed or certified by TMDB.</p></footer>`;

const ONE = { movie: "Film", tv: "Series", anime: "Anime", manga: "Manga", book: "Book", game: "Game", music: "Music" };
const ink = (hex) => { const [r, g, b] = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16)); return r * 0.299 + g * 0.587 + b * 0.114 > 140 ? "#111114" : "#ffffff"; };
const day = (d) => new Date(`${d}T00:00:00Z`).toLocaleDateString("en-GB", { day: "numeric", month: "long", timeZone: "UTC", ...(Date.now() - new Date(d) > 300 * 864e5 ? { year: "numeric" } : {}) });
const cover = (t) => (t.poster ? `<img src="${h(t.poster)}" alt="" loading="lazy" decoding="async">` : `<span class="drawn">${h(t.title)}</span>`);
/// A title leads to what this person did with it; songs, and pages an older Otium sent, to where the title comes from.
const go = (t, body, cls) => (t.at && t.ref ? `<a class="${cls}" href="${h(t.at)}?title=${h(t.ref)}">${body}</a>` : t.url ? `<a class="${cls}" href="${h(t.url)}" rel="noopener nofollow ugc">${body}</a>` : `<div class="${cls}">${body}</div>`);
const score = (t) => (t.score ? `<i class="score"><span class="off">Rated </span>${t.score}</i>` : "");
const hours = (x) => `${x < 10 ? x : n(Math.round(x))} ${x === 1 ? "hour" : "hours"}`;
const li = (body, cls) => `<li${cls ? ` class="${cls}"` : ""}>${body}</li>`;
const STATE = { movie: { completed: "Watched", in_progress: "Watching" }, book: { completed: "Read", in_progress: "Reading" }, game: { completed: "Finished", in_progress: "Playing" } };
STATE.tv = STATE.anime = STATE.movie; STATE.manga = STATE.book;
const state = (t) => STATE[t.kind]?.[t.state] || { planned: "Planned", paused: "On hold", dropped: "Dropped" }[t.state] || "";
const tile = (t) => li(go(t, `<span class="cover">${cover(t)}${score(t)}</span><b>${h(t.title)}</b><small>${h([t.sub || ONE[t.kind], t.day && day(t.day)].filter(Boolean).join(", "))}</small>`, "tile"), t.kind === "music" ? "song" : "");
const played = (t) => li(go(t, `${t.back ? `<img src="${h(t.back)}" alt="" loading="lazy" decoding="async">` : t.poster ? `<img src="${h(t.poster)}" alt="" loading="lazy" decoding="async">` : ""}<span class="on"><strong>${hours(t.hours)}</strong><b>${h(t.title)}</b></span>${score(t)}`, "wide-tile"));
const feat = (t) => li(go(t, `${cover(t)}<span><b>${h(t.title)}</b><small>${[t.done < t.total || t.total === 1 ? `${n(t.done)} of ${n(t.total)} ${t.total === 1 ? "achievement" : "achievements"}` : `All ${n(t.total)} achievements`, t.hours ? hours(t.hours) : ""].filter(Boolean).join(", ")}</small><progress max="${t.total}" value="${t.done}" aria-label="${h(t.title)}: ${t.done} of ${t.total} achievements"></progress>${t.best?.length ? `<span class="icons">${t.best.filter((x) => x.icon).map((x) => `<img src="${h(x.icon)}" alt="${h(x.title)}" title="${h(x.title)}, ${x.share}% have it" loading="lazy" width="32" height="32">`).join("")}</span>` : ""}${t.rare ? `<small>Rarest: ${h(t.rare)}, ${t.share}% have it</small>` : ""}</span>`, "feat"));
/// On the shelf of its kind the kind goes without saying.
const shelf = (t) => tile({ ...t, sub: t.by || (t.hours && hours(t.hours)) || String(t.year || "") || state(t) || " ", day: "" });
const rare = (t) => li(go(t, `${t.icon ? `<img src="${h(t.icon)}" alt="" loading="lazy" width="56" height="56">` : "<span></span>"}<span><b>${h(t.title)}</b><small>${h(t.game)}</small></span><strong>${t.share}%</strong>`, "one"));
const row = (title, list, make, cls = "row", all = "", n_ = 0) => (list?.length ? `<section>${head(title, all, n_, list.length)}<ul class="${cls}" ${cls === "row" ? 'tabindex="0" ' : ""}aria-label="${h(title)}">${list.map(make).join("")}</ul></section>` : "");

const head = (title, all, count, here) => `<div class="head"><h2>${h(title)}</h2>${all && count > Math.min(here, 6) ? `<a href="${h(all)}">See all ${n(count)}<span class="off"> of ${h(title)}</span></a>` : ""}</div>`;
const bars = (title, list) => (list?.length ? `<section class="half"><h2>${h(title)}</h2><ul class="bars">${list.map((g) => li(`<span>${h(g.label)}</span><progress max="${list.reduce((a, x) => Math.max(a, x.n), 1)}" value="${g.n}" aria-hidden="true"></progress><b>${n(g.n)}</b>`)).join("")}</ul></section>` : "");
function rates(d, name) {
  if (!d?.count) return "";
  const most = Math.max(...d.hist), columns = d.hist.map((c, i) => { const tall = c ? 4 + 116 * c / most : 2; return `<g><rect x="${i * 48 + 4}" y="${(144 - tall).toFixed(1)}" width="40" height="${tall.toFixed(1)}" rx="4"${c ? "" : ' class="none-yet"'}/>${c ? `<text x="${i * 48 + 24}" y="${(136 - tall).toFixed(1)}">${n(c)}</text>` : ""}<text x="${i * 48 + 24}" y="166" class="under">${i + 1}</text></g>`; });
  return `<section class="half"><h2>How ${h(name)} rates</h2><p class="average"><strong>${d.average}</strong> on average, out of ${n(d.count)} ${d.count === 1 ? "rating" : "ratings"}</p><svg class="hist" viewBox="0 0 480 172" role="img" aria-label="${h(d.hist.map((c, i) => `${c} times ${i + 1}`).join(", "))}">${columns.join("")}</svg></section>`;
}
const MANY = { movie: "Films", tv: "Series", anime: "Anime", game: "Games", book: "Books", manga: "Manga", music: "Songs" };
function rated(all, at, lists) {
  const kinds = Object.keys(MANY).filter((k) => all?.[k]?.length);
  return kinds.length ? `<section class="rated"><h2>Best rated</h2><div class="tabs" role="radiogroup" aria-label="Of which kind">${kinds.map((k, i) => `<label><input type="radio" name="of" value="${k}"${i ? "" : " checked"}>${MANY[k]}</label>`).join("")}</div>${kinds.map((k) => `<div class="of of-${k}"><ul class="row" tabindex="0" aria-label="${MANY[k]}, best rated">${all[k].map(tile).join("")}</ul>${lists?.[k] ? `<p class="next"><a href="${h(at)}?of=${k}&amp;sort=rating">See all ${MANY[k].toLowerCase()} by rating</a></p>` : ""}</div>`).join("")}</section>` : "";
}
const USUAL = ["numbers", "loved", "lists", "played", "rarest", "feats", "rates", "genres", "rated", "lately", "plan", "langs"];

const portrait = (p) => (p.face ? `<img class="face" src="${h(p.face)}" alt="">` : `<svg class="face" viewBox="0 0 100 100" aria-hidden="true"><circle cx="50" cy="50" r="50" fill="${h(p.accent)}"/><text x="50" y="69" text-anchor="middle" font-size="56" fill="${ink(p.accent)}">${h([...(p.name || p.handle)][0].toUpperCase())}</text></svg>`);
const colour = (accent, nonce) => (/^#[0-9a-f]{6}$/i.test(accent) ? `<style nonce="${h(nonce)}">:root{--gold:${accent};--on:${ink(accent)}}</style>` : "");
const wrong = (handle, key) => `<a href="/report?${h(new URLSearchParams({ handle, ...(key ? { key } : {}) }))}">Report this profile</a> `;
const up = (who, more = "") => `<nav class="up" aria-label="Back"><a href="${h(who.at)}"><svg width="10" height="16" viewBox="0 0 10 16" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M8 2 2 8l6 6"/></svg>${portrait(who)}<b>${h(who.name)}</b></a>${more}</nav>`;

/// Everything of one kind, or all of a long part. Sorted, narrowed and searched with plain links and one form, so it needs no script.
const PAGE = 120, bare = (x) => String(x || "").normalize("NFKD").replace(/\p{M}/gu, "").toLowerCase();
const PARTS = { loved: "Loved most", played: "Most played", feats: "Achievements by game", lately: "Lately", plan: "Wants to get to" };
const SORT = { "": ["Latest first"], rating: ["Highest rated", (a, b) => (b.score || 0) - (a.score || 0), (t) => t.score], hours: ["Most played", (a, b) => (b.hours || 0) - (a.hours || 0), (t) => t.hours], title: ["A to Z", (a, b) => bare(a.title).localeCompare(bare(b.title), "en")], year: ["Newest release", (a, b) => (b.year || 0) - (a.year || 0), (t) => t.year] };
export function whole(what, all, who, q, nonce) {
  const kind = Object.hasOwn(MANY, what), title = kind ? MANY[what] : PARTS[what], text = bare(q.get("q")).slice(0, 80), some = (fn) => all.some(fn);
  const by = kind ? "state" : "kind", groups = [...new Set(all.map((t) => t[by]).filter(Boolean))], show = groups.includes(q.get("show")) ? q.get("show") : "", sorts = Object.entries(SORT).filter(([k, s]) => !k || !s[2] || some(s[2])), sort = sorts.some(([k]) => k === q.get("sort")) ? q.get("sort") : "";
  let list = all.filter((t) => (!show || t[by] === show) && (!text || bare(t.title).includes(text) || bare(t.by).includes(text)));
  if (sort) list = [...list].sort(SORT[sort][1]);
  const pages = Math.max(1, Math.ceil(list.length / PAGE)), page = Math.min(pages, Math.max(1, Math.floor(Number(q.get("page")) || 1)));
  const to = (change) => `${who.at}?${new URLSearchParams(Object.entries({ of: what, show, sort, q: q.get("q") || "", ...change }).filter(([, v]) => v))}`;
  const pill = (value, label, count) => `<a href="${h(to({ show: value }))}"${value === show ? ' aria-current="true"' : ""}>${h(label)} <span>${n(count)}</span></a>`;
  const label = (g) => (kind ? state({ kind: what, state: g }) : MANY[g]);
  const line = (t) => [t.year, t.hours && hours(t.hours), !show && kind && t.state !== "completed" && state(t), t.by, !kind && ONE[t.kind], t.day && day(t.day)].filter(Boolean).join(", ");
  const make = what === "feats" ? feat : (t) => tile({ ...t, sub: line({ ...t }), day: "" });
  return frame(`${title}, ${who.name} on Otium`, `<main>${up(who)}<h1 class="of-what">${h(title)}</h1>
<div class="tools">${groups.length > 1 ? `<div class="pills">${pill("", "All", all.length)}${groups.map((g) => pill(g, label(g), all.filter((t) => t[by] === g).length)).join("")}</div>` : ""}
<form method="get" action="${h(who.at)}" class="seek"><input type="hidden" name="of" value="${h(what)}">${show ? `<input type="hidden" name="show" value="${h(show)}">` : ""}<label><span class="off">Search in this list</span><input type="search" name="q" value="${h(q.get("q"))}" placeholder="Search in this list" maxlength="80"></label>
<label><span class="off">Order</span><select name="sort">${sorts.map(([k, s]) => `<option value="${k}"${k === sort ? " selected" : ""}>${what === "feats" && !k ? "Most achievements" : what === "played" && !k ? "Most played" : what === "loved" && !k ? "Usual order" : s[0]}</option>`).join("")}</select></label><button>Show</button></form></div>
${list.length ? `<ul class="${what === "feats" ? "grid feats" : `grid${what === "music" ? " songs" : ""}`}">${list.slice((page - 1) * PAGE, page * PAGE).map((t) => make({ ...t, at: who.at })).join("")}</ul>` : `<p class="none">Nothing here with that. <a href="${h(to({ show: "", q: "" }))}">Show all of them</a></p>`}
${pages > 1 ? `<nav class="pages" aria-label="Pages">${page > 1 ? `<a href="${h(to({ page: page - 1 }))}" rel="prev">Previous</a>` : ""}<span>Page ${page} of ${pages}</span>${page < pages ? `<a href="${h(to({ page: page + 1 }))}" rel="next">Next</a>` : ""}</nav>` : ""}</main>${foot(wrong(who.handle, who.key))}`, `${n(all.length)} ${title.toLowerCase()} on the profile of ${who.name}.`, "", colour(who.accent, nonce));
}

const SITES = { "themoviedb.org": "TMDB", "imdb.com": "IMDb", "store.steampowered.com": "Steam", "anilist.co": "AniList", "myanimelist.net": "MyAnimeList", "igdb.com": "IGDB", "letterboxd.com": "Letterboxd", "simkl.com": "Simkl", "openlibrary.org": "Open Library", "tvmaze.com": "TVmaze" };
const place = (url) => { const host = new URL(url).hostname.replace(/^www\./, ""); return SITES[host] || host; };
/// One title as this person has it: what they gave it, how far they are, and what they unlocked in it.
export function title(t, who, nonce) {
  const all = t.all?.length ? t.all : t.best || [], units = t.kind === "manga" || t.kind === "book" ? "Chapters" : "Episodes";
  const facts = [t.score && ["Rating", `${t.score}<small>of 10</small>`], state(t) && ["State", h(state(t))], t.day && ["Finished", h(day(t.day))], t.hours && ["Played", hours(t.hours)], t.seen && [units, `${n(t.seen)}${t.of ? `<small>of ${n(t.of)}</small>` : ""}`], t.total && ["Achievements", `${n(t.done)}<small>of ${n(t.total)}</small>`]].filter(Boolean);
  return frame(`${t.title}, ${who.name} on Otium`, `<main class="title"><header${t.back ? ' class="has"' : ""}>${t.back ? `<img class="back" src="${h(t.back)}" alt="">` : ""}${up(who)}<div class="what">${cover(t)}<div><h1>${h(t.title)}</h1><p>${h([t.year, ONE[t.kind], t.by, ...(t.genres || [])].filter(Boolean).join(", "))}</p>${t.url ? `<p><a class="out" href="${h(t.url)}" rel="noopener nofollow ugc">See it on ${h(place(t.url))}</a></p>` : ""}</div></div></header>
<section><h2 class="whose">${h(who.name)}’s record</h2>${facts.length ? `<dl class="facts">${facts.map(([a, b]) => `<div><dt>${a}</dt><dd>${b}</dd></div>`).join("")}</dl>` : `<p class="none">It is in the library of ${h(who.name)}, without a rating or anything else to show.</p>`}${t.total ? `<progress class="far" max="${t.total}" value="${t.done}" aria-label="${t.done} of ${t.total} achievements"></progress>` : ""}</section>
${all.length ? `<section><h2>${all.length < t.done ? `${n(all.length)} of the ${n(t.done)} unlocked achievements` : "Unlocked achievements"}</h2><ul class="rare every">${all.map((x) => li(`${x.icon ? `<img src="${h(x.icon)}" alt="" loading="lazy" width="56" height="56">` : "<span></span>"}<span><b>${h(x.title)}</b><small>${h([x.text, x.day && day(x.day)].filter(Boolean).join(" \u00b7 "))}</small></span>${x.share ? `<strong title="${x.share}% of players have it">${x.share}%</strong>` : ""}`)).join("")}</ul><p class="none small">The number is how many of all players have it.</p></section>` : ""}</main>${foot(wrong(who.handle, who.key))}`,
    `${t.title}, as ${who.name} has it.`, "", colour(who.accent, nonce));
}

export function profile(p, key, nonce) {
  const name = p.name || p.handle, back = p.wide || p.back, at = p.at, aim = (l) => l?.map((t) => ({ ...t, at }));
  const long = (k) => [`${at}?of=${k}`, p.lists?.[k] || 0];
  const make = {
    numbers: () => (p.numbers?.length ? `<dl>${p.numbers.map((s) => `<div><dt>${h(s.label)}</dt><dd>${n(s.n)}</dd></div>`).join("")}</dl>` : ""), loved: () => row("Loved most", aim(p.loved), tile, "row", ...long("loved")), played: () => row("Most played", aim(p.played), played, "row", ...(p.lists?.played ? long("played") : [`${at}?of=game&sort=hours`, p.lists?.game || 0])),
    lists: () => Object.entries(p.shelves || {}).map(([k, l]) => row(MANY[k], aim(l), shelf, "row", ...long(k))).join("\n"),
    rarest: () => row("Rarest achievements", aim(p.rarest), rare, "rare"), feats: () => row("Achievements by game", aim(p.feats), feat, "row", ...long("feats")), rates: () => rates(p.rates, name), genres: () => bars("Watches most", p.genres), rated: () => rated(p.rated && Object.fromEntries(Object.entries(p.rated).map(([k, l]) => [k, aim(l)])), at, p.lists),
    lately: () => row("Lately", aim(p.lately), tile, "row", ...long("lately")), plan: () => row("Wants to get to", aim(p.plan), tile, "row", ...long("plan")), langs: () => bars("Languages, in XP", p.langs),
  };
  const parts = (p.order || USUAL).filter((k) => Object.hasOwn(make, k)).map((k) => make[k]()).filter(Boolean).join("\n").replace(/(?:<section class="half">.*?<\/section>\s*){2,}/gs, (two) => `<div class="halves">${two}</div>`);
  const face = portrait(p), own = colour(p.accent, nonce);
  return frame(`${name} on Otium`, `<main><header${back ? ' class="has"' : ""}>${back ? `<img class="back" src="${h(back)}" alt="">` : ""}<div class="who">${face}<div><h1>${h(name)}</h1>${p.about ? `<p>${h(p.about)}</p>` : ""}</div></div></header>
${parts || `<p class="none">${h(name)} has not put anything here yet.</p>`}</main>${foot(wrong(p.handle, key))}`,
    p.about || `What ${name} watches, plays, reads and hears.`, key || p.wide ? "" : p.back, own);
}
export const nothing = () => plain("Nothing here", `<h1>Nothing here</h1><p>There is no profile at this address, or its owner has not made it public. If somebody sent you a link, ask them for a new one.</p><p><a href="/">What is Otium?</a></p>`);
export const report = (p, key, why) => plain("Report a profile", `<h1>Report ${h(p.name || p.handle)}</h1><form method="post" action="/report"><input type="hidden" name="handle" value="${h(p.handle)}"><input type="hidden" name="key" value="${h(key)}">
<fieldset><legend>What is wrong?</legend>${Object.entries(why).map(([k, t]) => `<label><input type="radio" name="why" value="${k}" required> ${t}</label>`).join("")}</fieldset>
<label class="wide">Anything that helps to understand it, if you like<textarea name="words" rows="4" maxlength="500"></textarea></label><button>Send</button><p class="small">Nothing about you is sent along. See the <a href="/rules">rules</a>.</p></form>`);
export const thanks = () => plain("Thank you", "<h1>Thank you</h1><p>Somebody will look at it. A profile that breaks the rules is taken down.</p>");
export const door = (problem = "") => plain("The desk", `<h1>The desk</h1>${problem ? `<p role="alert">${h(problem)}</p>` : ""}<form method="post" action="/desk"><label class="wide">Key<input type="password" name="key" autocomplete="off" required autofocus></label><button>Open</button></form>`);
export const desk = (all, key, why) => plain("The desk", `<h1>Reports</h1>${all.length ? all.map((r) => `<article><h2>${h(r.name || r.handle || "(empty)")}</h2><p>${h(why[r.reason] || r.reason)}, ${new Date(Number(r.at)).toISOString().slice(0, 10)}${Number(r.down) ? ", taken down" : ""}</p>${r.words ? `<p>${h(r.words)}</p>` : ""}
${r.handle && r.mode !== "off" && !Number(r.down) ? `<p><a href="/u/${h(r.handle)}${r.mode === "link" ? `/${h(r.code)}` : ""}">Look at it</a></p>` : ""}<form method="post" action="/desk"><input type="hidden" name="key" value="${h(key)}"><input type="hidden" name="who" value="${h(r.who)}">${Number(r.down) ? '<button name="act" value="back">Put it back</button>' : '<button name="act" value="down">Take it down</button> <button name="act" value="fine">Nothing wrong</button>'}</form></article>`).join("") : "<p>Nothing to look at.</p>"}`);
