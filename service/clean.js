// What may stand on a profile. The app is a program on somebody's PC, so nothing it sends is trusted: words lose what cannot be seen,
// pictures and links may only lead to the catalogues Otium knows, and whatever was not asked for is left out.
export const PICTURES = ["steamstatic.com", "store-images.s-microsoft.com", "scdn.co", "spotifycdn.com", "simkl.in", "anilist.co", "myanimelist.net", "image.tmdb.org", "wikimedia.org", "wikipedia.org", "akamaihd.net", "steampowered.com",
  "covers.openlibrary.org", "archive.org", "dzcdn.net", "mzstatic.com", "epicgames.com", "ytimg.com", "tvmaze.com", "kitsu.app", "kitsu.io", "crunchyroll.com", "gog-statics.com", "mangadex.org", "igdb.com", "supercell.com"];
const LINKS = ["themoviedb.org", "imdb.com", "tvmaze.com", "simkl.com", "anilist.co", "myanimelist.net", "kitsu.app", "mangadex.org", "store.steampowered.com", "igdb.com", "gog.com", "epicgames.com", "openlibrary.org", "books.apple.com",
  "music.apple.com", "itunes.apple.com", "deezer.com", "open.spotify.com", "wikipedia.org", "letterboxd.com"];
/// What can stand on a page, in its usual order. "banner" and "face" have their own place at the top.
export const PLACES = ["numbers", "loved", "lists", "played", "rarest", "feats", "rates", "genres", "rated", "lately", "plan", "langs"];
export const PARTS = [...PLACES, "banner", "face"];
/// The kinds somebody can have a whole list of, and the parts of a page that can be longer than the page shows.
export const KIND = ["movie", "tv", "anime", "game", "book", "manga", "music"];
export const LISTS = [...KIND, "loved", "played", "feats", "lately", "plan"];
const KINDS = new Set(KIND), STATES = new Set(["completed", "in_progress", "planned", "paused", "dropped"]);
export const isRef = (x) => typeof x === "string" && /^(movie|tv|anime|game|book|manga)-[\w-]{10}$/.test(x);
const RESERVED = new Set(["admin", "api", "desk", "help", "me", "mod", "moderator", "new", "official", "otium", "otium-library", "report", "root", "rules", "support", "system", "null", "undefined"]);

export const words = (x, most) => (typeof x === "string" ? [...x.normalize("NFC").replace(/[\p{Cc}\p{Cs}\p{Co}\u200b\u200e\u200f\u202a-\u202e\u2060-\u206f\ufeff]/gu, " ").replace(/\p{M}{5,}/gu, "").replace(/\s+/g, " ").trim()].slice(0, most).join("").trim() : "");
export const handle = (x) => { const h = String(x ?? "").trim().toLowerCase(); return /^[a-z0-9][a-z0-9-]{1,22}[a-z0-9]$/.test(h) && !h.includes("--") && !RESERVED.has(h) ? h : null; };
const number = (x, most) => (Number.isFinite(x) && x >= 0 ? Math.min(x, most) : 0);
function address(x, hosts) {
  if (typeof x !== "string" || x.length > 600) return "";
  try {
    const u = new URL(x);
    return u.protocol === "https:" && !u.username && !u.password && !u.port && hosts.some((h) => u.hostname === h || u.hostname.endsWith("." + h)) ? u.href : "";
  } catch {
    return "";
  }
}
const date = (x) => (/^\d{4}-\d\d-\d\d$/.test(x || "") ? x : "");
const tenth = (x, most) => Math.round(number(x, most) * 10) / 10;
const list = (x, most, fn) => (Array.isArray(x) ? x.slice(0, most).map((t) => (t && typeof t === "object" ? fn(t) : null)).filter((t) => t?.title) : []);
const some = (o) => Object.fromEntries(Object.entries(o).filter(([, v]) => v && v.length !== 0));
const more = (t) => some({ ref: isRef(t.ref) ? t.ref : "", state: STATES.has(t.state) ? t.state : "", by: words(t.by, 100), genres: (Array.isArray(t.genres) ? t.genres : []).slice(0, 4).map((g) => words(g, 24)).filter(Boolean), seen: Math.round(number(t.seen, 99999)), of: Math.round(number(t.of, 99999)) });
const tile = (t) => ({ ...more(t), title: words(t.title, 140), sub: words(t.sub, 70), kind: KINDS.has(t.kind) ? t.kind : "", key: /^[\w:.-]{1,120}$/.test(t.key || "") ? t.key : "", year: Math.round(number(t.year, 3000)) || null,
  poster: address(t.poster, PICTURES), back: address(t.back, PICTURES), url: address(t.url, LINKS), day: date(t.day),
  ...(number(t.score, 10) ? { score: tenth(t.score, 10) } : {}), ...(number(t.hours, 1e6) ? { hours: tenth(t.hours, 1e6) } : {}) });
