// The working pieces on the website: small copies of what the app does, with example data. Nothing is saved or sent.
// The page already holds the first state of each piece (tests/site.py writes it there), so it is complete before this runs.
// The headers refuse style="" in HTML. Colours and sizes are classes and data attributes; only the reel moves by script.
import { SHOWS, FEATS } from "/look/data.js";

const still = matchMedia("(prefers-reduced-motion: reduce)"), at = (n, kind) => `/look/play/${n.toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "")}${kind ? `-${kind}` : ""}.webp`;
const h = (x) => String(x).replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/"/g, "&quot;");
const img = (n, kind, cls = "") => `<img src="${at(n, kind)}" alt="" ${cls ? `class="${cls}" ` : ""}${kind === "wide" ? "" : kind ? 'width="400" height="225" ' : 'width="280" height="420" '}loading="lazy">`;
const one = (n, word) => `${n} ${word}${n === 1 ? "" : "s"}`;
const day = (d) => new Date(`${d}T00:00:00Z`).toLocaleDateString("en-GB", { day: "numeric", month: "long", year: "numeric", timeZone: "UTC" });
const icon = (d, more = "") => `<svg viewBox="0 0 20 20" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" ${more}>${d}</svg>`;
const HEART = "M10 16.5S3.2 12.6 3.2 7.9A3.6 3.6 0 0 1 10 6.2a3.6 3.6 0 0 1 6.8 1.7c0 4.7-6.8 8.6-6.8 8.6z", CHECK = '<path d="M4.500 10.500l3.700 3.700 7.300-8.200"/>';
const pill = (key, label, on, more = "") => `<button type="button" class="pill" data-k="${h(key)}" aria-pressed="${!!on}"${more}>${label}</button>`;
const heart = (on, name) => `<button type="button" class="round" data-k="heart" aria-pressed="${!!on}" aria-label="${h(name)} is a favourite">${icon(`<path d="${HEART}"${on ? ' fill="currentColor"' : ""}/>`)}</button>`;

const drawn = new Set();
/** Puts a piece on the page again after something changed. What had the focus keeps it, and rows stay where they were scrolled to. */
function draw(root, html) {
  if (!drawn.has(root)) { drawn.add(root); if (root.children.length) return; }        // it is on the page already
  const k = root.contains(document.activeElement) ? document.activeElement.dataset.k : null, was = [...root.querySelectorAll("[data-keep]")].map((e) => [e.dataset.keep, e.scrollLeft, e.scrollTop]);
  root.innerHTML = html;
  for (const [n, x, y] of was) { const e = root.querySelector(`[data-keep="${n}"]`); if (e) e.scrollTo({ left: x, top: y, behavior: "instant" }); }
  if (k) root.querySelector(`[data-k="${CSS.escape(k)}"]`)?.focus({ preventScroll: true });
}
const piece = (name, make) => document.querySelectorAll(`[data-play="${name}"]`).forEach((root) => { const p = make(root); root.addEventListener("click", (e) => { const b = e.target.closest("[data-k]"); if (b && root.contains(b)) p.press(b.dataset.k, b); }); if (p.key) root.addEventListener("keydown", p.key); if (p.point) for (const t of ["pointerover", "focusin"]) root.addEventListener(t, p.point); p.show(); });

