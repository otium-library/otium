// The newest installer, for the buttons on /download: the name of the file has the version in it, so somebody has to know which one is the newest.
// Stable is where GitHub's own "latest" leads. The beta button takes whatever is newest, so after a finished version came out it gives that one.
// GitHub's API allows few questions an hour from Vercel's shared addresses, and its public pages do not count them; that is why it reads those.
const HOME = "https://github.com/otium-library/otium/releases";
const SITE = () => process.env.RELEASES_SITE || HOME;
const TAG = /\/releases\/tag\/v(\d+\.\d+\.\d+(?:-beta\.\d+)?)(?=["<\s]|$)/g;

const go = (to, keep) => new Response(null, { status: 302, headers: { Location: to, "Cache-Control": keep ? "public, max-age=0, s-maxage=300" : "no-store", "Referrer-Policy": "no-referrer" } });
const order = (v) => { const [, a, b, c, n] = v.match(/^(\d+)\.(\d+)\.(\d+)(?:-beta\.(\d+))?$/); return [+a, +b, +c, n ? +n : Infinity]; };       // 3.7.0 comes after each of its betas
const newer = (x, y) => { const a = order(x), b = order(y), i = a.findIndex((n, k) => n !== b[k]); return i < 0 ? 0 : b[i] - a[i]; };
const found = (text) => [...(text || "").matchAll(TAG)].map((m) => m[1]);

async function newest(beta) {
  const r = await fetch(SITE() + (beta ? ".atom" : "/latest"), { redirect: beta ? "follow" : "manual", signal: AbortSignal.timeout(8000) });
  if (beta && !r.ok) throw new Error(`GitHub answered ${r.status}`);
  return found(beta ? await r.text() : r.headers.get("location")).sort(newer)[0];
}

export async function get(request) {
  const beta = new URL(request.url).searchParams.get("what") === "beta";
  const v = await newest(beta).catch(() => null);
  return v ? go(`${HOME}/download/v${v}/Otium-Setup-${v}.exe`, true) : go(HOME + (beta ? "" : "/latest"), false);       // better GitHub's page than nothing
}
