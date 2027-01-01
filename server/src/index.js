//Please do not reupload without explicit permission

const VERSION = 15;
const MAX = 32000000; // same limit in the tablets, change both
const PART = 1000000
const PIECE = 1500000;
const FILE = /^\/mods\/([0-9a-f]{64})$/;
const GUESTS = 500;
const SKEW = 600;

const KEEP = 150;
const PERDAY = 8000;
const LONG = 300;
const today = () => Math.floor((Date.now() / 3600000 - 15) / 24);
const clean = (t, max) => [...String(t ?? "").normalize("NFC").replace(/\p{Cf}/gu, "").replace(/[\p{Cc}\p{Zl}\p{Zp}\p{Co}\p{Cs}]/gu, " ").replace(/\s+/g, " ").trim()].slice(0, max).join("");

const SAME = { "0": "o", "1": "i", "3": "e", "4": "a", "5": "s", "7": "t", "8": "b", "@": "a", "$": "s", "\u20ac": "e",
  "\u0430": "a", "\u0435": "e", "\u043e": "o", "\u0440": "p", "\u0441": "c", "\u0445": "x", "\u0443": "y", "\u0456": "i", "\u0131": "i" };
const LETTER = /[\p{L}\p{N}\p{M}]/u;
const NOSPACES = /[\u0e00-\u0eff\u1100-\u11ff\u2e80-\ud7ff\uf900-\ufaff]/;

function fold(text) {
  const from = [...text]; let k = ""; const at = [];
  from.forEach((ch, i) => {
    let c = ch.normalize("NFKD").replace(/[\u0300-\u036f]/g, "").normalize("NFC").toLowerCase();
    if ((c === "!" || c === "|") && LETTER.test(from[i - 1] ?? "") && LETTER.test(from[i + 1] ?? "")) c = "i";
    for (let x of c) {
      x = SAME[x] ?? x;
      if (!LETTER.test(x)) { if (!k || k.endsWith(" ")) continue; x = " "; }
      k += x; for (let n = 0; n < x.length; n++) at.push(i);
    }
  });
  return { k, at };
}
function join({ k, at }) {
  let o = ""; const a = [];
  for (let i = 0; i < k.length; i++) {
    const lone = (j) => j >= 0 && j < k.length && k[j] !== " " && (j === 0 || k[j - 1] === " ") && (j === k.length - 1 || k[j + 1] === " ");
    if (k[i] === " " && lone(i - 1) && lone(i + 1)) continue;
    o += k[i]; a.push(at[i]);
  }
  return { k: o, at: a };
}
function rule(word) {
  const head = word.startsWith("*"), tail = word.endsWith("*"); const w = fold(word.replaceAll("*", "")).k.trim();
  if (!w) return null;
  let re = ""; const c = [...w];
  for (let i = 0; i < c.length;) { let n = 1; while (c[i + n] === c[i]) n++; re += c[i] === " " ? " +" : `${c[i]}{${n},}`; i += n; }
  const any = NOSPACES.test(word);
  return new RegExp((head || any ? "" : "(?<![\\p{L}\\p{N}])") + re + (tail || any ? "" : "(?![\\p{L}\\p{N}])"), "gu");
}
const rulesFor = (list) => list.map(rule).filter(Boolean);
function hits(text, regs) {
  const bad = new Set(); if (!regs.length) return bad; const a = fold(text);
  for (const v of [a, join(a)]) for (const re of regs) for (const m of v.k.matchAll(re)) for (let j = v.at[m.index]; j <= v.at[m.index + m[0].length - 1]; j++) bad.add(j);
  return bad;
}
const stars = (text, bad) => bad.size ? [...text].map((c, i) => (bad.has(i) && c !== " " ? "*" : c)).join("") : text;
const LINK = /https?:\/\/|www\.|[\p{L}\p{N}-]\.(com|net|org|gg|io|co|me|tv|xyz|info|app|dev|link|ly|ru|de|fr|jp|uk|eu|cn|kr|shop|site|online|club|live)(?![\p{L}\p{N}])/iu;