/* ------------------------------------------------ the library of the example */
const T = (title, kind, year, genres, state, more = {}) => ({ title, kind, year, genres, state, ...more });
const ALL = [
  T("The Boys", "TV", 2019, "Sci-Fi, Fantasy", "on", { next: 4, of: 40, about: "Superheroes run by a company, and a few people without any powers who set out to stop them." }),
  T("Loki", "TV", 2021, "Drama, Sci-Fi", "on", { next: 3, of: 12, about: "The god of mischief steps out of his own story and has to answer to those who keep time in order." }),
  T("The Mandalorian", "TV", 2019, "Sci-Fi, Adventure", "on", { next: 6, of: 24, about: "A lone bounty hunter at the edge of the galaxy takes a job that he cannot bring himself to finish." }),
  T("Demon Slayer: Kimetsu no Yaiba", "Anime", 2019, "Action, Supernatural", "on", { next: 9, of: 26, about: "Tanjiro learns to fight demons, to find a cure for the sister who became one." }),
  T("ONE PIECE", "Anime", 1999, "Adventure, Comedy", "on", { next: 13, about: "A boy made of rubber gathers a crew and looks for the greatest treasure of the sea." }),
  T("Breaking Bad", "TV", 2008, "Drama, Crime", "done", { mine: 10, about: "A chemistry teacher with little time left puts his knowledge to a very bad use." }),
  T("Friends", "TV", 1994, "Comedy, Romance", "done", { mine: 8, about: "Six friends, two flats and one sofa in New York." }),
  T("The Lord of the Rings: The Return of the King", "Movies", 2003, "Adventure, Fantasy", "done", { mine: 10, love: true, about: "Two hobbits reach the mountain of fire while everybody else buys them time." }),
  T("Avengers: Infinity War", "Movies", 2018, "Action, Sci-Fi", "done", { mine: 8, about: "Thanos needs six stones, and all the heroes there are try to keep him from them." }),
  T("Pulp Fiction", "Movies", 1994, "Crime, Thriller", "done", { mine: 9, about: "Two hitmen, a boxer and a briefcase, told in the wrong order on purpose." }),
  T("Fullmetal Alchemist: Brotherhood", "Anime", 2009, "Adventure, Fantasy", "done", { mine: 10, about: "Two brothers broke the one rule of alchemy and look for a way to undo it." }),
  T("Your Name.", "Anime", 2016, "Romance, Drama", "done", { mine: 9, about: "A girl in the mountains and a boy in Tokyo wake up in each other's lives." }),
  T("Death Note", "Anime", 2006, "Mystery, Thriller", "done", { mine: 9, about: "A student finds a notebook that kills whoever is written in it." }),
  T("Cyberpunk 2077", "Games", 2020, "RPG, Action", "plan", { about: "A mercenary in Night City with a dead rock star in the head." }),
  T("Red Dead Redemption 2", "Games", 2019, "Action, Adventure", "plan", { about: "The last months of a gang in a country that has no more room for outlaws." }),
  T("ELDEN RING", "Games", 2022, "RPG, Action", "done", { mine: 9, about: "A broken land, an open map and a great many ways to lose." }),
];
const SEE = { Movies: "watched", TV: "watched", Anime: "watched", Games: "played" }, YOURS = { Movies: "Your films", TV: "Your series", Anime: "Your anime", Games: "Your games" };

/* ------------------------------------------------ the home screen, also the one that changes its colours */
piece("home", (root) => {
  const list = ALL.map((t) => ({ ...t })), first = root.dataset.first || "The Boys"; let place = "Home", now = list.find((t) => t.title === first), said = "";
  const row = () => (place === "Home" ? list.filter((t) => t.state === "on") : list.filter((t) => t.kind === place));
  const act = (t) => (t.state === "on" ? `I watched episode ${t.next}` : t.state === "plan" ? `I ${SEE[t.kind]} it` : "");
  const line = (t) => (t.state === "on" ? `Episode ${t.next}` : t.state === "plan" ? "On your plan" : t.mine ? `You gave it ${t.mine}` : `You ${SEE[t.kind]} it`);
  return {
    show() {
      const r = row(), t = now;
      draw(root, `<div class="bar"><span class="sign">${icon('<path d="M3.500 9.500a6.500 6.500 0 0 0 13 0" stroke-width="2.600" class="bowl"/><circle cx="10" cy="7.800" r="3.500" class="dot"/>')}Otium</span><div class="tabs" role="group" aria-label="Sections">${["Home", "Movies", "TV", "Anime", "Games"].map((p) => pill(`go ${p}`, p, p === place)).join("")}</div></div>
<div class="scene">${img(t.title, "wide", "wide")}<div class="facts"><p class="state">${line(t)}</p><p class="name">${h(t.title)}</p><p>${t.year} · ${t.genres}</p><p class="about">${h(t.about)}</p><div class="acts">${act(t) ? `<button type="button" class="main" data-k="act">${act(t)}</button>` : ""}${heart(t.love, t.title)}</div></div></div>
<p class="rowname">${place === "Home" ? "Carry on" : YOURS[place]}</p><ul class="line" data-keep="row">${r.map((x) => `<li><button type="button" class="tile" data-k="see ${h(x.title)}" aria-pressed="${x === t}">${img(x.title, "small")}<b>${h(x.title)}</b><small>${line(x)}</small>${x.of && x.state === "on" ? `<progress max="${x.of}" value="${x.next - 1}" aria-hidden="true"></progress>` : ""}</button></li>`).join("")}</ul><p class="unseen" role="status">${h(said)}</p>`);
    },
    press(k) {
      const v = k.slice(k.indexOf(" ") + 1); said = "";
      if (k.startsWith("go ")) { place = v; now = row()[0] || now; root.querySelector("[data-keep]")?.scrollTo({ left: 0, behavior: "instant" }); }
      else if (k.startsWith("see ")) now = list.find((t) => t.title === v);
      else if (k === "heart") now.love = !now.love;
      else if (k === "act") { if (now.state === "on" && (!now.of || now.next < now.of)) { now.next++; said = `Episode ${now.next} is next`; } else { now.state = "done"; said = `You ${SEE[now.kind]} it`; } }
      this.show();
      if (k === "act" && !act(now)) root.querySelector('[data-k="heart"]').focus({ preventScroll: true });
    },
  };
});