const trophy = (t) => ({ title: words(t.title, 90), icon: address(t.icon, PICTURES), share: tenth(t.share, 100), ...some({ game: words(t.game, 140), ref: isRef(t.ref) ? t.ref : "", text: words(t.text, 200), day: date(t.day) }) });
const figures = (x, most) => (Array.isArray(x) ? x : []).slice(0, most).map((s) => ({ label: words(s?.label, 40), n: Math.round(number(s?.n, 1e9)), ...(number(s?.score, 10) ? { score: tenth(s.score, 10) } : {}) })).filter((s) => s.label && s.n);

/// What an older Otium does not know of stays unsaid: neither yes nor no.
export const parts = (x) => {
  const order = [...new Set(Array.isArray(x?.order) ? x.order : [])].filter((k) => PLACES.includes(k)), chosen = order.length;
  PLACES.forEach((k, n) => { if (!order.includes(k)) order.splice(1 + Math.max(-1, order.indexOf(PLACES.slice(0, n).reverse().find((b) => order.includes(b)))), 0, k); });      // one that is newer than the choice stands after the part before it
  return { ...Object.fromEntries([...PARTS, ...KIND].filter((k) => typeof x?.[k] === "boolean").map((k) => [k, x[k]])), ...(chosen ? { order } : {}) };
};
const feats = (x, most) => list(x, most, (t) => ({ ...tile(t), done: Math.round(number(t.done, 99999)), total: Math.round(number(t.total, 99999)), rare: words(t.rare, 90), share: tenth(t.share, 100), ...(t.best ? { best: list(t.best, 5, trophy) } : {}), ...(t.all ? { all: list(t.all, 150, trophy) } : {}) })).filter((t) => t.total && t.done && t.done <= t.total);
/// Whether a whole list may be there: a kind that was not left out, or a part that is on the page.
export const may = (what, shown) => (KIND.includes(what) ? !!shown.lists && shown[what] !== false : LISTS.includes(what) && !!shown[what]);
/// A whole list. Ratings, hours, days and plans are only in it when the part they belong to is on the page.
export function whole(what, x, shown) {
  if (what === "feats") return feats(x, 60).map((t) => { if (!shown.played) delete t.hours; return t; });
  const all = list(x, 3000, tile);
  if (!shown.rated && what !== "loved") for (const t of all) delete t.score;
  if (!shown.played) for (const t of all) delete t.hours;
  if (!KIND.includes(what)) return all;
  if (!shown.lately) for (const t of all) t.day = "";
  return all.filter((t) => t.kind === what && (shown.plan || t.state !== "planned"));
}
/// The page of a person, and only the parts they chose to show.
export function page(d, shown) {
  d = d && typeof d === "object" ? d : {};
  const got = { accent: /^#[0-9a-f]{6}$/i.test(d.accent || "") ? d.accent : "#FFB454", back: address(d.back, PICTURES) };
  if (shown.order) got.order = shown.order;
  if (shown.numbers) got.numbers = figures(d.numbers, 8);
  if (shown.genres) got.genres = figures(d.genres, 8);
  if (shown.langs) got.langs = figures(d.langs, 8);
  if (shown.rates && Array.isArray(d.rates?.hist)) {
    const hist = Array.from({ length: 10 }, (_, i) => Math.round(number(d.rates.hist[i], 1e6))), count = hist.reduce((a, b) => a + b, 0);
    if (count) got.rates = { hist, count, average: tenth(d.rates.average, 10) };
  }
  if (shown.rarest) got.rarest = list(d.rarest, 12, trophy).filter((t) => t.share);
  if (shown.rated) got.rated = Object.fromEntries([...KINDS].map((k) => [k, list(d.rated?.[k], 24, tile).filter((t) => t.score)]).filter(([, l]) => l.length));
  if (shown.feats) got.feats = feats(d.feats, 24);
  for (const k of ["loved", "played", "lately", "plan"]) if (shown[k]) got[k] = list(d[k], 24, tile);
  return got;
}
/// A picture of the person, or the wide one behind their name: a JPEG or PNG, by what is in it and not by what it is called.
export function face(x, most = 280_000) {
  if (typeof x !== "string" || x.length > most || !/^[A-Za-z0-9+/]+=*$/.test(x)) return "";
  const b = Buffer.from(x, "base64");
  return b.length > 100 && (b.subarray(0, 3).equals(Buffer.from([0xff, 0xd8, 0xff])) || b.subarray(0, 8).equals(Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]))) ? b.toString("base64") : "";
}
