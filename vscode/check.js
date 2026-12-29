// Looks at a home page the way a stranger, a chat app and a search engine get it.
// It only reads (GET): the page, its share picture and its own links. The same rules as check_page.py.
'use strict';
const AGENT = 'Mozilla/5.0 (compatible; launch-readiness/1.0; +https://github.com/LaunchYay/launch-readiness)';
const UNFINISHED = /lorem ipsum|your (?:company|product|tagline) here|john doe|jane doe|acme inc|\bTODO\b|\bFIXME\b/gi;

async function get(url, limit = 3000000) {
  try {
    const r = await fetch(url, { headers: { 'User-Agent': AGENT, Accept: '*/*' }, signal: AbortSignal.timeout(15000) });
    const parts = [];
    let size = 0;
    if (r.body && r.ok) {
      for await (const part of r.body) { parts.push(part); size += part.length; if (size >= limit) break; }
    }
    return { status: r.status, final: r.url || String(url), headers: r.headers, body: Buffer.concat(parts) };
  } catch (error) {
    return { status: 0, final: String(url), headers: new Headers(), body: Buffer.alloc(0), why: String((error.cause && error.cause.message) || error.message) };
  }
}

const ENTITY = { amp: '&', lt: '<', gt: '>', quot: '"', apos: "'", nbsp: ' ', middot: '·', ndash: '–', mdash: '—', copy: '©', rsquo: '’', lsquo: '‘', ldquo: '“', rdquo: '”', hellip: '…', euro: '€', pound: '£' };
const plain = (s) => s.replace(/&(#x[0-9a-f]+|#\d+|[a-z]+);/gi, (all, e) => {
  const n = e[0] !== '#' ? NaN : e[1].toLowerCase() === 'x' ? parseInt(e.slice(2), 16) : parseInt(e.slice(1), 10);
  return n > 0 && n <= 0x10ffff ? String.fromCodePoint(n) : ENTITY[e.toLowerCase()] || all;
});