/* ------------------------------------------------ what you have seen: one memory for the page of the series and for the map */
const SEEN = {}, tell = [], known = (s) => (SEEN[s] ??= new Set());
for (const [s, n] of [["Breaking Bad", 25], ["The Boys", 3], ["Loki", 2]]) SHOWS[s].flatMap((x, i) => x.map((_, j) => `${i}.${j}`)).slice(0, n).forEach((k) => known(s).add(k));
const total = (s) => SHOWS[s].reduce((n, x) => n + x.length, 0), follow = () => { for (const f of tell) f(); };
const flip = (s, k) => { const m = known(s); m.has(k) ? m.delete(k) : m.add(k); follow(); };
const seenWords = (s) => (known(s).size === total(s) ? "You have seen everything." : `You have seen ${known(s).size} of ${total(s)}.`);

piece("title", (root) => {
  const S = "Breaking Bad", names = ["Plan to watch", "Watching", "Watched", "On hold", "Dropped"]; let state = "Watching", mine = 0, love = true, season = 2;
  const p = {
    show() {
      const m = known(S); if (m.size === total(S) && state === "Watching") state = "Watched"; else if (m.size < total(S) && state === "Watched") state = "Watching";
      draw(root, `<div class="scene">${img(S, "wide", "wide")}<div class="facts"><p class="state">${state}</p><p class="name">${S}</p><p>Series · 2008 · 5 seasons</p><p class="score"><b>9.2</b> <span>of 10<br>on TVmaze</span></p></div>${img(S, "", "cover")}</div>
<div class="body"><div class="set" role="group" aria-label="Where you are with it">${names.map((n) => pill(`state ${n}`, n, n === state)).join("")}${heart(love, S)}</div>
<div class="set marks" role="group" aria-label="Your rating">${Array.from({ length: 10 }, (_, i) => `<button type="button" class="mark${i < mine ? " in" : ""}" data-k="rate ${i + 1}" aria-pressed="${mine === i + 1}">${i + 1}</button>`).join("")}<span class="says" role="status">${mine ? `You gave it ${mine}` : "Give it a rating"}</span></div>
<div class="set" role="group" aria-label="Seasons">${SHOWS[S].map((x, i) => pill(`season ${i}`, `${x.every((_, j) => m.has(`${i}.${j}`)) ? icon(CHECK) : ""}Season ${i + 1}`, i === season)).join("")}</div>
<ol class="episodes" data-keep="list" tabindex="0" aria-label="Episodes of season ${season + 1}">${SHOWS[S][season].map(([t, r, d], j) => { const k = `${season}.${j}`, on = m.has(k); return `<li><span class="n">${j + 1}</span><span class="t"><b>${h(t)}</b><small>${day(d)}</small></span><span class="r">${r.toFixed(1)}</span><button type="button" class="round tick" data-k="seen ${k}" aria-pressed="${on}" aria-label="Seen: ${h(t)}">${icon(CHECK)}</button></li>`; }).join("")}</ol></div>`);
    },
    press(k) {
      const v = k.slice(k.indexOf(" ") + 1);
      if (k.startsWith("season")) { season = +v; root.querySelector("[data-keep]").scrollTop = 0; }
      if (k.startsWith("rate")) mine = mine === +v ? 0 : +v;
      if (k === "heart") love = !love;
      if (k.startsWith("state")) { state = v; if (v === "Watched") SHOWS[S].forEach((x, i) => x.forEach((_, j) => known(S).add(`${i}.${j}`))); if (v === "Plan to watch") known(S).clear(); if (v === "Watching" && known(S).size === total(S)) known(S).delete(`4.${SHOWS[S][4].length - 1}`); return follow(); }
      if (k.startsWith("seen")) return flip(S, v);
      p.show();
    },
  };
  tell.push(() => p.show());
  return p;
});

