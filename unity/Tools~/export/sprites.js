// The cuff's gauges, the boards, the hand badges and the type, drawn once onto sheets by the game's own drawing
// code. Unity puts the pieces together (Cuff.cs, Boards.cs), so a needle turns without a canvas.
import { PAL, FONT, nixie, jewel } from '/shared/palette.js';
import { drawTool } from '/shared/icons.js';
import { drawCue, CUE_W, CUE_H } from '/hand.js';
import { BRIEFINGS } from '/shared/guide.js';

const SIZE = 2048, PAD = 6;

export function drawSprites(arm) {
  const list = [];
  // draw(g) paints a w x h picture; k is how many sheet pixels one of its pixels gets.
  const add = (name, w, h, k, draw) => {
    const c = document.createElement('canvas'); c.width = Math.ceil(w * k); c.height = Math.ceil(h * k);
    const g = c.getContext('2d'); g.scale(k, k); draw(g); list.push({ name, c, w, h });
  };
  // The arm's own functions draw on its own canvas: clear it, let them, and copy the piece out.
  const fromArm = (name, w, h, k, draw) => {
    const g = arm.g, cv = g.canvas, was = [cv.width, cv.height];
    cv.width = Math.ceil(w * k); cv.height = Math.ceil(h * k); g.setTransform(k, 0, 0, k, 0, 0); draw(g);
    const c = document.createElement('canvas'); c.width = cv.width; c.height = cv.height; c.getContext('2d').drawImage(cv, 0, 0);
    g.setTransform(1, 0, 0, 1, 0, 0); [cv.width, cv.height] = was; list.push({ name, c, w, h });
  };

  add('white', 8, 8, 1, g => { g.fillStyle = '#fff'; g.fillRect(0, 0, 8, 8); });
  add('dot', 64, 64, 1, g => { const r = g.createRadialGradient(32, 32, 0, 32, 32, 32); r.addColorStop(0, '#fff'); r.addColorStop(0.4, 'rgba(255,255,255,0.6)'); r.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = r; g.fillRect(0, 0, 64, 64); });
  add('fade', 8, 128, 1, g => { const r = g.createLinearGradient(0, 128, 0, 0); r.addColorStop(0, '#fff'); r.addColorStop(0.25, 'rgba(255,255,255,0.55)'); r.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = r; g.fillRect(0, 0, 8, 128); });
  add('dustpatch', 128, 64, 1, g => {
    const r = g.createRadialGradient(64, 64, 4, 64, 64, 62); r.addColorStop(0, 'rgba(215,208,192,0.9)'); r.addColorStop(0.6, 'rgba(200,193,178,0.45)'); r.addColorStop(1, 'rgba(190,183,168,0)');
    g.save(); g.scale(1, 0.5); g.fillStyle = r; g.fillRect(0, 0, 128, 128); g.restore();
  });
  add('stain', 128, 128, 1, g => { const r = g.createRadialGradient(64, 64, 4, 64, 64, 64); r.addColorStop(0, 'rgba(185,118,58,0.85)'); r.addColorStop(0.6, 'rgba(185,118,58,0.4)'); r.addColorStop(1, 'rgba(185,118,58,0)'); g.fillStyle = r; g.fillRect(0, 0, 128, 128); });

  // ---------- the cuff: 640 x 374 across its face ----------
  const W = 640, H = 374, K = 1.4;
  add('cuff', W, H, K, g => {
    g.fillStyle = PAL.consoleDeep; g.fillRect(0, 0, W, H);
    g.globalAlpha = 0.05; for (let i = 0; i < 90; i++) { g.fillStyle = i % 2 ? PAL.bakelite : PAL.inkDim; g.fillRect((i * 151) % W, (i * 67) % H, 3 + (i % 5), 2); } g.globalAlpha = 1;
    g.strokeStyle = PAL.bezel; g.lineWidth = 8; g.strokeRect(6, 6, W - 12, H - 12);
    g.strokeStyle = PAL.bakelite; g.lineWidth = 2; g.strokeRect(12, 12, W - 24, H - 24);
    for (const [x, y] of [[22, 22], [W - 22, 22], [22, H - 22], [W - 22, H - 22]]) { g.fillStyle = PAL.bezel; g.beginPath(); g.arc(x, y, 6, 0, 7); g.fill(); g.strokeStyle = PAL.bakelite; g.lineWidth = 2; g.beginPath(); g.moveTo(x - 4, y - 2); g.lineTo(x + 4, y + 2); g.stroke(); }
  });
  add('cuff-debrief', 402, 306, K, g => {
    g.translate(-44, -34);
    g.fillStyle = PAL.bezel; g.beginPath(); g.roundRect(44, 34, 402, 306, 6); g.fill();
    g.fillStyle = PAL.bakelite; g.beginPath(); g.roundRect(50, 40, 390, 294, 4); g.fill();
    const face = g.createRadialGradient(200, 120, 20, 245, 187, 260); face.addColorStop(0, PAL.dial); face.addColorStop(1, '#c9bfa4');
    g.fillStyle = face; g.beginPath(); g.roundRect(54, 44, 382, 286, 3); g.fill();
    g.fillStyle = PAL.inkDial; g.beginPath(); g.moveTo(98, 52); g.lineTo(124, 84); g.lineTo(108, 84); g.lineTo(108, 118); g.lineTo(88, 118); g.lineTo(88, 84); g.lineTo(72, 84); g.closePath(); g.fill();
  });
  fromArm('dial-o2', 210, 210, K, () => arm.dial(105, 105, 80, 0.25));
  fromArm('dial-clock', 210, 210, K, () => arm.dial(105, 105, 80, 30 / 360, PAL.amber));
  // The needle points along +x from its hub, which is at (30, 14).
  add('needle', 116, 28, K, g => {
    g.translate(30, 14); g.strokeStyle = PAL.inkDial; g.lineCap = 'round';
    g.lineWidth = 5; g.beginPath(); g.moveTo(-18, 0); g.lineTo(76, 0); g.stroke();
    g.lineWidth = 11; g.beginPath(); g.moveTo(-10, 0); g.lineTo(-22, 0); g.stroke();
    g.fillStyle = PAL.foilGold; g.beginPath(); g.arc(0, 0, 9, 0, 7); g.fill(); g.fillStyle = PAL.inkDial; g.beginPath(); g.arc(0, 0, 3, 0, 7); g.fill();
  });
  // Levels in steps: a bottle and an hourglass are about 4 mm on the wrist.
  for (let i = 0; i <= 10; i++) {
    for (const [n, col] of [['ok', PAL.green], ['low', PAL.red]]) fromArm(`bottle-${n}-${i}`, 52, 94, 0.7, () => arm.bottle(26, 50, i / 10, col));
    for (const [n, col] of [['ok', PAL.inkDial], ['low', PAL.amber]]) fromArm(`glass-${n}-${i}`, 80, 98, 0.7, () => arm.hourglass(40, 49, i / 10, col, true));
  }
  fromArm('glass-off', 80, 98, 0.7, () => arm.hourglass(40, 49, 0, PAL.inkDial, false));
  fromArm('tick', 104, 84, 2.4, () => arm.tick(50, 42, PAL.green));
  fromArm('cross', 88, 88, 2.4, () => arm.cross(44, 44, PAL.red));
  for (const c of ['red', 'amber', 'white', 'blue', 'green']) for (const on of [0, 1]) add(`jewel-${c}-${on}`, 64, 64, 1, g => jewel(g, 32, 32, 20, c, !!on));
  const mic = (name, col, live, bar) => fromArm(name, 132, 132, 1.2, () => arm.microphone(66, 70, col, live, bar));
  mic('mic-off', PAL.inkDim, false, null); mic('mic-tx', PAL.red, true, null); mic('mic-none', PAL.amber, false, PAL.amber);
  fromArm('speaker', 132, 132, 1.2, () => arm.speaker(66, 68, PAL.blue));
  for (const on of [0, 1]) fromArm('warning-' + on, 96, 88, 1.1, () => arm.warning(48, 46, !!on));
  for (let i = 0; i <= 5; i++) fromArm('zoom-' + i, 92, 92, 1.1, () => arm.magnifier(46, 34, i));
  add('rock', 52, 42, 1.4, g => {
    g.translate(26, 21); g.fillStyle = PAL.dial; g.strokeStyle = PAL.inkDial; g.lineWidth = 3;
    g.beginPath(); [[-22, 6], [-14, -12], [4, -18], [20, -8], [22, 8], [6, 16], [-12, 14]].forEach(([x, y], n) => g[n ? 'lineTo' : 'moveTo'](x, y)); g.closePath(); g.fill(); g.stroke();
    g.fillStyle = PAL.inkDial; for (const [x, y] of [[-6, -4], [8, 2], [-2, 8]]) g.fillRect(x, y, 4, 3);
  });
  for (const id of ['brush', 'patch', 'welder', 'tire', 'gen']) add('tool-' + id, 60, 60, 1.4, g => drawTool(g, id, 30, 30, 44, PAL.ink));
  for (const id of ['brush', 'welder', 'tire', 'drill']) add('hint-' + id, 128, 128, 1, g => {
    g.fillStyle = 'rgba(43,50,48,0.85)'; g.beginPath(); g.arc(64, 64, 62, 0, 7); g.fill();
    g.strokeStyle = PAL.bezel; g.lineWidth = 5; g.beginPath(); g.arc(64, 64, 59, 0, 7); g.stroke(); drawTool(g, id, 64, 64, 84, PAL.amber);
  });
  const cues = [['open', 'TAKE'], ['open', 'PULL'], ['open', 'PULL CORD'], ['open', 'LIFT'], ['open', 'LIFT', 1], ['open', 'RIDE'], ['open', 'STEP OFF'], ['open', 'WAIT', 1], ['open', 'CLOSER', 1], ['open', 'DRILL', 1], ['point', 'BRUSH'], ['point', 'WELD'], ['point', 'PATCH'], ['point', 'FIT'], ['point', 'BANK'], ['point', 'STOW'], ['point', 'DRILL'], ['fist', '']];
  for (const [shape, verb, dim] of cues) add(`cue-${shape}-${verb}${dim ? '-dim' : ''}`, CUE_W, CUE_H, 0.55, g => drawCue(g, { shape, verb, dim: !!dim }));

  // ---------- the boards ----------
  const plate = (g, w, h) => {
    g.fillStyle = PAL.console; g.fillRect(0, 0, w, h); g.strokeStyle = PAL.bezel; g.lineWidth = 16; g.strokeRect(8, 8, w - 16, h - 16);
    g.strokeStyle = PAL.bakelite; g.lineWidth = 3; g.strokeRect(20, 20, w - 40, h - 40);
    for (const [x, y] of [[34, 34], [w - 34, 34], [34, h - 34], [w - 34, h - 34]]) { g.fillStyle = PAL.bezel; g.beginPath(); g.arc(x, y, 8, 0, 7); g.fill(); }
    g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillStyle = PAL.ink; g.font = `bold 30px ${FONT.label}`;
  };
  add('board-status', 768, 480, 0.8, g => {
    plate(g, 768, 480); g.fillText('FLIGHT STATUS', 384, 66);
    ['ASTRO', 'OPS', 'SCI', 'TECH'].forEach((n, i) => { const x = 132 + i * 168; g.fillStyle = PAL.bakelite; g.beginPath(); g.arc(x, 150, 30, 0, 7); g.fill(); g.fillStyle = PAL.ink; g.font = `bold 22px ${FONT.type}`; g.fillText(n, x, 200); });
    g.fillStyle = PAL.bakelite; g.fillRect(274, 236, 220, 132);
  });
  add('board-mission', 768, 480, 0.8, g => { plate(g, 768, 480); g.fillText('MISSION', 384, 66); g.fillStyle = PAL.bakelite; g.fillRect(174, 190, 140, 132); g.fillRect(454, 190, 140, 132); g.fillStyle = PAL.inkDim; g.font = `24px ${FONT.label}`; g.fillText('OF', 384, 258); });
  for (const won of [1, 0]) add('board-' + (won ? 'won' : 'lost'), 768, 480, 0.8, g => {
    const lamp = won ? PAL.green : PAL.red;
    g.fillStyle = PAL.bakelite; g.fillRect(0, 0, 768, 480); g.strokeStyle = PAL.bezel; g.lineWidth = 6; g.strokeRect(3, 3, 762, 474); g.strokeStyle = lamp; g.lineWidth = 10; g.strokeRect(14, 14, 740, 452);
    g.lineCap = g.lineJoin = 'round';
    for (const [c, w] of [[PAL.inkDial, 30], [lamp, 19]]) { g.strokeStyle = c; g.lineWidth = w; g.beginPath(); if (won) { g.moveTo(342, 112); g.lineTo(370, 142); g.lineTo(428, 76); } else { g.moveTo(346, 74); g.lineTo(422, 146); g.moveTo(422, 74); g.lineTo(346, 146); } g.stroke(); }
    g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillStyle = lamp; g.font = `46px ${FONT.label}`; g.fillText(won ? 'MISSION COMPLETE' : 'MISSION FAILED', 384, 222);
    g.fillStyle = PAL.inkDim; g.font = `16px ${FONT.label}`; g.fillText('SCORE', 310, 352);
    g.fillStyle = PAL.amber; g.font = `15px ${FONT.label}`; g.fillText('EXIT ON YOUR WRIST: BACK TO THE READY BOARD', 384, 424);
  });
  for (let n = 0; n < 10; n++) add('nixie-' + n, 72, 112, 1, g => {
    g.textAlign = 'center'; g.textBaseline = 'middle'; g.font = `bold 108px ${FONT.type}`; g.fillStyle = PAL.nixieOff; g.fillText('8', 36, 58);
    g.shadowColor = PAL.nixie; g.shadowBlur = 14; g.fillStyle = PAL.nixie; g.fillText(String(n), 36, 58);
  });
  add('nixie-off', 72, 112, 1, g => { g.textAlign = 'center'; g.textBaseline = 'middle'; g.font = `bold 108px ${FONT.type}`; g.fillStyle = PAL.nixieOff; g.fillText('8', 36, 58); });
  add('port', 256, 96, 1, g => { g.fillStyle = PAL.consoleDeep; g.fillRect(0, 0, 256, 96); g.strokeStyle = PAL.bezel; g.lineWidth = 6; g.strokeRect(3, 3, 250, 90); g.fillStyle = PAL.inkDim; g.font = `22px ${FONT.label}`; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText('OF', 128, 50); });
  for (let n = 0; n <= 5; n++) add('drill-' + n, 256, 80, 1, g => { g.fillStyle = PAL.consoleDeep; g.fillRect(0, 0, 256, 80); for (let i = 0; i < 5; i++) nixie(g, String(5 - i), 128 + (i - 2) * 51.2, 40, 56, { lit: 5 - i <= n }); });
  const screen = (name, w, h, rows) => add(name, w, h, 1, g => { g.fillStyle = PAL.glass; g.fillRect(0, 0, w, h); g.textAlign = 'center'; g.textBaseline = 'top'; let y = 10; for (const [t, s, c] of rows) { g.font = `bold ${s}px "Courier Prime", monospace`; g.fillStyle = c; g.fillText(t, w / 2, y); y += s + 8; } });
  screen('life-dark', 256, 256, [['LIFE SUPPORT', 26, PAL.inkDim], ['ON', 54, PAL.red], ['BATTERY', 54, PAL.red], ['FANS OFF', 28, PAL.amber]]);
  screen('life-main', 256, 256, [['LIFE SUPPORT', 26, PAL.inkDim], ['O2 21%', 52, PAL.phosphor], ['CO2 OK', 52, PAL.phosphor], ['FANS 100%', 28, PAL.inkDim]]);
  screen('bus-dark', 440, 240, [['HABITAT POWER', 30, PAL.inkDim], ['MAIN BUS', 46, PAL.red], ['OFFLINE', 70, PAL.red], ['BACKUP LIGHTING ONLY', 26, PAL.amber]]);
  screen('bus-main', 440, 240, [['HABITAT POWER', 30, PAL.inkDim], ['MAIN BUS', 46, PAL.phosphor], ['ONLINE', 70, PAL.phosphor], ['SOLAR 4.1 kW   LOAD 2.6 kW', 24, PAL.inkDim]]);
  add('brief', 1280, 1195, 1, g => { for (let size = 34; size >= 18; size--) if (brief(g, size)) break; });

  // ---------- type: every printable character of the three faces ----------
  const fonts = {}, EM = 44;
  for (const [id, css] of [['label', `${EM}px Michroma`], ['type', `${EM}px "Courier Prime"`], ['bold', `bold ${EM}px "Courier Prime"`]]) {
    const m = document.createElement('canvas').getContext('2d'); m.font = css; fonts[id] = { em: EM, adv: {} };
    for (let n = 32; n < 127; n++) {
      const ch = String.fromCharCode(n), w = m.measureText(ch).width; fonts[id].adv[n] = Math.round(w * 100) / 100;
      if (n > 32) add(`${id}:${n}`, Math.ceil(w) + 8, 60, 1, g => { g.font = css; g.textAlign = 'left'; g.textBaseline = 'middle'; g.fillStyle = '#fff'; g.fillText(ch, 4, 30); });
    }
  }
  return pack(list, fonts);
}

