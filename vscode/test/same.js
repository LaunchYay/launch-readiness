// Holds check.js against what check_page.py says of each made-up page in ../../test (test/same.py). Nothing goes out to the web.
'use strict';
const fs = require('node:fs');
const path = require('node:path');
const { look } = require('../check');

const from = path.join(__dirname, '..', '..', 'test');
const cases = JSON.parse(fs.readFileSync(path.join(from, 'cases.json'), 'utf8'));
const said = JSON.parse(fs.readFileSync(path.join(from, 'said.json'), 'utf8'));
// Python writes a text with an apostrophe between double quotes, and the seconds and an error's own words are other ones here.
const plain = ([level, check, found]) => [level, check, found.replace(/"/g, "'").replace(/ in \d+\.\d s, .*$/, '').replace(/^no answer: .*/, 'no answer')].join(' | ');

(async () => {
  let other = 0;
  for (const c of cases) {
    globalThis.fetch = async (url) => {
      url = String(url);
      const own = url === c.at;
      const [code, body, pad = 0] = own ? [c.code ?? 200, ''] : (c.there || {})[url] || [404, ''];
      if (code === 0) throw Object.assign(new Error('timed out'), { code: 'ETIMEDOUT' });
      if (code < 0) throw Object.assign(new Error('no such name'), { code: 'ENOTFOUND' });
      const bytes = own ? Buffer.from(c.html.join('\n')) : Buffer.from(body, 'base64');
      const a = new Response(Buffer.concat([bytes, Buffer.alloc(Math.max(0, pad - bytes.length))]), { status: code, headers: own ? { 'content-type': c.kind || 'text/html; charset=utf-8', ...(c.robots ? { 'x-robots-tag': c.robots } : {}) } : {} });
      Object.defineProperty(a, 'url', { value: url });
      return a;
    };
    const now = (await look(c.at)).results.map((x) => plain([x.level, x.check, x.found]));
    const was = (said[c.name] || []).map(plain);
    if (now.join('\n') === was.join('\n')) continue;
    other++;
    console.log([c.name + ':', ...now.filter((x) => !was.includes(x)).map((x) => '  check.js      ' + x), ...was.filter((x) => !now.includes(x)).map((x) => '  check_page.py ' + x)].join('\n'));
  }
  console.log(`${cases.length} pages, ${other} otherwise than check_page.py`);
  process.exit(other ? 1 : 0);
})();
