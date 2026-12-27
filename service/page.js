// The pages people see in a browser. Plain HTML without a single script: every word on it was typed by a stranger, so all of them go through h().
const h = (x) => String(x ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
const n = (x) => Number(x || 0).toLocaleString("en-US");
const frame = (title, body, about = "", image = "", more = "") => `<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><meta name="color-scheme" content="dark">
<title>${h(title)}</title>${about ? `<meta name="description" content="${h(about)}"><meta property="og:title" content="${h(title)}"><meta property="og:description" content="${h(about)}">` : ""}${image ? `<meta property="og:image" content="${h(image)}">` : ""}
<link rel="icon" href="/look/otium.svg"><link rel="stylesheet" href="/look/profile.css?2">${more}</head><body>${body}</body></html>`;
const plain = (title, body) => frame(title, `<main class="plain"><p><a class="home" href="/"><img src="/look/otium.svg" width="36" height="36" alt="">Otium</a></p>${body}</main>`);
const foot = (more = "") => `<footer><p><a href="/">Made with Otium</a>, a library for everything you watch, play, read and hear.</p><p>${more}<a href="/rules">Rules</a> <a href="https://github.com/otium-library/otium/blob/main/docs/PRIVACY.md">Privacy</a></p>
<p class="small">Covers and names come from TMDB, IGDB, AniList, Steam and other catalogues and belong to their owners. Otium uses the TMDB API but is not endorsed or certified by TMDB.</p></footer>`;

const ONE = { movie: "Film", tv: "Series", anime: "Anime", manga: "Manga", book: "Book", game: "Game", music: "Music" };
const ink = (hex) => { const [r, g, b] = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16)); return r * 0.299 + g * 0.587 + b * 0.114 > 140 ? "#111114" : "#ffffff"; };
const day = (d) => new Date(`${d}T00:00:00Z`).toLocaleDateString("en-GB", { day: "numeric", month: "long", timeZone: "UTC", ...(Date.now() - new Date(d) > 300 * 864e5 ? { year: "numeric" } : {}) });
const cover = (t) => (t.poster ? `<img src="${h(t.poster)}" alt="" loading="lazy" decoding="async">` : `<span class="drawn">${h(t.title)}</span>`);
const go = (t, body, cls) => (t.url ? `<a class="${cls}" href="${h(t.url)}" rel="noopener nofollow ugc">${body}</a>` : `<div class="${cls}">${body}</div>`);
const score = (t) => (t.score ? `<i class="score"><span class="off">Rated </span>${t.score}</i>` : "");
const hours = (x) => `${x < 10 ? x : n(Math.round(x))} ${x === 1 ? "hour" : "hours"}`;
const li = (body) => `<li>${body}</li>`;
const tile = (t) => li(go(t, `<span class="cover">${cover(t)}${score(t)}</span><b>${h(t.title)}</b><small>${h([t.sub || ONE[t.kind], t.day && day(t.day)].filter(Boolean).join(", "))}</small>`, "tile"));
const played = (t) => li(go(t, `${t.back ? `<img src="${h(t.back)}" alt="" loading="lazy" decoding="async">` : t.poster ? `<img src="${h(t.poster)}" alt="" loading="lazy" decoding="async">` : ""}<span class="on"><strong>${hours(t.hours)}</strong><b>${h(t.title)}</b></span>${score(t)}`, "wide-tile"));
const feat = (t) => li(go(t, `${cover(t)}<span><b>${h(t.title)}</b><small>${[t.done < t.total || t.total === 1 ? `${n(t.done)} of ${n(t.total)} ${t.total === 1 ? "achievement" : "achievements"}` : `All ${n(t.total)} achievements`, t.hours ? hours(t.hours) : ""].filter(Boolean).join(", ")}</small><progress max="${t.total}" value="${t.done}" aria-label="${h(t.title)}: ${t.done} of ${t.total} achievements"></progress>${t.best?.length ? `<span class="icons">${t.best.filter((x) => x.icon).map((x) => `<img src="${h(x.icon)}" alt="${h(x.title)}" title="${h(x.title)}, ${x.share}% have it" loading="lazy" width="32" height="32">`).join("")}</span>` : ""}${t.rare ? `<small>Rarest: ${h(t.rare)}, ${t.share}% have it</small>` : ""}</span>`, "feat"));
const rare = (t) => li(`${t.icon ? `<img src="${h(t.icon)}" alt="" loading="lazy" width="56" height="56">` : "<span></span>"}<span><b>${h(t.title)}</b><small>${h(t.game)}</small></span><strong>${t.share}%</strong>`);
const row = (title, list, make, cls = "row") => (list?.length ? `<section><h2>${h(title)}</h2><ul class="${cls}" ${cls === "row" ? 'tabindex="0" ' : ""}aria-label="${h(title)}">${list.map(make).join("")}</ul></section>` : "");

