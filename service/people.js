// Profiles for Otium: what somebody chose to show of their library, at an address they can send to a friend.
//
// Signing in: the app gets a signed note from Google that says "this is account number ...", made out to Otium and good for a few minutes. Here the
// signature is checked, the number is turned into a code that cannot be turned back, and the app gets a key of its own. Google's note, the number, the
// name and the email address are not kept. Nobody's profile is seen by anybody until its owner says so, and switching it off empties it.
import { createHash, createHmac, createPublicKey, createVerify, randomBytes, timingSafeEqual } from "node:crypto";
import * as store from "./store.js";
import * as clean from "./clean.js";
import * as look from "./page.js";

const HEAD = { "Cache-Control": "no-store", "Referrer-Policy": "no-referrer", "X-Content-Type-Options": "nosniff" };
const say = (status, what) => new Response(JSON.stringify(what), { status, headers: { ...HEAD, "Content-Type": "application/json" } });
const html = (status, text, open = false, nonce = "") => new Response(text, { status, headers: { ...HEAD, "Content-Type": "text/html; charset=utf-8", ...(open ? {} : { "X-Robots-Tag": "noindex" }),
  "Content-Security-Policy": `default-src 'none'; img-src 'self' ${clean.PICTURES.map((h) => `https://${h} https://*.${h}`).join(" ")}; style-src 'self'${nonce && ` 'nonce-${nonce}'`}; font-src 'self'; form-action 'self'; base-uri 'none'; frame-ancestors 'none'` } });
const hash = (text) => createHash("sha256").update(text).digest("base64url");
const code = () => randomBytes(16).toString("base64url");
const same = (a, b) => timingSafeEqual(createHash("sha256").update(String(a)).digest(), createHash("sha256").update(String(b)).digest());
const secret = () => { if ((process.env.BOX_KEY || "").length < 32) throw new Error("BOX_KEY is missing"); return process.env.BOX_KEY; };
class No extends Error { constructor(status, text) { super(text); this.status = status; } }

/* ------------------------------------------------ who is asking */
let keys = { at: 0, all: [] };
async function google(id) {
  if (!keys.all.some((k) => k.kid === id) && Date.now() - keys.at > 60_000 || Date.now() - keys.at > 3_600_000) {
    const r = await fetch(process.env.GOOGLE_KEYS || "https://www.googleapis.com/oauth2/v3/certs", { signal: AbortSignal.timeout(8000) }).catch(() => null);
    if (!r?.ok) throw new No(502, "Google did not answer");
    keys = { at: Date.now(), all: (await r.json()).keys || [] };
  }
  return keys.all.find((k) => k.kid === id && k.kty === "RSA");
}
/// The number of the Google account, if the note is real, meant for Otium, fresh, and asked for by the same copy that brings it.
async function read(note, nonce) {
  const bad = new No(401, "The sign-in could not be checked. Try again."), part = String(note || "").split(".");
  if (part.length !== 3 || !/^[\w-]{20,100}$/.test(nonce || "")) throw bad;
  let head, d;
  try { [head, d] = part.slice(0, 2).map((p) => JSON.parse(Buffer.from(p, "base64url").toString("utf8"))); } catch { throw bad; }
  const key = head?.alg === "RS256" && await google(head.kid);
  if (!key || !createVerify("RSA-SHA256").update(`${part[0]}.${part[1]}`).verify(createPublicKey({ key, format: "jwk" }), Buffer.from(part[2], "base64url"))) throw bad;
  const now = Date.now() / 1000, mine = (process.env.GOOGLE_CLIENT_ID || "").split(",").map((x) => x.trim()).filter(Boolean);
  if (!["https://accounts.google.com", "accounts.google.com"].includes(d.iss) || !mine.includes(d.aud) || !(d.exp > now) || !(Math.abs(now - d.iat) < 600) || d.nonce !== hash(nonce) || typeof d.sub !== "string" || !d.sub) throw bad;
  return d.sub;
}
const who = (sub) => createHmac("sha256", secret()).update(`people:${sub}`).digest("base64url");
const bearer = (request) => /^Bearer ([\w-]{43})$/.exec(request.headers.get("authorization") || "")?.[1];
async function me(request) {
  const token = bearer(request), id = token && await store.behind(hash(token)), p = id && await store.byWho(id);
  if (!p) throw new No(401, "Sign in again.");
  return p;
}
async function body(request, most) {
  if (Number(request.headers.get("content-length") || 0) > most) throw new No(413, "That is too much.");
  const text = await request.text();
  if (text.length > most) throw new No(413, "That is too much.");
  return text;
}
const json = async (request, most) => { try { const d = JSON.parse(await body(request, most)); if (d && typeof d === "object" && !Array.isArray(d)) return d; } catch (e) { if (e instanceof No) throw e; } throw new No(400, "That could not be read."); };

const site = (request) => process.env.SITE || new URL(request.url).origin;
const link = (request, p) => (p.handle && p.mode !== "off" ? `${site(request)}/u/${p.handle}${p.mode === "link" ? `/${p.code}` : ""}` : "");
const own = async (request, p) => ({ handle: p.handle || "", mode: p.mode, parts: JSON.parse(p.parts), link: link(request, p), down: !!p.down, at: Number(p.at), wide: await store.bannerStamp(p.who), lists: Object.fromEntries((await store.lists(p.who)).map((l) => [l.what, l.stamp])) });

/* ------------------------------------------------ your own profile */
async function signin(request) {
  const b = await json(request, 8000), id = who(await read(b.id_token, b.nonce)), now = Date.now(), token = randomBytes(32).toString("base64url");
  await store.join(id, code(), now);
  await store.open(hash(token), id, now);
  return say(200, { token, me: await own(request, await store.byWho(id)) });
}
async function mine(request) {
  const p = await me(request);
  if (request.method === "GET") return say(200, await own(request, p));
  if (request.method === "DELETE") { await store.forget(p.who, !!p.down); return say(200, { ok: true }); }
  const b = await json(request, 4_000_000), to = {};
  if (p.down) throw new No(403, "This profile was taken down because of the rules. You can still delete it.");
  if ("handle" in b) { to.handle = clean.handle(b.handle); if (!to.handle) throw new No(400, "An address has 3 to 24 letters, digits or single hyphens. Some words are kept back."); }
  if ("mode" in b) { if (!["off", "link", "all"].includes(b.mode)) throw new No(400, "That could not be read."); to.mode = b.mode; }
  const mode = to.mode ?? p.mode, was = JSON.parse(p.parts), shown = "parts" in b ? clean.parts(b.parts) : clean.parts(was);
  if (mode !== "off" && !(to.handle ?? p.handle)) throw new No(400, "Choose an address first.");
  if ("parts" in b) to.parts = JSON.stringify(shown);
  if (b.fresh) to.code = code();
  if (mode === "off" || !shown.banner) await store.hang(p.who, "");
  else if ("wide" in b) { const w = clean.face(b.wide, 1_700_000); await store.hang(p.who, w, w && hash(w).slice(0, 12)); }
  if (mode === "off") Object.assign(to, { data: "{}", name: "", about: "", face: "", stamp: "" });              // off means that nothing is here
  else {
    if ("name" in b) to.name = clean.words(b.name, 40);
    if ("about" in b) to.about = clean.words(b.about, 160);
    if ("data" in b || "parts" in b) to.data = JSON.stringify(clean.page("data" in b ? b.data : JSON.parse(p.data), shown));      // what is no longer shown is gone from here as well
    if (!shown.face) Object.assign(to, { face: "", stamp: "" });
    else if ("face" in b) { to.face = clean.face(b.face); to.stamp = to.face ? hash(to.face).slice(0, 12) : ""; }
  }
  if (!await store.change(p.who, { ...to, at: Date.now() })) throw new No(409, "Somebody else has this address. Try another.");
  await lists(p.who, mode === "off" ? {} : shown, clean.parts(was), b.lists);
  return say(200, await own(request, await store.byWho(p.who)));
}
/// What was switched off is gone from the whole lists too: they go at once, and the app brings them again without it.
async function lists(id, shown, was, sent) {
  const less = ["rated", "played", "lately", "plan"].some((k) => was[k] && !shown[k]);
  for (const l of await store.lists(id)) if (less || !clean.may(l.what, shown)) await store.drop(id, l.what);
  for (const [what, l] of Object.entries(sent && typeof sent === "object" ? sent : {})) {
    if (!clean.may(what, shown)) continue;
    const all = clean.whole(what, l?.tiles, shown), stamp = /^[\w-]{12}$/.test(l?.stamp || "") ? l.stamp : "";
    if (all.length && stamp) await store.keep(id, what, stamp, all, clean.KIND.includes(what) ? all.slice(0, 24) : []);
    else await store.drop(id, what);
  }
}
async function leave(request) { const t = bearer(request); if (t) await store.shut(hash(t)); return say(200, { ok: true }); }

/* ------------------------------------------------ somebody else's */
/// A profile that is off, taken down, or asked for without its link looks exactly like one that never was.
async function seen(name, key) {
  const h = clean.handle(name), p = h && await store.byHandle(h);
  return p && !p.down && (p.mode === "all" || p.mode === "link" && key && same(key, p.code)) ? p : null;
}
const picture = (p, what = "face", stamp = p.stamp) => (stamp ? `/api/people/${what}?${new URLSearchParams({ handle: p.handle, ...(p.mode === "link" ? { key: p.code } : {}), v: stamp })}` : "");
const shown = async (p) => { const [stamp, all] = await Promise.all([store.bannerStamp(p.who), store.lists(p.who)]), wide = picture(p, "banner", stamp); return { lists: Object.fromEntries(all.map((l) => [l.what, l.n])), shelves: Object.fromEntries(clean.KIND.map((k) => [k, all.find((l) => l.what === k)]).filter(([, l]) => l).map(([k, l]) => [k, JSON.parse(l.first)])), handle: p.handle, name: p.name, about: p.about, face: picture(p), at: Number(p.at), ...JSON.parse(p.data), ...(wide ? { wide } : {}) }; };

async function get(q) {
  const p = await seen(q.get("handle"), q.get("key"));
  return p ? say(200, await shown(p)) : say(404, { error: "Nothing here" });
}
/// A whole list. The achievements inside a game are read with that game.
async function whole(p, what) {
  if (!clean.LISTS.includes(what)) return null;
  const all = await store.list(p.who, what), page = JSON.parse(p.data)[what];
  const got = all.length ? all : Array.isArray(page) ? page : [];
  return got.length ? got.map(({ all: _, ...t }) => t) : null;
}
/// All that this person shows of one title, put together from every place it stands in.
async function about(p, ref) {
  if (!clean.isRef(ref)) return null;
  const d = JSON.parse(p.data), kind = ref.split("-")[0], got = {};
  const take = (all) => { const t = (Array.isArray(all) ? all : []).find((x) => x.ref === ref); for (const [k, v] of Object.entries(t || {})) if (v && k !== "sub" && !(k in got && got[k])) got[k] = v; };
  take(await store.list(p.who, kind));
  for (const k of ["loved", "played", "lately", "plan"]) take(d[k]);
  take(d.rated?.[kind]);
  if (kind === "game") { take(await store.list(p.who, "feats")); take(d.feats); }
  if (!got.title) for (const k of ["loved", "played", "lately", "plan"]) take(await store.list(p.who, k));
  return got.title ? got : null;
}
async function rows(q) {
  const p = await seen(q.get("handle"), q.get("key")), tiles = p && await whole(p, q.get("of"));
  return tiles ? say(200, { handle: p.handle, name: p.name, tiles }) : say(404, { error: "Nothing here" });
}
async function title(q) {
  const p = await seen(q.get("handle"), q.get("key")), t = p && await about(p, q.get("title"));
  return t ? say(200, { handle: p.handle, name: p.name, face: picture(p), title: t }) : say(404, { error: "Nothing here" });
}
async function face(q, from = store.face) {
  const p = await seen(q.get("handle"), q.get("key")), b = p ? Buffer.from(await from(p.who), "base64") : null;
  return b?.length ? new Response(b, { headers: { ...HEAD, "Content-Type": b[0] === 0xff ? "image/jpeg" : "image/png" } }) : say(404, { error: "Nothing here" });
}
async function find(q) {
  const text = clean.words(q.get("q"), 40);
  return say(200, { people: [...text].length < 2 ? [] : (await store.search(text)).map((p) => ({ handle: p.handle, name: p.name, about: p.about, face: picture({ ...p, mode: "all" }) })) });
}
async function visit(q) {
  const p = await seen(q.get("handle"), q.get("key")), nonce = code();
  if (!p) return html(404, look.nothing());
  const key = p.mode === "link" ? p.code : "", at = `/u/${p.handle}${key && `/${key}`}`, who = { handle: p.handle, name: p.name || p.handle, face: picture(p), accent: JSON.parse(p.data).accent, key, at };
  if (q.has("title")) { const t = await about(p, q.get("title")); return t ? html(200, look.title(t, who, nonce), false, nonce) : html(404, look.nothing()); }
  if (q.has("of")) { const all = await whole(p, q.get("of")); return all ? html(200, look.whole(q.get("of"), all, who, q, nonce), false, nonce) : html(404, look.nothing()); }
  return html(200, look.profile({ ...await shown(p), at }, key, nonce), p.mode === "all", nonce);
}

/* ------------------------------------------------ when something is not right */
const WHY = { hate: "Hate or harassment", sexual: "Sexual content", person: "Pretends to be somebody else", private: "Shows private things about a person", other: "Something else" };
async function report(request, q) {
  if (request.method === "GET") { const p = await seen(q.get("handle"), q.get("key")); return p ? html(200, look.report(p, q.get("key") || "", WHY)) : html(404, look.nothing()); }
  const f = new URLSearchParams(await body(request, 6000)), p = await seen(f.get("handle"), f.get("key"));
  if (p && WHY[f.get("why")]) await store.report(code(), p.who, f.get("why"), clean.words(f.get("words"), 500), Date.now());
  return html(200, look.thanks());
}
/// The desk of whoever runs this service: what was reported, and taking a profile down or putting it back. Closed as long as no DESK_KEY is set.
async function desk(request) {
  const set = process.env.DESK_KEY || "";
  if (set.length < 24) return html(404, look.nothing());
  if (request.method === "GET") return html(200, look.door());
  const f = new URLSearchParams(await body(request, 6000)), key = f.get("key") || "", id = f.get("who");
  if (!same(key, set)) return html(403, look.door("That is not the key."));
  if (id && f.get("act") === "down") await store.change(id, { down: 1 });
  if (id && f.get("act") === "back") { await store.change(id, { down: 0 }); await store.settle(id); }
  if (id && f.get("act") === "fine") await store.settle(id);
  return html(200, look.desk(await store.reports(), key, WHY));
}

const WAYS = { signin: ["POST", signin], me: ["GET POST DELETE", mine], out: ["POST", leave], get: ["GET", (_, q) => get(q)], list: ["GET", (_, q) => rows(q)], title: ["GET", (_, q) => title(q)], face: ["GET", (_, q) => face(q)], banner: ["GET", (_, q) => face(q, store.banner)], find: ["GET", (_, q) => find(q)], page: ["GET", (_, q) => visit(q)], report: ["GET POST", report], desk: ["GET POST", desk] };
export async function people(request) {
  const u = new URL(request.url), q = new URLSearchParams(u.search), on = /^\/u\/([^/]+)(?:\/([^/]+))?\/?$/.exec(u.pathname);       // whether the address arrives as it was typed or as vercel.json rewrote it
  if (on) { q.set("handle", on[1]); if (on[2]) q.set("key", on[2]); }
  const what = on ? "page" : /^\/(?:api\/people\/)?(\w+)\/?$/.exec(u.pathname)?.[1], name = what && Object.hasOwn(WAYS, what) ? what : q.get("what"), way = Object.hasOwn(WAYS, name || "") ? WAYS[name] : null;
  try {
    if (!way) return say(404, { error: "Nothing here" });
    if (!way[0].split(" ").includes(request.method)) return say(405, { error: "Not like this" });
    return await way[1](request, q);
  } catch (e) {
    if (e instanceof No) return say(e.status, { error: e.message });
    console.error("people:", e?.message);                           // never what was sent
    return say(500, { error: "The profiles are not reachable just now." });
  }
}
