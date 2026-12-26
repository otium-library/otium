// What may stand on a profile. The app is a program on somebody's PC, so nothing it sends is trusted: words lose what cannot be seen,
// pictures and links may only lead to the catalogues Otium knows, and whatever was not asked for is left out.
export const PICTURES = ["steamstatic.com", "store-images.s-microsoft.com", "scdn.co", "spotifycdn.com", "simkl.in", "anilist.co", "myanimelist.net", "image.tmdb.org", "wikimedia.org", "wikipedia.org", "akamaihd.net", "steampowered.com",
  "covers.openlibrary.org", "archive.org", "dzcdn.net", "mzstatic.com", "epicgames.com", "ytimg.com", "tvmaze.com", "kitsu.app", "kitsu.io", "crunchyroll.com", "gog-statics.com", "mangadex.org", "igdb.com", "supercell.com"];
const LINKS = ["themoviedb.org", "imdb.com", "tvmaze.com", "simkl.com", "anilist.co", "myanimelist.net", "kitsu.app", "mangadex.org", "store.steampowered.com", "igdb.com", "gog.com", "epicgames.com", "openlibrary.org", "books.apple.com",
  "music.apple.com", "itunes.apple.com", "deezer.com", "open.spotify.com", "wikipedia.org", "letterboxd.com"];
export const PARTS = ["numbers", "feats", "loved", "lately", "plan", "face"];
const KINDS = new Set(["movie", "tv", "anime", "manga", "book", "game", "music"]);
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
const list = (x, most, fn) => (Array.isArray(x) ? x.slice(0, most).map((t) => (t && typeof t === "object" ? fn(t) : null)).filter((t) => t?.title) : []);
const tile = (t) => ({ title: words(t.title, 140), sub: words(t.sub, 70), kind: KINDS.has(t.kind) ? t.kind : "", key: /^[\w:.-]{1,120}$/.test(t.key || "") ? t.key : "", year: Math.round(number(t.year, 3000)) || null,
  poster: address(t.poster, PICTURES), back: address(t.back, PICTURES), url: address(t.url, LINKS), day: /^\d{4}-\d\d-\d\d$/.test(t.day || "") ? t.day : "" });

export const parts = (x) => Object.fromEntries(PARTS.map((k) => [k, x?.[k] === true]));
/// The page of a person, and only the parts they chose to show.
export function page(d, shown) {
  d = d && typeof d === "object" ? d : {};
  const got = { accent: /^#[0-9a-f]{6}$/i.test(d.accent || "") ? d.accent : "#FFB454", back: address(d.back, PICTURES) };
  if (shown.numbers) got.numbers = (Array.isArray(d.numbers) ? d.numbers : []).slice(0, 8).map((s) => ({ label: words(s?.label, 40), n: Math.round(number(s?.n, 1e9)) })).filter((s) => s.label && s.n);
  if (shown.feats) got.feats = list(d.feats, 24, (t) => ({ ...tile(t), done: Math.round(number(t.done, 99999)), total: Math.round(number(t.total, 99999)), rare: words(t.rare, 90), share: Math.round(number(t.share, 100) * 10) / 10 })).filter((t) => t.total && t.done && t.done <= t.total);
  for (const k of ["loved", "lately", "plan"]) if (shown[k]) got[k] = list(d[k], 24, tile);
  return got;
}
/// A picture of the person: a small JPEG or PNG, by what is in it and not by what it is called.
export function face(x) {
  if (typeof x !== "string" || x.length > 280_000 || !/^[A-Za-z0-9+/]+=*$/.test(x)) return "";
  const b = Buffer.from(x, "base64");
  return b.length > 100 && (b.subarray(0, 3).equals(Buffer.from([0xff, 0xd8, 0xff])) || b.subarray(0, 8).equals(Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]))) ? b.toString("base64") : "";
}