const words = (l) => (Array.isArray(l) ? [...new Set(l.map((w) => clean(w, 40)).filter(Boolean))].slice(0, 300) : []);
const num = (n, max) => Math.min(max, Math.max(0, Math.floor(Number(n)) || 0));
const tidy = (r) => ({ hide: words(r?.hide), stop: words(r?.stop), links: !!r?.links, caps: !!r?.caps, repeat: !!r?.repeat, shut: !!r?.shut, slow: num(r?.slow, 600), strikes: num(r?.strikes, 20) });
const ready = (r) => ({ ...r, h: rulesFor(r.hide), s: rulesFor(r.stop) });
function judge(text, r) {
  if (hits(text, r.s).size) return { no: "That is not allowed here.", strike: 1 };
  if (r.links && LINK.test(text)) return { no: "Links are not allowed here.", strike: 1 };
  if (r.caps) { const up = text.match(/\p{Lu}/gu)?.length ?? 0, low = text.match(/\p{Ll}/gu)?.length ?? 0; if (up >= 8 && up > low * 2) text = text[0] + text.slice(1).toLowerCase(); }
  return { text: stars(text, hits(text, r.h)) };
}

const say = (status, text) => new Response(text, { status, headers: { "content-type": "text/plain; charset=utf-8", "cache-control": "no-store" } });
const bytes = (b64) => Uint8Array.from(atob(b64), (c) => c.charCodeAt(0));
const hash = async (t) => hex(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(t)));
const hex = (buf) => [...new Uint8Array(buf)].map((b) => b.toString(16).padStart(2, "0")).join("");

export default {
  async fetch(request, env) {
    const path = new URL(request.url).pathname.replace(/\/+$/, "") || "/";
    if (!["/", "/venue", "/live", "/mods"].includes(path) && !FILE.test(path)) return say(404, "Nothing here.");
    return env.VENUE.get(env.VENUE.idFromName("venue")).fetch(request);
  },
};

