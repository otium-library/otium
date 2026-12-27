// Where the profiles are kept: a few small tables in a Postgres database (Neon). Everything that is asked of it stands in this file.
//
// The statements use only what every SQL database knows, so the tests run the very same ones on this PC, without internet (tests/people.mjs).
// `who` is not a name or an address: it is a code made from the number of a Google account and a secret, and cannot be turned back.
const TABLES = [
  `create table if not exists people (who text primary key, handle text unique, mode text not null, code text not null, parts text not null, name text not null, about text not null,
    data text not null, face text not null, stamp text not null, down integer not null, made bigint not null, at bigint not null)`,
  "create table if not exists doors (hash text primary key, who text not null, at bigint not null)",
  "create table if not exists reports (id text primary key, who text not null, reason text not null, words text not null, at bigint not null)",
  "create table if not exists banners (who text primary key, stamp text not null, picture text not null)",
  "create table if not exists lists (who text not null, what text not null, stamp text not null, n integer not null, first text not null, data text not null, primary key (who, what))",
  "create index if not exists doors_who on doors (who)",
  "create index if not exists reports_who on reports (who)",
];
const NEW = { handle: null, mode: "off", parts: "{}", name: "", about: "", data: "{}", face: "", stamp: "", down: 0 };
const COLUMNS = ["who", "handle", "mode", "code", "parts", "name", "about", "data", "face", "stamp", "down", "made", "at"];
const LIGHT = COLUMNS.filter((c) => c !== "face").join(", ");      // the picture is only read when it is asked for

let run = null, ready = null;
export const use = (fn) => { run = fn; ready = null; };             // the tests bring a database of their own

async function sql(text, params = []) {
  if (!run) {
    if (!process.env.DATABASE_URL) throw new Error("DATABASE_URL is missing");
    const { neon } = await import("@neondatabase/serverless"), ask = neon(process.env.DATABASE_URL);
    run = (t, p) => ask.query(t, p);
  }
  const tables = async () => { for (const t of TABLES) await run(t, []); };
  ready ||= tables().catch(tables);                                // two that start in the same second trip over each other once
  await ready.catch((e) => { ready = null; throw e; });
  return run(text, params);
}
const one = async (...a) => (await sql(...a))[0] || null;

export const byWho = (who) => one(`select ${LIGHT} from people where who = $1`, [who]);
export const byHandle = (handle) => one(`select ${LIGHT} from people where handle = $1`, [handle]);
export const face = async (who) => (await one("select face from people where who = $1", [who]))?.face || "";
/// The wide picture behind the name, when it is one of their own. A scene from a catalogue is only an address and stands in `data`.
export const bannerStamp = async (who) => (await one("select stamp from banners where who = $1", [who]))?.stamp || "";
export const banner = async (who) => (await one("select picture from banners where who = $1", [who]))?.picture || "";
export async function hang(who, picture, stamp) {
  if (!picture) await sql("delete from banners where who = $1", [who]);
  else await sql("insert into banners (who, stamp, picture) values ($1, $2, $3) on conflict (who) do update set stamp = excluded.stamp, picture = excluded.picture", [who, stamp, picture]);
}
/// The whole lists behind "See all", one for each kind and for each long part. `first` is what the page itself shows of it.
export const lists = (who) => sql("select what, stamp, n, first from lists where who = $1", [who]);
export const list = async (who, what) => JSON.parse((await one("select data from lists where who = $1 and what = $2", [who, what]))?.data || "[]");
export const drop = (who, what) => sql("delete from lists where who = $1 and what = $2", [who, what]);
export const keep = (who, what, stamp, all, first) => sql("insert into lists (who, what, stamp, n, first, data) values ($1, $2, $3, $4, $5, $6) on conflict (who, what) do update set stamp = excluded.stamp, n = excluded.n, first = excluded.first, data = excluded.data",
  [who, what, stamp, all.length, JSON.stringify(first), JSON.stringify(all)]);
export const join = (who, code, now) => sql(`insert into people (${COLUMNS.join(", ")}) values (${COLUMNS.map((_, i) => `$${i + 1}`).join(", ")}) on conflict (who) do nothing`,
  COLUMNS.map((c) => ({ ...NEW, who, code, made: now, at: now })[c]));

/// Only the named columns change. False: somebody else has this address.
export async function change(who, what) {
  const names = COLUMNS.filter((c) => c in what && c !== "who");
  if (what.handle && await one("select who from people where handle = $1 and who <> $2", [what.handle, who])) return false;
  try {
    await sql(`update people set ${names.map((c, i) => `${c} = $${i + 2}`).join(", ")} where who = $1`, [who, ...names.map((c) => what[c])]);
    return true;
  } catch (e) {
    if (what.handle && await one("select who from people where handle = $1 and who <> $2", [what.handle, who])) return false;       // two people asked for it in the same moment
    throw e;
  }
}
/// Everything about a person goes at once. Of a profile that was taken down only that fact stays, or it would be back a minute later.
export async function forget(who, down) {
  await sql("delete from doors where who = $1", [who]);
  await sql("delete from reports where who = $1", [who]);
  await sql("delete from banners where who = $1", [who]);
  await sql("delete from lists where who = $1", [who]);
  if (down) await change(who, { ...NEW, down: 1 });
  else await sql("delete from people where who = $1", [who]);
}

export const open = (hash, who, now) => sql("insert into doors (hash, who, at) values ($1, $2, $3)", [hash, who, now]);
export const behind = async (hash) => (await one("select who from doors where hash = $1", [hash]))?.who || null;
export const shut = (hash) => sql("delete from doors where hash = $1", [hash]);

/// By the beginning of the address, or of any word of the name.
export const search = (text) => sql(`select handle, name, about, stamp from people where mode = 'all' and down = 0 and (handle like $1 escape '!' or lower(name) like $1 escape '!' or lower(name) like $2 escape '!') order by handle limit 20`,
  ["", "% "].map((before) => before + text.toLowerCase().replace(/[!%_]/g, "!$&") + "%"));

export async function report(id, who, reason, words, now) {
  if (Number((await one("select count(*) as n from reports where who = $1", [who])).n) < 20) await sql("insert into reports (id, who, reason, words, at) values ($1, $2, $3, $4, $5)", [id, who, reason, words, now]);
}
export const reports = () => sql("select r.id, r.who, r.reason, r.words, r.at, p.handle, p.name, p.mode, p.code, p.down from reports r join people p on p.who = r.who order by r.at desc limit 200");
export const settle = (who) => sql("delete from reports where who = $1", [who]);