function read(html) {
  const p = { meta: {}, rel: {}, links: [], h1: 0, lang: '', title: '' };
  html = html.replace(/<!--[\s\S]*?-->/g, ' ');
  const head = html.replace(/<svg\b[\s\S]*?<\/svg>/gi, ' ');
  const t = /<title\b[^>]*>([\s\S]*?)<\/title>/i.exec(head);
  p.title = t ? plain(t[1]).replace(/\s+/g, ' ').trim() : '';
  const bare = html.replace(/<(script|style|noscript|template|svg)\b[^>]*>[\s\S]*?<\/\1\s*>/gi, ' ');
  const attributes = (s) => {
    const a = {};
    for (const m of s.matchAll(/([^\s=\/>"']+)(?:\s*=\s*(?:"([^"]*)"|'([^']*)'|([^\s>]+)))?/g)) a[m[1].toLowerCase()] = plain(m[2] ?? m[3] ?? m[4] ?? '');
    return a;
  };
  for (const m of bare.matchAll(/<(html|meta|link|a|h1)\b((?:"[^"]*"|'[^']*'|[^>"'])*)>/gi)) {
    const a = attributes(m[2]);
    const tag = m[1].toLowerCase();
    if (tag === 'html') p.lang = a.lang || '';
    else if (tag === 'h1') p.h1++;
    else if (tag === 'a') { if ('href' in a) p.links.push(a.href.trim()); }
    else if (tag === 'meta') { const n = (a.property || a.name || '').toLowerCase(); if (n && !(n in p.meta)) p.meta[n] = (a.content || '').trim(); }
    else for (const r of (a.rel || '').toLowerCase().split(/\s+/)) if (r && !(r in p.rel)) p.rel[r] = a.href || '';
  }
  p.text = plain(bare.replace(/<title\b[^>]*>[\s\S]*?<\/title>/i, ' ').replace(/<(?:"[^"]*"|'[^']*'|[^>"'])*>/g, ' ')).replace(/\s+/g, ' ').trim();
  return p;
}

/** Width and height of a PNG, GIF, JPEG or WebP, or undefined. */
function size(b) {
  try {
    if (b.subarray(0, 8).equals(Buffer.from('\x89PNG\r\n\x1a\n', 'latin1'))) return [b.readUInt32BE(16), b.readUInt32BE(20)];
    if (b.toString('latin1', 0, 3) === 'GIF') return [b.readUInt16LE(6), b.readUInt16LE(8)];
    if (b.toString('latin1', 0, 4) === 'RIFF' && b.toString('latin1', 8, 12) === 'WEBP') {
      const kind = b.toString('latin1', 12, 16);
      if (kind === 'VP8X') return [1 + b.readUIntLE(24, 3), 1 + b.readUIntLE(27, 3)];
      if (kind === 'VP8L') { const n = b.readUInt32LE(21); return [(n & 0x3fff) + 1, ((n >>> 14) & 0x3fff) + 1]; }
      if (kind === 'VP8 ') return [b.readUInt16LE(26) & 0x3fff, b.readUInt16LE(28) & 0x3fff];
    }
    if (b[0] === 0xff && b[1] === 0xd8) {
      let i = 2;
      while (i + 9 < b.length) {
        const m = b[i + 1];
        if (b[i] !== 0xff || m === 0xff) i++;
        else if (m >= 0xc0 && m <= 0xcf && m !== 0xc4 && m !== 0xc8 && m !== 0xcc) return [b.readUInt16BE(i + 7), b.readUInt16BE(i + 5)];
        else if ((m >= 0xd0 && m <= 0xd9) || m === 1) i += 2;
        else i += 2 + b.readUInt16BE(i + 2);
      }
    }
  } catch { /* too short */ }
  return undefined;
}

/** All findings for one page: { url, read, results: [{ level: mend | look | ok, check, found }] } */
async function look(address, most = 25) {
  const url = /^https?:\/\//i.test(address) ? address : (/^(localhost|127\.|\[::1\])/i.test(address) ? 'http://' : 'https://') + address;
  const results = [];
  const say = (level, check, found) => results.push({ level, check, found });
  const start = Date.now();
  const page = await get(url);
  if (page.status !== 200) {
    say('mend', 'page opens', page.status ? `status ${page.status}` : `no answer (${page.why})`);
    return { url, read: false, results };
  }
  const final = page.final;
  say('ok', 'page opens', `${final} in ${((Date.now() - start) / 1000).toFixed(1)} s, ${Math.floor(page.body.length / 1024)} KB of HTML`);
  let html;
  try { html = new TextDecoder((/charset=["']?([^\s;"']+)/i.exec(page.headers.get('content-type') || '') || [])[1] || 'utf-8').decode(page.body); } catch { html = page.body.toString('utf8'); }
  const p = read(html);
  const m = p.meta;
  const host = new URL(final).host;
  const local = /^(localhost|127\.|0\.0\.0\.0|\[::1\])/.test(host);

  // what a search engine and a chat app show
  if (!p.title) say('mend', 'title', 'none');
  else if (/^(vite|create next app|react app|home|untitled|document|index)\b/i.test(p.title)) say('mend', 'title', `still a default: '${p.title}'`);
  else say(p.title.length <= 65 ? 'ok' : 'look', 'title', `${p.title.length} characters: '${p.title}'`);
  const d = m.description || '';
  if (!d) say('mend', 'description', 'no meta description');
  else say(d.length >= 50 && d.length <= 170 ? 'ok' : 'look', 'description', `${d.length} characters: '${d}'`);
  const pic = m['og:image'] || m['og:image:url'] || m['twitter:image'];
  if (!pic) say('mend', 'share picture', 'no og:image, so a shared link shows no picture');
  else {
    if (!/^[a-z][a-z0-9+.-]*:/i.test(pic)) say('mend', 'share picture address', `og:image has to be a whole address, not '${pic}'`);
    const r = await get(new URL(pic, final));
    const wh = size(r.body);
    if (r.status !== 200) say('mend', 'share picture', `${pic} answers ${r.status || 'nothing'}`);
    else if (!wh) say('look', 'share picture', `${pic} opens, but isn't a PNG, JPEG, GIF or WebP that could be measured`);
    else if (wh[0] < 600 || wh[0] / wh[1] < 1.7 || wh[0] / wh[1] > 2.1) say('look', 'share picture', `${wh[0]}x${wh[1]}; 1200x630 is shown large and uncut in most places`);
    else say('ok', 'share picture', `${wh[0]}x${wh[1]}, ${Math.floor(r.body.length / 1024)} KB`);
    if (m['twitter:card'] !== 'summary_large_image') say('look', 'card on X', 'without twitter:card=summary_large_image the picture is shown small');
  }

  // can it be found
  const hidden = `${m.robots || ''} ${page.headers.get('x-robots-tag') || ''}`.toLowerCase().includes('noindex');
  say(hidden ? 'mend' : 'ok', 'open to search engines', hidden ? 'noindex is set' : 'no noindex');
  const canon = p.rel.canonical;
  if (canon && !local && new URL(canon, final).host !== host) say('mend', 'canonical', `points to another host: ${canon}`);
  else if (canon && /localhost|127\.0\.0\.1|\.vercel\.app|\.netlify\.app|\.pages\.dev/.test(canon)) say('mend', 'canonical', `points to a test address: ${canon}`);

  // what a visitor meets
  const n = p.text ? p.text.split(' ').length : 0;
  say(n < 40 ? 'mend' : 'ok', 'text without scripts', `${n} word${n === 1 ? '' : 's'} in the HTML that the server sends` + (n < 40 ? ': if a script draws the rest, many readers never see it' : ''));
  say(p.h1 === 1 ? 'ok' : 'look', 'main heading', `${p.h1} h1`);
  if (!('viewport' in m)) say('mend', 'phone', 'no viewport, so a phone shows the wide page made small');
  if (!p.lang) say('look', 'language', 'no lang on <html>');
  if (!('icon' in p.rel) && (await get(new URL('/favicon.ico', final), 1)).status !== 200) say('look', 'icon', 'no icon for the browser tab');
  const left = [...new Set(p.text.match(UNFINISHED) || [])].sort();
  if (left.length) say('mend', 'left over from a template', left.join(', '));
  const empty = p.links.filter((h) => h === '' || h === '#' || /^javascript:/i.test(h));
  if (empty.length) say('look', 'links to nowhere', `${empty.length} links have no address (fine if a script handles them)`);
  for (const [word, name] of [['pric', 'price'], ['privacy', 'privacy'], ['terms', 'terms']]) {
    if (!p.links.some((h) => h.toLowerCase().includes(word)) && !(word === 'pric' && /\bfree\b|[$€£]\s?\d/i.test(p.text))) say('look', name, `no link with '${word}' in it`);
  }
  if (!p.links.some((h) => h.startsWith('mailto:') || /contact|support|help/i.test(h))) say('look', 'a way to reach you', 'no mail address, contact or support link');

  // own links that lead to an error
  const own = [];
  for (const h of p.links) {
    let u;
    try { u = new URL(h, final); } catch { continue; }
    u.hash = '';
    if (/^https?:$/.test(u.protocol) && u.host === host && !own.includes(u.href) && u.href !== final && !/log-?out|sign-?out|delete|unsubscribe|\/cdn-cgi\//i.test(u.href)) own.push(u.href);
  }
  const bad = [];
  for (const u of own.slice(0, most)) {
    const s = (await get(u, 1)).status;
    if (s === 0 || (s >= 400 && ![401, 403, 429].includes(s))) bad.push(`${u} (${s || 'no answer'})`);
  }
  say(bad.length ? 'mend' : 'ok', 'own links', bad.length ? bad.join(', ') : `${Math.min(own.length, most)} of ${own.length} opened, none broken`);
  return { url: final, read: true, results };
}

module.exports = { look, read, size };