export class Venue {
  constructor(ctx, env) {
    this.ctx = ctx; this.env = env; this.sql = ctx.storage.sql;
    this.sql.exec("CREATE TABLE IF NOT EXISTS info (k TEXT PRIMARY KEY, v TEXT)");
    this.sql.exec("CREATE TABLE IF NOT EXISTS part (stamp INTEGER, n INTEGER, data BLOB, PRIMARY KEY (stamp, n))");
    this.sql.exec("CREATE TABLE IF NOT EXISTS chat (i INTEGER PRIMARY KEY, who TEXT, own INTEGER, t INTEGER, name TEXT, world TEXT, text TEXT)");
    this.sql.exec("CREATE TABLE IF NOT EXISTS muted (who TEXT PRIMARY KEY, name TEXT)");
    this.sql.exec("CREATE TABLE IF NOT EXISTS strike (who TEXT PRIMARY KEY, n INTEGER)");
    try { this.sql.exec("ALTER TABLE chat ADD COLUMN badge TEXT") } catch { }
    this.sql.exec("CREATE TABLE IF NOT EXISTS staff (id TEXT PRIMARY KEY, name TEXT, world TEXT, label TEXT)");
    this.sql.exec("CREATE TABLE IF NOT EXISTS file (hash TEXT PRIMARY KEY, parts INTEGER, size INTEGER, done INTEGER)");
    this.sql.exec("CREATE TABLE IF NOT EXISTS piece (hash TEXT, n INTEGER, data BLOB, PRIMARY KEY (hash, n))");
    this.speed = new Map();
    ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair("ping", "pong"));
  }

  get(k) { return this.sql.exec("SELECT v FROM info WHERE k = ?", k).toArray()[0]?.v; }
  set(k, v) { this.sql.exec("INSERT OR REPLACE INTO info VALUES (?, ?)", k, String(v)); }
  stamp() { return Number(this.get("stamp") ?? 0); }
  owner() { return (this.env.OWNER ?? "").trim(); }

  async fetch(request) {
    const path = new URL(request.url).pathname.replace(/\/+$/, "") || "/";
    if (path === "/live") return this.live(request);
    if (path === "/venue" && request.method === "GET") return this.read();
    if (path === "/venue" && request.method === "PUT") return this.publish(request);
    if (path === "/" && request.method === "GET") return Response.json({ venueTablet: 1, version: VERSION, owner: this.owner(), stamp: this.stamp() }, { headers: { "cache-control": "no-store" } });
    const file = path.match(FILE)?.[1];
    if (file && request.method === "GET") return this.lend(file);
    if (file && request.method === "PUT") return this.piece(request, file);
    if (path === "/mods" && request.method === "POST") return this.mods(request);
    return say(405, "Not like that.");
  }

  read() {
    const stamp = this.stamp(); if (!stamp) return say(404, "Nothing has been published yet.");
    const parts = this.sql.exec("SELECT data FROM part WHERE stamp = ? ORDER BY n", stamp).toArray().map((r) => new Uint8Array(r.data));
    return new Response(new Blob(parts), { headers: { "content-type": "text/plain", "x-stamp": String(stamp), "cache-control": "no-store" } });
  }

  async signed(request, what) {
    if (!this.owner()) return say(500, "The OWNER setting of this server is empty.");
    const h = (n) => request.headers.get(n) ?? ""; const time = Number(h("x-time")), hash = h("x-hash");
    if (!Number.isSafeInteger(time) || !/^[0-9a-f]{64}$/.test(hash)) return say(400, "The request is incomplete.");
    if (Math.abs(Date.now() / 1000 - time) > SKEW) return say(400, "The clock of this PC is wrong.");
    try {
      const key = await crypto.subtle.importKey("spki", bytes(this.owner()), { name: "ECDSA", namedCurve: "P-256" }, false, ["verify"]);
      if (await crypto.subtle.verify({ name: "ECDSA", hash: "SHA-256" }, key, bytes(h("x-sign")), new TextEncoder().encode(`${what}|${time}|${hash}`))) return null;
    } catch { }
    return say(403, "Only the owner of this venue can do that.");
  }
  async body(request, max) {
    if (!(Number(request.headers.get("content-length")) <= max)) return null;
    const b = new Uint8Array(await request.arrayBuffer());
    return b.length <= max && hex(await crypto.subtle.digest("SHA-256", b)) === request.headers.get("x-hash") ? b : null;
  }

  async piece(request, file) {
    const h = (n) => Number(request.headers.get(n)); const n = h("x-part"), parts = h("x-parts"), size = h("x-size");
    if (![n, parts, size].every(Number.isSafeInteger) || n < 0 || n >= parts || parts > 400 || size < 1 || size > parts * PIECE) return say(400, "The request is incomplete.");
    const no = await this.signed(request, `piece|${file}|${n}|${parts}|${size}`); if (no) return no;
    const b = await this.body(request, PIECE); if (!b?.length) return say(400, "The file arrived damaged.");
    try {
      const done = this.ctx.storage.transactionSync(() => {
        const old = this.sql.exec("SELECT * FROM file WHERE hash = ?", file).toArray()[0];
        if (old?.done) return 1;
        if (old && (old.parts !== parts || old.size !== size)) this.sql.exec("DELETE FROM piece WHERE hash = ?", file);
        this.sql.exec("INSERT OR REPLACE INTO file VALUES (?, ?, ?, 0)", file, parts, size);
        this.sql.exec("INSERT OR REPLACE INTO piece VALUES (?, ?, ?)", file, n, b.buffer);
        const got = this.sql.exec("SELECT COUNT(*) AS c, SUM(LENGTH(data)) AS s FROM piece WHERE hash = ?", file).one();
        if (got.c < parts) return 0;
        if (got.s !== size) { this.sql.exec("DELETE FROM piece WHERE hash = ?", file); throw new Error("size"); }
        this.sql.exec("UPDATE file SET done = 1 WHERE hash = ?", file); return 1;
      });
      return Response.json({ done });
    } catch (e) {
      return /full|SQLITE_FULL|storage limit|exceed/i.test(String(e)) ? say(507, "The server is out of space. Lower the limit, or use a paid Cloudflare plan.") : say(400, "The file arrived damaged.");
    }
  }

  async mods(request) {
    const no = await this.signed(request, "mods"); if (no) return no;
    let m; try { m = JSON.parse(new TextDecoder().decode(await this.body(request, 2000000))); } catch { return say(400, "The request is incomplete."); }
    const list = (l) => (Array.isArray(l) ? l.filter((x) => /^[0-9a-f]{64}$/.test(x)).slice(0, 20000) : null);
    const here = new Set(this.sql.exec("SELECT hash FROM file WHERE done = 1").toArray().map((x) => x.hash));
    const keep = list(m?.keep);
    if (keep) {
      const k = new Set(keep);
      for (const { hash } of this.sql.exec("SELECT hash FROM file").toArray()) if (!k.has(hash)) { this.sql.exec("DELETE FROM piece WHERE hash = ?", hash); this.sql.exec("DELETE FROM file WHERE hash = ?", hash); here.delete(hash); }
    }
    return Response.json({ has: (list(m?.has) ?? []).filter((x) => here.has(x)), used: this.sql.exec("SELECT COALESCE(SUM(size), 0) AS s FROM file").one().s });
  }

  lend(file) {
    const f = this.sql.exec("SELECT * FROM file WHERE hash = ? AND done = 1", file).toArray()[0]; if (!f) return say(404, "That file is not here.");
    let n = 0; const sql = this.sql;
    const stream = new ReadableStream({
      pull(c) {
        const p = n < f.parts ? sql.exec("SELECT data FROM piece WHERE hash = ? AND n = ?", file, n++).toArray()[0] : null;
        if (p) c.enqueue(new Uint8Array(p.data)); else if (n < f.parts) c.error(new Error("gone")); else c.close();
      },
    });
    return new Response(stream, { headers: { "content-type": "application/octet-stream", "x-size": String(f.size), "cache-control": "public, max-age=31536000, immutable" } });
  }

  async live(request) {
    if (request.headers.get("upgrade")?.toLowerCase() !== "websocket") return say(426, "This address is for tablets.");
    if (this.ctx.getWebSockets().length >= GUESTS) return say(503, "The venue is full.");
    const v2 = new URL(request.url).searchParams.get("v") === "2";
    let me = {};
    if (v2) { this.reset(); me = { chat: 1, who: await this.who(request), nonce: crypto.randomUUID() }; }
    const [client, server] = Object.values(new WebSocketPair());
    this.ctx.acceptWebSocket(server); server.serializeAttachment(me);
    server.send(v2 ? JSON.stringify({ hi: me.nonce, version: VERSION, stamp: this.stamp(), chat: this.lines() }) : String(this.stamp()));
    return new Response(null, { status: 101, webSocket: client });
  }

  async who(request) {
    let ip = request.headers.get("cf-connecting-ip") ?? "?";
    if (ip.includes(":")) ip = ip.split(":").slice(0, 4).join(":");
    const h = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(this.get("salt") + ip));
    return hex(h).slice(0, 10);
  }

  reset() {
    if (this.get("day") === String(today())) return;
    for (const t of ["chat", "muted", "strike"]) this.sql.exec("DELETE FROM " + t);
    this.set("day", today()); this.set("salt", crypto.randomUUID()); this.set("count", 0);
    this.ctx.storage.setAlarm((today() + 1) * 86400000 + 15 * 3600000 + 1000);
    this.all({ wipe: 1 }); this.staff();
  }
  alarm() {
    if (this.sql.exec("SELECT 1 FROM chat LIMIT 1").toArray().length) this.reset();
    else for (const t of ["muted", "strike"]) this.sql.exec("DELETE FROM " + t);
  }

  rules() {
    if (!this.r) { let r = {}; try { r = JSON.parse(this.get("rules") ?? "{}") } catch {} this.r = ready(tidy(r)); }
    return this.r;
  }
  staff(ws) {
    const { h, s, ...rules } = this.rules(); const text = JSON.stringify({ mod: { ...rules, muted: this.sql.exec("SELECT who, name FROM muted ORDER BY name").toArray(), staff: this.sql.exec("SELECT * FROM staff ORDER BY name").toArray() } });
    for (const w of ws ? [ws] : this.ctx.getWebSockets()) if (w.deserializeAttachment()?.own) try { w.send(text) } catch { }
  }
  mute(who, name) {
    this.sql.exec("INSERT OR REPLACE INTO muted VALUES (?, ?)", who, name); this.sql.exec("DELETE FROM chat WHERE who = ? AND own = 0", who);
    this.all({ mute: who }); this.staff();
  }

  lines() { return this.sql.exec("SELECT * FROM chat ORDER BY i").toArray(); }
  all(msg) {
    const text = JSON.stringify(msg);
    for (const s of this.ctx.getWebSockets()) if (s.deserializeAttachment()?.chat) try { s.send(text) } catch { }
  }

  async webSocketMessage(ws, raw) {
    const me = ws.deserializeAttachment();
    if (!me?.chat || typeof raw !== "string" || raw.length > (me.own ? 60000 : 4000)) return;
    const now = Date.now();
    if (!me.own) {
      let [left, last] = this.speed.get(me.who) ?? [5, now];
      left = Math.min(5, left + (now - last) / 2000);
      this.speed.set(me.who, [left < 1 ? left : left - 1, now]); if (this.speed.size > 2000) this.speed.clear();
      if (left < 1) return ws.send(JSON.stringify({ err: "Slow down a little." }));
    }
    let m; try { m = JSON.parse(raw) } catch { return }
    if (!m || typeof m !== "object") return;
    this.reset();

    if (typeof m.own === "string") {
      let good = false;
      try {
        const key = await crypto.subtle.importKey("spki", bytes(this.owner()), { name: "ECDSA", namedCurve: "P-256" }, false, ["verify"]);
        good = await crypto.subtle.verify({ name: "ECDSA", hash: "SHA-256" }, key, bytes(m.own), new TextEncoder().encode("chat|" + me.nonce));
      } catch { }
      if (good) { me.own = 1; ws.serializeAttachment(me); ws.send(JSON.stringify({ own: 1 })); this.staff(ws); }
      return;
    }
    if (typeof m.badge === "string") {
      const id = await hash(m.badge); const b = this.sql.exec("SELECT * FROM staff WHERE id = ?", id).toArray()[0];
      me.staff = b ? id : ""; ws.serializeAttachment(me); return ws.send(JSON.stringify(b ? { staff: b.label } : { nobadge: 1 }));
    }
    if (typeof m.say === "string") {
      let text = clean(m.say, LONG), name = clean(m.name, 32); const world = clean(m.world, 24);
      if (!text || !name) return;
      const crew = me.staff && !me.own ? this.sql.exec("SELECT label FROM staff WHERE id = ? AND name = ? AND world = ?", me.staff, name, world).toArray()[0] : null;
      if (!me.own) {
        const no = (err) => ws.send(JSON.stringify({ err })); const r = this.rules();
        if (this.sql.exec("SELECT 1 FROM muted WHERE who = ?", me.who).toArray().length) return no("You are muted until the chat resets.");
        if (r.shut && !crew) return no("Only staff can write right now.");
        const v = judge(text, r);
        if (v.no) {
          if (!r.strikes) return no(v.no);
          const n = this.sql.exec("INSERT INTO strike VALUES (?, 1) ON CONFLICT (who) DO UPDATE SET n = n + 1 RETURNING n", me.who).one().n;
          if (n < r.strikes) return no(`${v.no} (${n}/${r.strikes})`);
          this.mute(me.who, name); return no("You are muted until the chat resets.");
        }
        text = v.text; name = stars(name, hits(name, [...r.h, ...r.s]));
        const last = this.sql.exec("SELECT t, text FROM chat WHERE who = ? AND own = 0 ORDER BY i DESC LIMIT 1", me.who).toArray()[0];
        if (last && r.slow && now - last.t < r.slow * 1000) return no(`Slow mode. Wait ${Math.ceil(r.slow - (now - last.t) / 1000)} more seconds.`);
        if (last && r.repeat && now - last.t < 120000 && fold(last.text).k.trim() === fold(text).k.trim()) return no("You just said that.");
      }
      const count = Number(this.get("count") ?? 0) + 1;
      if (count > PERDAY) return ws.send(JSON.stringify({ err: "The chat is full for today." }));
      this.set("count", count);
      const line = this.sql.exec("INSERT INTO chat (i, who, own, t, name, world, text, badge) VALUES (?, ?, ?, ?, ?, ?, ?, ?) RETURNING *", today() * 100000 + count, me.who, me.own ? 1 : 0, now, name, world, text, crew?.label ?? null).one();
      me.said = [...(me.said ?? []), line.i].slice(-20); ws.serializeAttachment(me);
      if (count > KEEP) this.sql.exec("DELETE FROM chat WHERE i <= ?", line.i - KEEP);
      return this.all({ msg: line });
    }
    if (!me.own) return;
    if (Number.isSafeInteger(m.del)) { this.sql.exec("DELETE FROM chat WHERE i = ?", m.del); this.all({ del: m.del }); }
    else if (typeof m.mute === "string") {
      const who = m.mute.slice(0, 10); this.mute(who, this.sql.exec("SELECT name FROM chat WHERE who = ? AND own = 0 ORDER BY i DESC LIMIT 1", who).toArray()[0]?.name ?? "?");
    }
    else if (Number.isSafeInteger(m.crew)) {
      const label = clean(m.label, 16) || "Staff"; const l = this.sql.exec("SELECT name, world FROM chat WHERE i = ? AND own = 0", m.crew).toArray()[0];
      const to = this.ctx.getWebSockets().find((w) => w.deserializeAttachment()?.said?.includes(m.crew));
      if (!l || !to) return ws.send(JSON.stringify({ err: "They have to be here. Try a newer message." }));
      const token = crypto.randomUUID() + crypto.randomUUID(), id = await hash(token);
      this.sql.exec("DELETE FROM staff WHERE name = ? AND world = ?", l.name, l.world); this.sql.exec("INSERT INTO staff VALUES (?, ?, ?, ?)", id, l.name, l.world, label);
      const a = to.deserializeAttachment(); a.staff = id; to.serializeAttachment(a); to.send(JSON.stringify({ grant: token, staff: label }));
      this.staff();
    }
    else if (typeof m.fire === "string") { this.sql.exec("DELETE FROM staff WHERE id = ?", m.fire); this.staff(); }
    else if (typeof m.unmute === "string") { for (const t of ["muted", "strike"]) this.sql.exec(`DELETE FROM ${t} WHERE who = ?`, m.unmute); this.staff(); }
    else if (m.rules) {
      this.r = null; this.set("rules", JSON.stringify(tidy(m.rules))); const r = this.rules();
      for (const l of this.lines()) {
        if (l.own) continue; const v = judge(l.text, { ...r, links: false, caps: false });
        if (v.no) this.sql.exec("DELETE FROM chat WHERE i = ?", l.i); else if (v.text !== l.text) this.sql.exec("UPDATE chat SET text = ? WHERE i = ?", v.text, l.i);
      }
      this.all({ chat: this.lines() }); this.staff();
    }
    else if (typeof m.try === "string") { const v = judge(clean(m.try, LONG), ready(tidy(m.with))); ws.send(JSON.stringify({ tried: v.no ? "Not sent: " + v.no : v.text })); }
    else if (m.wipe) { this.sql.exec("DELETE FROM chat"); this.all({ wipe: 1 }); }
  }

  async publish(request) {
    if (!this.owner()) return say(500, "The OWNER setting of this server is empty.");
    const h = (n) => request.headers.get(n) ?? ""; const stamp = Number(h("x-stamp")), base = Number(h("x-base")), time = Number(h("x-time")), hash = h("x-hash"), size = Number(h("content-length"));
    if (![stamp, base, time].every(Number.isSafeInteger) || stamp <= 0 || !/^[0-9a-f]{64}$/.test(hash)) return say(400, "The request is incomplete.");
    if (Math.abs(Date.now() / 1000 - time) > SKEW) return say(400, "The clock of this PC is wrong.");
    if (!(size > 0 && size <= MAX)) return say(413, "The venue is too large.");
    let good = false;
    try {
      const key = await crypto.subtle.importKey("spki", bytes(this.owner()), { name: "ECDSA", namedCurve: "P-256" }, false, ["verify"]);
      good = await crypto.subtle.verify({ name: "ECDSA", hash: "SHA-256" }, key, bytes(h("x-sign")), new TextEncoder().encode(`publish|${stamp}|${base}|${time}|${hash}`));
    } catch { }
    if (!good) return say(403, "Only the owner of this venue can publish here.");

    const body = new Uint8Array(await request.arrayBuffer());
    if (body.length > MAX || hex(await crypto.subtle.digest("SHA-256", body)) !== hash) return say(400, "The file arrived damaged.");
    const now = this.stamp();
    if (now !== base) return new Response("Somebody else has published in the meantime.", { status: 409, headers: { "x-stamp": String(now) } });
    if (stamp <= now) return say(400, "This version is older than the published one.");
    this.ctx.storage.transactionSync(() => {
      this.sql.exec("DELETE FROM part");
      for (let i = 0, n = 0; i < body.length; i += PART, n++) this.sql.exec("INSERT INTO part VALUES (?, ?, ?)", stamp, n, body.slice(i, i + PART).buffer);
      this.set("stamp", stamp);
    });
    let told = 0;
    for (const s of this.ctx.getWebSockets()) {
      const a = s.deserializeAttachment();
      try { s.send(a?.chat ? JSON.stringify({ stamp }) : String(stamp)); if (!a?.own) told++ } catch { }
    }
    return Response.json({ stamp, told });
  }

  webSocketClose(ws) { try { ws.close(); } catch { } }
  webSocketError() {}
}
