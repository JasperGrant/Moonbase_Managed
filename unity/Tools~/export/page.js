// Runs the game's own scene builders and saves what they make for Unity. See server.mjs.
import * as THREE from 'three';
import { toGLB } from './glb.js';

const out = document.getElementById('log'), say = t => { out.textContent += '\n' + t; };
const save = async (name, body) => { const r = await fetch('/__save/' + name, { method: 'POST', body }); if (!r.ok) throw new Error('could not save ' + name); };
const pause = ms => new Promise(r => setTimeout(r, ms));

async function main() {
  // The canvases are drawn as the builders run: their type has to be there first.
  await Promise.all(['48px Michroma', '48px "Courier Prime"', 'bold 48px "Courier Prime"'].map(f => document.fonts.load(f)));
  const [{ buildWorld, SUN_DIR, EARTH_POS }, { buildInterior }, { buildFixtures }, { buildArm }, config, field, airlock, assets, { drawSprites }] = await Promise.all([
    import('/world.js'), import('/interior.js'), import('/stations.js'), import('/arm.js'), import('/shared/config.js'), import('/shared/field.js'), import('/airlock.js'), import('/shared/assets.js'), import('./sprites.js')]);
  const { PLACES } = config;

  let pending = 0, seen = 0;
  THREE.DefaultLoadingManager.onStart = (_u, a, b) => { pending = b - a; seen = b; };
  THREE.DefaultLoadingManager.onProgress = (_u, a, b) => { pending = b - a; seen = b; };
  const renderer = new THREE.WebGLRenderer(); renderer.setSize(64, 64);
  const scene = new THREE.Scene(), camera = new THREE.PerspectiveCamera(), rig = new THREE.Group();
  rig.add(camera); scene.add(rig);
  const before = new Set(scene.children);
  const world = buildWorld(THREE, scene, { renderer });
  const outdoors = scene.children.filter(o => !before.has(o));
  const interior = buildInterior(THREE, scene);
  interior.group.add(world.port);
  const fx = buildFixtures(THREE, world, { rig, camera, send() {}, interior });
  const arm = buildArm(THREE);
  const canister = await assets.loadPeriod(THREE, 'sample-canister', { rough: 0.6, metal: 0.4 });
  for (let quiet = 0; quiet < 6;) { await pause(500); quiet = pending ? 0 : quiet + 1; }
  say(`${seen} files loaded`);
  scene.updateMatrixWorld(true);

  const F = world.fixtures, X = world._x, skip = o => { if (o) o.userData.skip = true; };
  const group = (name, ...kids) => { const g = new THREE.Group(); g.name = name; for (const k of kids) g.add(k); return g; };
  const write = async (name, root) => {
    const r = await toGLB(root);
    await save(`Models/${name}.moonglb`, r.bytes);
    say(`${name}: ${(r.bytes.length / 1048576).toFixed(2)} MB, ${r.tris} triangles, ${r.meshes} meshes, ${r.materials} materials, ${r.images} images`);
  };
  // A flat picture that always faces the middle of the scene: the stars, the sun.
  function billboards(list, tex, name) { // [{ p, size, c }]
    const P = [], N = [], U = [], C = [], n = new THREE.Vector3(), r = new THREE.Vector3(), u = new THREE.Vector3(), v = new THREE.Vector3();
    for (const { p, size, c } of list) {
      n.copy(p).negate().normalize(); r.set(0, 1, 0).cross(n).normalize(); u.copy(n).cross(r);
      for (const [a, b] of [[-1, -1], [1, -1], [1, 1], [-1, -1], [1, 1], [-1, 1]]) {
        v.copy(p).addScaledVector(r, a * size / 2).addScaledVector(u, b * size / 2);
        P.push(v.x, v.y, v.z); N.push(n.x, n.y, n.z); U.push((a + 1) / 2, (b + 1) / 2); C.push(...c);
      }
    }
    const g = new THREE.BufferGeometry();
    for (const [k, a, s] of [['position', P, 3], ['normal', N, 3], ['uv', U, 2], ['color', C, 3]]) g.setAttribute(k, new THREE.Float32BufferAttribute(a, s));
    const m = new THREE.Mesh(g, new THREE.MeshBasicMaterial({ map: tex, vertexColors: true, transparent: true, blending: THREE.AdditiveBlending, toneMapped: false }));
    m.name = name; return m;
  }
  const dot = (() => { const c = document.createElement('canvas'); c.width = c.height = 32; const g = c.getContext('2d'), rg = g.createRadialGradient(16, 16, 0, 16, 16, 16); rg.addColorStop(0, '#fff'); rg.addColorStop(0.4, '#bbb'); rg.addColorStop(1, '#000'); g.fillStyle = rg; g.fillRect(0, 0, 32, 32); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t; })();

  // The habitat's photo skin carries agency logos, flags and project emblems. The Unity build is a contest entry
  // that may not show them (unity/HACKATHON.md): each is painted out with the panel's own colours either side of it.
  function plain(cv) {
    const g = cv.getContext('2d'), k = cv.width / 1063;
    for (const [x0, x1, y0, y1] of [[132, 158, 30, 690], [192, 276, 60, 330], [192, 276, 395, 690], [38, 95, 244, 292], [66, 128, 580, 632]]) {
      const a = Math.round(x0 * k), b = Math.round(x1 * k), t = Math.round(y0 * k), h = Math.round((y1 - y0) * k), im = g.getImageData(a, t, b - a + 1, h), w = b - a;
      for (let y = 0; y < h; y++) for (let x = 1; x < w; x++) for (let c = 0; c < 3; c++) { const i = y * (w + 1) * 4 + c; im.data[i + x * 4] = im.data[i] + (im.data[i + w * 4] - im.data[i]) * x / w; }
      g.putImageData(im, a, t);
    }
  }
  world.hab.traverse(o => { const m = o.material?.map?.image; if (o.name.startsWith('HDU') && m?.getContext && !m._plain) { m._plain = true; plain(m); } });

  // ---------- the Moon outside ----------
  {
    for (const [id, r] of Object.entries(world.rovers)) {
      r.name = 'Rover_' + id; r.position.set(0, 0, 0); r.rotation.set(0, 0, 0); // placed by the game
      r.userData.wheel.name = 'Wheel_Broken'; r.userData.hub.name = 'Hub_Broken'; r.userData.warn.visible = true;
      if (id === 'hauler') { r.userData.rail.name = 'Rail_Hold'; r.userData.plate.name = 'Plate_Stand'; }
    }
    for (const id in world.doors) nameAirlock(world.doors[id]);
    skip(world.avatar); skip(X.drillHome); skip(X.carried); skip(X.stains); skip(X.crack);
    X.earth.name = 'Earth'; X.earth.userData.clouds.name = 'Clouds'; world.hab.name = 'Habitat';
    scene.traverse(o => { if (/^Samples_|^Dust|^Tools_Surface/.test(o.name)) skip(o); if (o.name === 'Dust_Wheels') skip(o); });
    const root = group('World'), stars = outdoors.find(o => o.isPoints && o.geometry.attributes.size);
    const sp = stars.geometry.attributes, list = [];
    for (let i = 0; i < sp.position.count; i++) list.push({ p: new THREE.Vector3().fromBufferAttribute(sp.position, i), size: 1.9 * sp.size.getX(i) + 1, c: [sp.color.getX(i), sp.color.getY(i), sp.color.getZ(i)] });
    root.add(billboards(list, dot, 'Stars'));
    // The sun picture has its light in its alpha: put it over black for adding.
    const sc = document.createElement('canvas'); sc.width = X.sunTex.image.width; sc.height = X.sunTex.image.height;
    const sg = sc.getContext('2d'); sg.fillStyle = '#000'; sg.fillRect(0, 0, sc.width, sc.height); sg.drawImage(X.sunTex.image, 0, 0);
    const st = new THREE.CanvasTexture(sc); st.colorSpace = THREE.SRGBColorSpace;
    const at = new THREE.Vector3(...SUN_DIR).multiplyScalar(2100);
    root.add(billboards([{ p: at, size: 285, c: [1, 1, 1] }, { p: at, size: 1350, c: [0.55, 0.55, 0.55] }], st, 'Sun'));
    for (const o of outdoors) if (o.visible && !o.userData.skip && !o.isLight && !o.isPoints && !o.isSprite) root.add(o);
    scene.add(root); root.updateMatrixWorld(true);
    await write('World', root);
  }
  function nameAirlock(a) { a.lamp.name = 'Lamp_Status'; a.needle.name = 'Needle'; a.root.traverse(o => { if (o.material?.isMeshBasicMaterial && o.name === '' && o.geometry.type === 'BoxGeometry') o.name = 'Lamp_Roof'; }); }

  // ---------- the hall ----------
  {
    const g = interior.group; g.name = 'Hall'; g.visible = true; g.position.set(0, 0, 0);
    for (const id in interior.doors) nameAirlock(interior.doors[id]);
    interior.damage.pieces.forEach((p, i) => { p.pivot.name = 'Break_' + i; if (p.cav) p.cav.name = 'Cavity_' + i; });
    for (const c of interior.damage.cables) { skip(c.im); skip(c.end); }
    X.port.traverse(o => { if (o.name === 'Counter_Port') skip(o); });
    X.port.userData.hinge.name = 'Hinge_Lid'; X.port.userData.lamp.name = 'Lamp_Port';
    interior._x.beacon.name = 'Beacon_Power'; interior.window.userData.lamp.name = 'Lamp_Window';
    for (const o of g.children) { // the two live screens: drawn by the game
      const at = (x, y, z) => Math.hypot(o.position.x - x, o.position.y - y, o.position.z - z) < 0.01;
      if (o.isMesh && (at(-2.945, 1.25, -10.75) || at(3.415, 1.6, -10.3))) skip(o);
      if (/^Waypoint/.test(o.name)) skip(o);
    }
    // Lights that change one by one are meshes of their own.
    for (const [im, name] of [[interior._x.roof, 'Roof'], [interior._x.backup, 'Backup']]) {
      skip(im); const m4 = new THREE.Matrix4();
      for (let i = 0; i < im.count; i++) { im.getMatrixAt(i, m4); const m = new THREE.Mesh(im.geometry, new THREE.MeshBasicMaterial({ toneMapped: false })); m.name = `${name}_${i}`; m.applyMatrix4(m4); g.add(m); }
    }
    for (const id in fx.tools) if (fx.tools[id].parent) fx.tools[id].parent.remove(fx.tools[id]);
    await write('Hall', g);
  }

  // ---------- what the hands use ----------
  {
    const rack = group('Canister', canister); canister.scale.setScalar(2.4); canister.position.y = 0.04;
    const root = group('Tools', rack);
    for (const g of Object.values(fx.tools)) { g.position.set(0, 0, 0); g.quaternion.identity(); g.scale.setScalar(1); if (g.userData.spark) g.userData.spark.visible = true; root.add(g); }
    await write('Tools', root);
    const d = X.coreDrill; d.position.set(0, 0, 0); d.rotation.set(0, 0, 0);
    d.traverse(o => { if (o.name === 'Nixie_Count') skip(o); });
    await write('Drill', d);
    const rocks = group('Samples');
    for (const look in X.sampleGeo) { const m = new THREE.Mesh(X.sampleGeo[look], X.sampleMat[look]); m.name = look; rocks.add(m); }
    await write('Samples', rocks);
  }
  {
    // The gloves' fingers bend in a vertex shader (client/shared/assets.js): the same bend, as poses half and fully closed.
    const root = group('Gloves');
    for (const side of ['left', 'right']) {
      const fit = fx.gloves[0].userData[side];
      fit.traverse(o => { if (o.isMesh && o.name !== 'Cuff_Opening') bend(o); });
      root.add(fit);
    }
    await write('Gloves', root);
    arm.group.traverse(o => { if (o.name === 'Hand' || (o.isMesh && o.material.map?.image === arm.canvas)) skip(o); });
    const upper = arm.group.children.find(o => o.isMesh && o.children.length === 1 && o.children[0].geometry?.type === 'TorusGeometry');
    upper.name = 'Upper'; upper.quaternion.identity(); upper.scale.y = 1;
    const strip = arm.group.children.find(o => o.isMesh && o.material.isMeshBasicMaterial && o.geometry.type === 'BoxGeometry');
    strip.name = 'Lamp_Radio';
    arm.group.name = 'Arm'; arm.group.visible = true; arm.group.position.set(0, 0, 0); arm.group.rotation.set(0, 0, 0); arm.group.matrixAutoUpdate = true;
    await write('Arm', arm.group);
  }
  function bend(mesh) {
    const g = mesh.geometry = mesh.geometry.clone(), p = g.attributes.position, n = g.attributes.normal; g.computeBoundingBox();
    const b = g.boundingBox, span = b.max.x - b.min.x, kx = b.min.x + span * 0.72, reach = span * 0.28, py = b.min.y + (b.max.y - b.min.y) * 0.4;
    g.userData.morphs = [0.5, 1].map(curl => {
      const P = new Float32Array(p.count * 3), N = new Float32Array(p.count * 3);
      for (let i = 0; i < p.count; i++) {
        const u = Math.max(0, Math.min(1, (p.getX(i) - kx) / reach)), a = curl * 1.15 * u * u * (3 - 2 * u), c = Math.cos(a), s = Math.sin(a), dx = p.getX(i) - kx, dy = p.getY(i) - py, nx = n.getX(i), ny = n.getY(i);
        P[i * 3] = dx * c + dy * s - dx; P[i * 3 + 1] = -dx * s + dy * c - dy;
        N[i * 3] = nx * c + ny * s - nx; N[i * 3 + 1] = -nx * s + ny * c - ny;
      }
      return { position: P, normal: N };
    });
  }

  // ---------- pictures and type ----------
  const sheet = drawSprites(arm._d);
  for (let i = 0; i < sheet.pages.length; i++) await save(`Sprites/sheet${i}.png`, await new Promise(r => sheet.pages[i].toBlob(r, 'image/png')));
  await save('Data/sprites.json', JSON.stringify(sheet.data));
  say(`${Object.keys(sheet.data.sprites).length} pictures on ${sheet.pages.length} sheets`);

  // ---------- numbers ----------
  const r3 = v => Math.round(v * 1e4) / 1e4, vec = v => [r3(v.x), r3(v.y), r3(v.z)];
  const cracks = PLACES.cracks.map((_, i) => { X.crack.userData.place(i); return { pts: X.crackPts.map(vec), normal: vec(X.crack.userData.normal), centre: vec(X.crack.userData.centre) }; });
  const panels = [0, 6, 12].map(i => { const p = F.dustCells[i].parent; p.updateWorldMatrix(true, false); return { p: vec(p.getWorldPosition(new THREE.Vector3())), q: p.getWorldQuaternion(new THREE.Quaternion()).toArray().map(r3) }; });
  const { CFG, HAULER, TOOLS, DUST_COLS, DUST_ROWS } = config;
  const looks = Object.keys(X.sampleGeo);
  await save('Data/game.json', JSON.stringify({ cfg: CFG, places: PLACES, hauler: HAULER, tools: TOOLS, chamber: airlock.CHAMBER, solid: field.SOLID.map(s => ({ x: r3(s.x), z: r3(s.z), r: r3(s.r) })), sun: SUN_DIR, earth: EARTH_POS, looks, cracks, panels, lattice: { IN: X.IN, STEP: X.STEP, NI: X.NI } }));
  await save('Data/height.bytes', new Uint8Array(X.lattice.buffer.slice(0)));
  if (location.hash === '#photos') for (const g of [world.hab, interior.group]) g.traverse(o => { const m = o.material?.map?.image; if (m && m.width >= 512 && !m._shown) { m._shown = 1; const c = document.createElement('canvas'); c.width = m.width; c.height = m.height; c.getContext('2d').drawImage(m, 0, 0); c.title = o.parent.name + '/' + o.name; document.body.append(c); } });
  say('done');
  document.title = 'done';
}
main().catch(e => { say('FAILED: ' + (e.stack || e)); document.title = 'failed'; });