piece("map", (root) => {
  const STEPS = [6, 6.8, 7.4, 8, 8.6, 9.2], step = (r) => STEPS.filter((x) => r >= x).length, best = {}; let S = "Breaking Bad", at_ = "";
  for (const s in SHOWS) best[s] = SHOWS[s].flatMap((x, i) => x.map((e, j) => [e[1], `${i}.${j}`])).reduce((a, b) => (b[0] > a[0] ? b : a))[1];
  const about = (k) => { const [i, j] = k.split(".").map(Number), e = SHOWS[S][i][j]; return `<b>${h(e[0])}</b> <span>Season ${i + 1}, episode ${j + 1}, shown on ${day(e[2])}. ${e[1].toFixed(1)} of 10${k === best[S] ? ", the best of all" : ""}.</span>`; };
  const p = {
    show() {
      const wide = Math.max(...SHOWS[S].map((x) => x.length)), m = known(S), here = at_ || best[S];
      draw(root, `<div class="set" role="group" aria-label="Series">${Object.keys(SHOWS).map((s) => pill(`show ${s}`, s, s === S)).join("")}<span class="says" role="status">${seenWords(S)}</span></div>
<div class="grid" data-keep="grid"><table class="cells"><thead><tr><td></td>${Array.from({ length: wide }, (_, j) => `<th scope="col"><span class="unseen">Episode </span>${j + 1}</th>`).join("")}<td></td></tr></thead><tbody>${SHOWS[S].map((x, i) => `<tr><th scope="row">Season ${i + 1}</th>${x.map((e, j) => { const k = `${i}.${j}`; return `<td><button type="button" class="s${step(e[1])}" data-k="${k}" aria-pressed="${m.has(k)}" tabindex="${k === here ? 0 : -1}" aria-label="${h(e[0])}, ${e[1].toFixed(1)}">${e[1].toFixed(1)}</button></td>`; }).join("")}<td class="mean"${wide - x.length ? ` colspan="${wide - x.length + 1}"` : ""}>${(x.reduce((n, e) => n + e[1], 0) / x.length).toFixed(1)} on average</td></tr>`).join("")}</tbody></table></div>
<p class="tells">${about(here)}</p><div class="key"><ul>${["under 6", "6", "6.8", "7.4", "8", "8.6", "9.2 and up"].map((t, i) => `<li><i class="s${i}"></i>${t}</li>`).join("")}</ul><p>Press an episode when you have seen it. It gets a white line.</p></div>`);
    },
    press(k) { if (k.startsWith("show ")) { S = k.slice(5); at_ = ""; return p.show(); } at_ = k; flip(S, k); },
    point(e) { const b = e.target.closest?.(".cells button"); if (!b || b.dataset.k === at_) return; root.querySelectorAll('.cells button[tabindex="0"]').forEach((x) => { x.tabIndex = -1; }); b.tabIndex = 0; at_ = b.dataset.k; root.querySelector(".tells").innerHTML = about(at_); },
    key(e) {
      const b = e.target.closest?.(".cells button"), go = { ArrowRight: [0, 1], ArrowLeft: [0, -1], ArrowDown: [1, 0], ArrowUp: [-1, 0] }[e.key]; if (!b || !go) return;
      e.preventDefault(); const [i, j] = b.dataset.k.split(".").map(Number), x = SHOWS[S][i + go[0]]; if (x) root.querySelector(`[data-k="${i + go[0]}.${Math.min(x.length - 1, Math.max(0, j + go[1]))}"]`).focus();
    },
  };
  tell.push(() => p.show());
  return p;
});