// The astronaut's card, with the headset's controls and the bare hands' (client/astronaut.js, briefFace).
function brief(g, size) {
  const b = BRIEFINGS.astronaut, W = 1280, H = 1195, L = 50, R = W - 50, lh = Math.round(size * 1.24);
  const wrap = (text, max) => { const out = []; let line = ''; for (const word of text.split(' ')) { const t = line ? line + ' ' + word : word; if (g.measureText(t).width > max && line) { out.push(line); line = word; } else line = t; } if (line) out.push(line); return out; };
  g.fillStyle = PAL.dial; g.fillRect(0, 0, W, H); g.strokeStyle = PAL.bezel; g.lineWidth = 16; g.strokeRect(8, 8, W - 16, H - 16); g.strokeStyle = PAL.inkDim; g.lineWidth = 2; g.strokeRect(26, 26, W - 52, H - 52);
  g.textAlign = 'left'; g.textBaseline = 'alphabetic'; g.fillStyle = PAL.inkDial;
  let y = 84; g.font = `40px ${FONT.label}`; g.fillText('BRIEFING: ' + b.title, L, y); y += 54;
  const para = (text, italic) => { g.font = `${italic ? 'italic ' : ''}${size}px ${FONT.type}`; for (const l of wrap(text, R - L)) { g.fillText(l, L, y); y += lh; } };
  const head = t => { y += 14; g.font = `21px ${FONT.label}`; g.globalAlpha = 0.72; g.fillText(t, L, y); g.globalAlpha = 1; y += lh + 2; };
  para(b.story, true); head('YOUR JOB'); para(b.job);
  for (const [title, how] of [['CONTROLLERS', 'headset'], ['BARE HANDS', 'hands']]) {
    head(title);
    for (const [k, v] of b.controls[how]) {
      g.font = `19px ${FONT.label}`; g.globalAlpha = 0.72; g.fillText(k, L, y); g.globalAlpha = 1; g.font = `bold ${size - 2}px ${FONT.type}`;
      const lines = wrap(v, R - L - 240); lines.forEach((l, n) => g.fillText(l, L + 240, y + n * lh)); y += lines.length * lh + 4;
    }
  }
  head('WHO YOU TALK TO'); para(b.talk);
  return y < H - 34;
}

// Shelves, tallest first. Coordinates are 0 to 1 from the sheet's bottom left, as Unity counts them.
function pack(list, fonts) {
  const pages = [], sprites = {}; let g, x, y, row;
  const page = () => { const c = document.createElement('canvas'); c.width = c.height = SIZE; pages.push(c); g = c.getContext('2d'); x = y = PAD; row = 0; };
  page();
  for (const s of [...list].sort((a, b) => b.c.height - a.c.height)) {
    if (x + s.c.width + PAD > SIZE) { x = PAD; y += row + PAD; row = 0; }
    if (y + s.c.height + PAD > SIZE) page();
    g.drawImage(s.c, x, y); row = Math.max(row, s.c.height);
    const r = v => Math.round(v * 1e6) / 1e6;
    sprites[s.name] = [pages.length - 1, r(x / SIZE), r(1 - (y + s.c.height) / SIZE), r(s.c.width / SIZE), r(s.c.height / SIZE), s.w, s.h];
    x += s.c.width + PAD;
  }
  return { pages, data: { sprites, fonts } };
}