const bars = (title, list) => (list?.length ? `<section class="half"><h2>${h(title)}</h2><ul class="bars">${list.map((g) => li(`<span>${h(g.label)}</span><progress max="${list.reduce((a, x) => Math.max(a, x.n), 1)}" value="${g.n}" aria-hidden="true"></progress><b>${n(g.n)}</b>`)).join("")}</ul></section>` : "");
function rates(d, name) {
  if (!d?.count) return "";
  const most = Math.max(...d.hist), columns = d.hist.map((c, i) => { const tall = c ? 4 + 116 * c / most : 2; return `<g><rect x="${i * 48 + 4}" y="${(144 - tall).toFixed(1)}" width="40" height="${tall.toFixed(1)}" rx="4"${c ? "" : ' class="none-yet"'}/>${c ? `<text x="${i * 48 + 24}" y="${(136 - tall).toFixed(1)}">${n(c)}</text>` : ""}<text x="${i * 48 + 24}" y="166" class="under">${i + 1}</text></g>`; });
  return `<section class="half"><h2>How ${h(name)} rates</h2><p class="average"><strong>${d.average}</strong> on average, out of ${n(d.count)} ${d.count === 1 ? "rating" : "ratings"}</p><svg class="hist" viewBox="0 0 480 172" role="img" aria-label="${h(d.hist.map((c, i) => `${c} times ${i + 1}`).join(", "))}">${columns.join("")}</svg></section>`;
}
const MANY = { movie: "Films", tv: "Series", anime: "Anime", game: "Games", book: "Books", manga: "Manga", music: "Music" };
function rated(all) {
  const kinds = Object.keys(MANY).filter((k) => all?.[k]?.length);
  return kinds.length ? `<section class="rated"><h2>Best rated</h2><div class="tabs" role="radiogroup" aria-label="Of which kind">${kinds.map((k, i) => `<label><input type="radio" name="of" value="${k}"${i ? "" : " checked"}>${MANY[k]}</label>`).join("")}</div>${kinds.map((k) => `<ul class="row of-${k}" tabindex="0" aria-label="${MANY[k]}, best rated">${all[k].map(tile).join("")}</ul>`).join("")}</section>` : "";
}
const USUAL = ["numbers", "loved", "played", "rarest", "feats", "rates", "genres", "rated", "lately", "plan", "langs"];

export function profile(p, key, nonce) {
  const name = p.name || p.handle, first = [...name][0].toUpperCase(), back = p.wide || p.back;
  const make = {
    numbers: () => (p.numbers?.length ? `<dl>${p.numbers.map((s) => `<div><dt>${h(s.label)}</dt><dd>${n(s.n)}</dd></div>`).join("")}</dl>` : ""), loved: () => row("Loved most", p.loved, tile), played: () => row("Most played", p.played, played),
    rarest: () => row("Rarest achievements", p.rarest, rare, "rare"), feats: () => row("Achievements by game", p.feats, feat), rates: () => rates(p.rates, name), genres: () => bars("Watches most", p.genres), rated: () => rated(p.rated),
    lately: () => row("Lately", p.lately, tile), plan: () => row("Wants to get to", p.plan, tile), langs: () => bars("Languages, in XP", p.langs),
  };
  const parts = (p.order || USUAL).filter((k) => Object.hasOwn(make, k)).map((k) => make[k]()).filter(Boolean).join("\n").replace(/(?:<section class="half">.*?<\/section>\s*){2,}/gs, (two) => `<div class="halves">${two}</div>`);
  const face = p.face ? `<img class="face" src="${h(p.face)}" alt="">` : `<svg class="face" viewBox="0 0 100 100" aria-hidden="true"><circle cx="50" cy="50" r="50" fill="${h(p.accent)}"/><text x="50" y="69" text-anchor="middle" font-size="56" fill="${ink(p.accent)}">${h(first)}</text></svg>`;
  const own = /^#[0-9a-f]{6}$/i.test(p.accent) ? `<style nonce="${h(nonce)}">:root{--gold:${p.accent};--on:${ink(p.accent)}}</style>` : "";
  return frame(`${name} on Otium`, `<main><header${back ? ' class="has"' : ""}>${back ? `<img class="back" src="${h(back)}" alt="">` : ""}<div class="who">${face}<div><h1>${h(name)}</h1>${p.about ? `<p>${h(p.about)}</p>` : ""}</div></div></header>
${parts || `<p class="none">${h(name)} has not put anything here yet.</p>`}</main>${foot(`<a href="/report?${h(new URLSearchParams({ handle: p.handle, ...(key ? { key } : {}) }))}">Report this profile</a> `)}`,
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
