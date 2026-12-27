// The profile service on this PC, with a database in memory and a stand-in for Google. Used by test_people.py and test_online.py; nothing goes online.
// The statements in service/store.js are the ones the real database gets.
import { createServer } from "node:http";
import { createHash, createSign, generateKeyPairSync } from "node:crypto";
import { readFile } from "node:fs/promises";
import { DatabaseSync } from "node:sqlite";
import { pathToFileURL } from "node:url";
import { join, extname } from "node:path";

const [, , folder] = process.argv;
const serve = (fn) => new Promise((done) => {
  const s = createServer(async (req, res) => {
    const all = [];
    for await (const x of req) all.push(x);
    const r = await fn(new Request(`http://${req.headers.host}${req.url}`, { method: req.method, headers: req.headers, body: ["GET", "HEAD"].includes(req.method) ? undefined : Buffer.concat(all) }));
    res.writeHead(r.status, Object.fromEntries(r.headers));
    res.end(Buffer.from(await r.arrayBuffer()));
  }).listen(Number(process.env.TEST_PORT_AT || 0), "127.0.0.1", () => { process.env.TEST_PORT_AT = "0"; done(s.address().port); });
});

// Google: one real key and one that nobody knows. /note writes whatever note a test wants, /auth and /token are the way the app goes.
const pair = () => generateKeyPairSync("rsa", { modulusLength: 2048 });
const good = pair(), wrong = pair(), codes = new Map(), b64 = (x) => Buffer.from(JSON.stringify(x)).toString("base64url");
function note(more = {}, key = good, alg = "RS256") {
  const now = Math.floor(Date.now() / 1000), body = `${b64({ alg, kid: "K1", typ: "JWT" })}.${b64({ iss: "https://accounts.google.com", aud: "APP", iat: now, exp: now + 3600, ...more })}`;
  return `${body}.${alg === "none" ? "" : createSign("RSA-SHA256").update(body).sign(key.privateKey, "base64url")}`;
}
const google = await serve(async (r) => {
  const u = new URL(r.url), q = u.searchParams;
  if (u.pathname === "/certs") return Response.json({ keys: [{ ...good.publicKey.export({ format: "jwk" }), kid: "K1", alg: "RS256", use: "sig" }] });
  if (u.pathname === "/note") { const b = await r.json(); return new Response(note(b.note, b.wrong ? wrong : good, b.alg)); }
  if (u.pathname === "/auth") {
    const code = createHash("sha256").update(u.search).digest("hex"), to = new URL(q.get("redirect_uri"));
    codes.set(code, { nonce: q.get("nonce"), challenge: q.get("code_challenge"), sub: q.get("as") || "1001" });
    to.search = new URLSearchParams({ code, state: q.get("state") });
    return new Response(null, { status: 302, headers: { Location: String(to) } });
  }
  const f = new URLSearchParams(await r.text()), was = codes.get(f.get("code"));
  return was && createHash("sha256").update(f.get("code_verifier") || "").digest("base64url") === was.challenge ? Response.json({ access_token: "A", id_token: note({ sub: was.sub, nonce: was.nonce, aud: f.get("client_id") }) }) : Response.json({ error: "invalid_grant" }, { status: 400 });
});

Object.assign(process.env, { BOX_KEY: "k".repeat(40), GOOGLE_CLIENT_ID: "APP,OTHER", GOOGLE_KEYS: `http://127.0.0.1:${google}/certs`, DESK_KEY: "d".repeat(30) });
const db = new DatabaseSync(":memory:");
const { use } = await import(pathToFileURL(join(folder, "store.js")));
use(async (text, params) => db.prepare(text.replace(/\$(\d+)/g, "?$1")).all(...params));
const { people } = await import(pathToFileURL(join(folder, "people.js")));
const TYPES = { ".css": "text/css", ".ttf": "font/ttf", ".svg": "image/svg+xml", ".html": "text/html; charset=utf-8" };
const at = await serve(async (r) => {
  const path = new URL(r.url).pathname;
  if (path === "/dump") return Response.json(Object.fromEntries(["people", "doors", "reports", "banners", "lists"].map((t) => [t, db.prepare(`select * from ${t}`).all()])));       // only here: what is really in the database
  const file = path === "/rules" ? "/rules.html" : /^\/look\/[\w-]+\.\w+$/.test(path) ? path : null;
  return file ? new Response(await readFile(join(folder, file)), { headers: { "Content-Type": TYPES[extname(file)] } }) : people(r);
});
console.log(JSON.stringify({ at, google }));