/* ------------------------------------------------ a game: what is done, what is left, how rare it is. The shares are Steam's, the progress is made up */
piece("game", (root) => {
  const all = FEATS.map(([name, how, share], i) => ({ name, how, share, i })), got = new Set([...all].sort((a, b) => b.share - a.share).slice(0, 27).map((f) => f.i)); let which = "left", rare = false;
  return {
    show() {
      const list = all.filter((f) => which === "all" || got.has(f.i) === (which === "got")).sort((a, b) => (rare ? a.share - b.share : b.share - a.share)), rarest = all.filter((f) => got.has(f.i)).reduce((a, b) => (b.share < a.share ? b : a));
      draw(root, `<div class="scene low">${img("ELDEN RING", "wide", "wide")}<div class="facts"><p class="state">Played</p><p class="name">ELDEN RING</p><p>Game · 2022 · RPG, Action</p></div>${img("ELDEN RING", "", "cover")}</div>
<div class="body"><div class="sum"><p><b>${got.size}</b> of ${all.length} achievements</p><progress max="${all.length}" value="${got.size}" aria-label="Achievements"></progress><p class="soft">Your rarest: ${h(rarest.name)}. ${rarest.share}% of players have it.</p></div>
<div class="set" role="group" aria-label="Which achievements">${[["left", "Still to get"], ["got", "Yours"], ["all", "All"]].map(([k, t]) => pill(`which ${k}`, t, k === which)).join("")}<span class="gap"></span>${pill("rare", "Rarest first", rare)}</div>
<ul class="feats" data-keep="list" tabindex="0" aria-label="${one(list.length, "achievement")}">${list.map((f) => `<li class="${got.has(f.i) ? "" : "not"}"><i class="badge x${f.i % 7} y${Math.floor(f.i / 7)}"></i><span class="t"><b>${h(f.name)}</b><small>${h(f.how)}</small></span><span class="r">${f.share}%</span></li>`).join("")}</ul></div>`);
    },
    press(k) { if (k === "rare") rare = !rare; else which = k.slice(6); root.querySelector("[data-keep]").scrollTop = 0; this.show(); },
  };
});

/* ------------------------------------------------ the shuffle */
const PLAN = [["Red Rising", "Books", "2014 · Pierce Brown"], ["Cyberpunk 2077", "Games", "2020 · RPG"], ["Deadpool", "Films", "2016 · Comedy, Action"], ["Doctor Strange", "Films", "2016 · Fantasy, Action"], ["Chainsaw Man", "Anime", "2022 · Action, Horror"], ["Red Dead Redemption 2", "Games", "2019 · Adventure"], ["Berserk", "Books", "1989 · Kentaro Miura"], ["The Flash", "Series", "2014 · Superhero"], ["Dune", "Books", "1965 · Frank Herbert"], ["Vinland Saga", "Books", "2005 · Makoto Yukimura"], ["Forrest Gump", "Films", "1994 · Drama"], ["Friends", "Series", "1994 · Comedy"], ["Your Name.", "Anime", "2016 · Romance"], ["Terraria", "Games", "2011 · Adventure"], ["Death Note", "Anime", "2006 · Mystery"], ["Loki", "Series", "2021 · Sci-Fi"]];
piece("shuffle", (root) => {
  let kind = "Anything", won = 0, busy = false; const pool = () => PLAN.filter((t) => kind === "Anything" || t[1] === kind), card = (t) => `<li>${img(t[0])}</li>`;
  const round = (n) => { const l = pool(); return l[((n % l.length) + l.length) % l.length]; };
  const words = (t) => `<p class="name">${h(t[0])}</p><p>${t[2]}</p>`;
  const p = {
    show() {
      draw(root, `<div class="set" role="group" aria-label="What to draw from">${["Anything", "Films", "Series", "Anime", "Games", "Books"].map((k) => pill(`kind ${k}`, k, k === kind)).join("")}</div>
<div class="reel"><ul>${[-3, -2, -1, 0, 1, 2, 3].map((d) => card(round(won + d))).join("")}</ul></div><div class="won" aria-live="polite">${words(round(won))}</div><button type="button" class="main" data-k="again">Shuffle</button>`);
    },
    press(k) { if (k.startsWith("kind ")) { if (busy) return; kind = k.slice(5); won = 0; p.show(); } p.spin(); },
    async spin() {
      if (busy) return; busy = true;
      const l = pool(), was = won, steps = l.length * Math.ceil(14 / l.length) + 1 + Math.floor(Math.random() * (l.length - 1)), reel = root.querySelector(".reel ul"); won += steps;       // never the same twice in a row, and every title goes by, the winner too
      if (!still.matches) {
        reel.innerHTML = Array.from({ length: steps + 7 }, (_, i) => card(round(was - 3 + i))).join(""); reel.querySelectorAll("img").forEach((i) => { i.loading = "eager"; }); root.querySelector(".won").classList.add("wait"); root.classList.add("spins");
        const far = reel.children[steps].offsetLeft - reel.children[0].offsetLeft;
        await reel.animate([{ transform: "none" }, { transform: `translateX(${-far}px)` }], { duration: 2300, easing: "cubic-bezier(.12,.7,.12,1)", fill: "forwards" }).finished.catch(() => {});
        root.classList.remove("spins");
      }
      reel.getAnimations().forEach((a) => a.cancel()); reel.innerHTML = [-3, -2, -1, 0, 1, 2, 3].map((d) => card(round(won + d))).join(""); reel.querySelectorAll("img").forEach((i) => { i.loading = "eager"; }); const w = root.querySelector(".won"); w.innerHTML = words(round(won)); w.classList.remove("wait"); root.querySelector(".main").textContent = "Shuffle again"; busy = false;
    },
  };
  return p;
});

