const test = require('node:test');
const assert = require('node:assert/strict');
const http = require('node:http');
const { look, read, size, letsIn } = require('../check');

const serve = (routes) => new Promise((done) => {
  const s = http.createServer((q, a) => { const r = routes[q.url]; a.writeHead(r ? r[0] : 404, (r && r[2]) || {}); a.end(r ? r[1] : ''); }).listen(0, '127.0.0.1', () => done(s));
});
const found = (r, check) => r.results.find((x) => x.check === check);

test('a page that is not ready', async () => {
  const s = await serve({ '/': [200, '<!doctype html><html lang="en"><head><title>Vite App</title><meta name="robots" content="noindex"></head><body><div id="root"></div><a href="/gone">x</a><script>var a = "<h1>";</script></body></html>', { 'content-type': 'text/html' }] });
  const r = await look(`http://127.0.0.1:${s.address().port}`);
  s.close();
  for (const c of ['title', 'description', 'share picture', 'open to search engines', 'text without scripts', 'phone', 'own links']) assert.equal(found(r, c).level, 'mend', c);
  assert.equal(found(r, 'main heading').found, '0 h1');
  assert.match(found(r, 'own links').found, /gone \(404\)/);
});
test('a page that is ready', async () => {
  const png = Buffer.alloc(33); png.write('\x89PNG\r\n\x1a\n', 'latin1'); png.writeUInt32BE(1200, 16); png.writeUInt32BE(630, 20);
  const s = await serve({ '/pricing': [200, ''], '/privacy': [200, ''], '/terms': [200, ''], '/icon.png': [200, ''], '/p.png': [200, png] });
  const at = `http://127.0.0.1:${s.address().port}`;
  s.removeAllListeners('request');
  const html = `<!doctype html><html lang=en><head><title>Tom &amp; Co: rotas for small teams</title><meta name="description" content="${'Rotas for small teams, made in a minute. '.repeat(2)}"><meta property="og:image" content="${at}/p.png"><meta name="twitter:card" content="summary_large_image"><meta name=viewport content="width=device-width"><link rel="shortcut icon" href="/icon.png"></head><body><h1>Rotas</h1><p>${'word '.repeat(60)}</p><a href="/pricing">a</a><a href="/privacy">b</a><a href='/terms'>c</a><a href="mailto:a@b.co">d</a></body></html>`;
  s.on('request', (q, a) => { a.writeHead(200); a.end(q.url === '/' ? html : q.url === '/p.png' ? png : ''); });
  const r = await look(at);
  s.close();
  assert.deepEqual(r.results.filter((x) => x.level !== 'ok'), []);
  assert.match(found(r, 'title').found, /Tom & Co/);
  assert.match(found(r, 'share picture').found, /1200x630/);
});
test('no answer', async () => {
  const r = await look('http://127.0.0.1:1');
  assert.equal(r.read, false);
  assert.equal(r.results[0].level, 'unread');
});
test('robots.txt', () => {
  const txt = 'User-agent: *\nDisallow: /\n\nUser-agent: Googlebot\nUser-agent: bingbot/2.0\nDisallow: /a\nAllow: /$';
  assert.deepEqual(['Googlebot', 'Bingbot', 'OAI-SearchBot'].map((n) => letsIn(txt, n, '/')), [true, true, false]);
  assert.equal(letsIn('', 'Googlebot', '/'), true);
});
test('sizes and tags', () => {
  assert.equal(size(Buffer.from('nothing')), undefined);
  const p = read('<html lang="nl"><svg><title>x</title></svg><title>A</title><!-- <h1>no</h1> --><h1>B</h1><a title="a > b" href=/x>y</a>');
  assert.deepEqual([p.lang, p.title, p.h1, p.links], ['nl', 'A', 1, ['/x']]);
});
