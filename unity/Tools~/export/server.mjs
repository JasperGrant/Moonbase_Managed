// Exports the web game's own scene for Unity. The page it serves runs the real builders from client/
// (world.js, interior.js, stations.js, arm.js) in a browser and posts the results back here.
//
//   node unity/Tools~/export/server.mjs      then open http://localhost:3939/__export
//
// It writes only to unity/Assets/Moonbase/Resources. Run it again after changing a model in client/.
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const ROOT = path.resolve(HERE, '../../..'), WEB = path.join(ROOT, 'client');
const OUT = path.join(ROOT, 'unity/Assets/Moonbase/Resources');
const MIME = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.mjs': 'text/javascript; charset=utf-8', '.css': 'text/css', '.glb': 'model/gltf-binary', '.webp': 'image/webp', '.png': 'image/png', '.jpg': 'image/jpeg', '.woff2': 'font/woff2' };

// Two builders keep things private that the export needs. They are opened up as they are served; the files in client/ are not changed.
function open(url, text) {
  const put = (from, to) => { if (!text.includes(from)) throw new Error(`${url}: cannot find ${from}`); text = text.replace(from, to); };
  if (url === '/arm.js') put('  return { group, canvas, draw,', '  return { _d: { g, dial, needle, bottle, hourglass, tick, cross, microphone, speaker, warning, magnifier, at }, group, canvas, draw,');
  if (url === '/world.js') {
    put('    rover, rovers, avatar,', '    _x: { crack, crackPts, drillHome, coreDrill, carried, sampleGeo, sampleMat, stains, earth, sunTex, lattice, IN, STEP, NI, sunDir, port }, rover, rovers, avatar,');
  }
  if (url === '/interior.js') put('    group, hatch, damage, doors,', '    _x: { roof, backup, beacon, lifeScreen, busScreen }, group, hatch, damage, doors,');
  return text;
}

http.createServer((req, res) => {
  const url = decodeURIComponent(new URL(req.url, 'http://x').pathname);
  if (req.method === 'POST' && url.startsWith('/__save/')) {
    const name = url.slice(8);
    if (!/^[A-Za-z]+\/[A-Za-z0-9_.-]+$/.test(name)) { res.writeHead(400).end('bad name'); return; }
    const chunks = [];
    req.on('data', d => chunks.push(d));
    req.on('end', () => {
      const f = path.join(OUT, name);
      fs.mkdirSync(path.dirname(f), { recursive: true });
      fs.writeFileSync(f, Buffer.concat(chunks));
      console.log('saved', name, Buffer.concat(chunks).length);
      res.writeHead(200).end('ok');
    });
    return;
  }
  const file = url === '/__export' ? path.join(HERE, 'page.html') : url === '/__view' ? path.join(HERE, 'view.html') : url.startsWith('/__tool/') ? path.join(HERE, path.basename(url)) : url.startsWith('/__out/') ? path.join(OUT, url.slice(7)) : path.join(WEB, url);
  if (![WEB, HERE, OUT].some(d => file.startsWith(d)) || !fs.existsSync(file) || !fs.statSync(file).isFile()) { res.writeHead(404).end(); return; }
  let body = fs.readFileSync(file);
  if (file.endsWith('.js') && file.startsWith(WEB)) body = open(url, body.toString());
  res.writeHead(200, { 'content-type': MIME[path.extname(file)] || 'application/octet-stream', 'cache-control': 'no-store' }).end(body);
}).listen(Number(process.env.PORT) || 3939, '127.0.0.1', () => console.log('export page: http://localhost:' + (process.env.PORT || 3939) + '/__export'));