/* ------------------------------------------------ dark, light, and the colour */
piece("looks", (root) => {
  const app = document.getElementById("day-app"), light = matchMedia("(prefers-color-scheme: light)"), colours = ["Amber", "Coral", "Rose", "Orchid", "Lavender", "Sky", "Lagoon", "Mint", "Lime", "Pearl"]; let theme = "Light", colour = "Amber";
  const p = {
    show() {
      app.dataset.theme = (theme === "As in Windows" ? light.matches : theme === "Light") ? "light" : "dark"; app.dataset.accent = colour.toLowerCase();
      draw(root, `<div class="set" role="group" aria-label="Theme">${["Dark", "Light", "As in Windows"].map((t) => pill(`theme ${t}`, t, t === theme)).join("")}</div><div class="set dots" role="group" aria-label="Accent colour">${colours.map((c) => `<button type="button" class="swatch ${c.toLowerCase()}" data-k="colour ${c}" aria-pressed="${c === colour}" aria-label="${c}" title="${c}"></button>`).join("")}</div>`);
    },
    press(k) { if (k.startsWith("theme ")) theme = k.slice(6); else colour = k.slice(7); p.show(); },
  };
  light.addEventListener("change", () => p.show());
  return p;
});

/* ------------------------------------------------ the example profile */
piece("profile", (root) => {
  const PARTS = [["numbers", "Numbers"], ["feats", "Achievements"], ["loved", "Favourites"], ["lately", "Lately"], ["plan", "Plan"]], on = new Set(["numbers", "feats", "loved"]); let all = false;
  const covers = (name, list) => `<p class="rowname">${name}</p><ul class="covers">${list.map((t) => `<li>${img(t)}<small>${h(t)}</small></li>`).join("")}</ul>`;
  const LOOK = {
    numbers: () => `<dl>${[["Films", 6], ["Series", 3], ["Anime", 4], ["Hours in games", 412], ["Achievements", 142]].map(([a, b]) => `<div><dt>${a}</dt><dd>${b}</dd></div>`).join("")}</dl>`,
    feats: () => `<p class="rowname">Game achievements</p><ul class="two">${[["ELDEN RING", 27, 42], ["Terraria", 115, 115]].map(([t, a, b]) => `<li>${img(t)}<span><b>${t}</b><progress max="${b}" value="${a}" aria-hidden="true"></progress><small>${a === b ? `All ${b}` : `${a} of ${b}`}</small></span></li>`).join("")}</ul>`,
    loved: () => covers("Loved most", ["The Lord of the Rings: The Return of the King", "Breaking Bad", "Fullmetal Alchemist: Brotherhood", "Project Hail Mary", "Death Note", "Dune", "Your Name."]),
    lately: () => covers("Lately", ["Friends", "Vinland Saga", "Avengers: Infinity War"]), plan: () => covers("Wants to get to", ["Red Rising", "Cyberpunk 2077", "Doctor Strange", "Berserk"]),
  };
  return {
    show() {
      draw(root, `<div class="choose"><div class="set" role="group" aria-label="What is on the page">${PARTS.map(([k, t]) => pill(`part ${k}`, `${on.has(k) ? icon(CHECK) : ""}${t}`, on.has(k))).join("")}</div><div class="set" role="group" aria-label="Who can open it">${pill("link", "People with the link", !all)}${pill("all", "Everybody", all)}</div></div>
<div class="page"><p class="where">otium-library.vercel.app/u/alex${all ? "" : "/<span>a-long-secret-code</span>"}</p><div class="scene low">${img("The Lord of the Rings: The Return of the King", "wide", "wide")}<div class="facts who"><span class="face" aria-hidden="true">A</span><div><p class="name">Alex</p><p>Long films, short games and far too much anime.</p></div></div></div><div class="body">${PARTS.filter(([k]) => on.has(k)).map(([k]) => LOOK[k]()).join("") || '<p class="soft">Alex has not put anything here yet.</p>'}</div></div>`);
    },
    press(k) { if (k === "all" || k === "link") all = k === "all"; else { const v = k.slice(5); on.has(v) ? on.delete(v) : on.add(v); } this.show(); },
  };
});
