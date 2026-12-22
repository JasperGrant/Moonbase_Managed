// A small GLB writer for the export: only what this game uses, written for the importer in Assets/Moonbase/Editor/MoonGlbImporter.cs.
//   - canvas textures are embedded (JPEG when opaque), bump maps become normal maps
//   - texture repeat and offset are baked into the UVs; Basic materials become KHR_materials_unlit
//   - an InstancedMesh becomes one mesh and a list of places and colours
//   - geometry.userData.morphs ([{ position, normal }]) become morph targets: the poses of one movement, in order
//   - what glTF cannot say about a material goes in front of its name: Add| additive, Tone| unlit but tone mapped, Lift| drawn just over the surface under it
import * as THREE from 'three';

const MAX = 1024;
const lin = c => [c.r, c.g, c.b]; // THREE.Color is linear inside
const isHidden = m => m.visible === false;
const empty = o => o.isMesh && o.name === '' && !o.children.length && !Array.isArray(o.material) && isHidden(o.material); // a pointing target of the web page

export async function toGLB(root) {
  const J = { asset: { version: '2.0', generator: 'moonbase unity export' }, scene: 0, scenes: [{ nodes: [] }], nodes: [], meshes: [], materials: [], textures: [], images: [], samplers: [{ magFilter: 9729, minFilter: 9987, wrapS: 10497, wrapT: 10497 }], accessors: [], bufferViews: [], buffers: [{}], extensionsUsed: ['KHR_materials_unlit'] };
  const parts = []; let size = 0;
  const pad = () => { const n = (4 - size % 4) % 4; if (n) { parts.push(new Uint8Array(n)); size += n; } };
  const view = (bytes, target) => { pad(); J.bufferViews.push({ buffer: 0, byteOffset: size, byteLength: bytes.byteLength, ...(target ? { target } : {}) }); parts.push(new Uint8Array(bytes.buffer, bytes.byteOffset, bytes.byteLength)); size += bytes.byteLength; return J.bufferViews.length - 1; };
  const acc = (arr, type, comp, target, box) => {
    const n = { SCALAR: 1, VEC2: 2, VEC3: 3, VEC4: 4 }[type], a = { bufferView: view(arr, target), componentType: comp, count: arr.length / n, type };
    if (box) { a.min = Array(n).fill(Infinity); a.max = Array(n).fill(-Infinity); for (let i = 0; i < arr.length; i++) { const k = i % n; if (arr[i] < a.min[k]) a.min[k] = arr[i]; if (arr[i] > a.max[k]) a.max[k] = arr[i]; } }
    J.accessors.push(a); return J.accessors.length - 1;
  };

  // ---------- textures ----------
  const pixels = new Map();
  function canvasOf(tex) {
    if (pixels.has(tex)) return pixels.get(tex);
    const img = tex.image, k = Math.min(1, MAX / Math.max(img.width, img.height));
    const c = document.createElement('canvas'); c.width = Math.max(1, Math.round(img.width * k)); c.height = Math.max(1, Math.round(img.height * k));
    c.getContext('2d', { willReadFrequently: true }).drawImage(img, 0, 0, c.width, c.height);
    pixels.set(tex, c); return c;
  }
  const texIds = new Map();
  async function addTexture(key, canvas, alpha) {
    if (texIds.has(key)) return texIds.get(key);
    const blob = await new Promise(r => canvas.toBlob(r, alpha ? 'image/png' : 'image/jpeg', 0.88));
    J.images.push({ bufferView: view(new Uint8Array(await blob.arrayBuffer())), mimeType: blob.type });
    J.textures.push({ source: J.images.length - 1, sampler: 0 });
    texIds.set(key, J.textures.length - 1); return J.textures.length - 1;
  }
  const hasAlpha = c => { const d = c.getContext('2d').getImageData(0, 0, c.width, c.height).data; for (let i = 3; i < d.length; i += 4) if (d[i] < 250) return true; return false; };
  // Height (a grey picture) to a tangent-space normal map. `rise` is the slope of one full step of grey per texel.
  function normalFrom(tex, rise) {
    const src = canvasOf(tex), w = src.width, h = src.height, d = src.getContext('2d').getImageData(0, 0, w, h).data;
    const c = document.createElement('canvas'); c.width = w; c.height = h;
    const g = c.getContext('2d'), out = g.createImageData(w, h), H = (x, y) => d[(((y + h) % h) * w + (x + w) % w) * 4 + 1] / 255;
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
      const dx = (H(x + 1, y) - H(x - 1, y)) / 2 * rise, dy = (H(x, y + 1) - H(x, y - 1)) / 2 * rise, n = 1 / Math.hypot(dx, dy, 1), i = (y * w + x) * 4;
      out.data[i] = (-dx * n * 0.5 + 0.5) * 255; out.data[i + 1] = (dy * n * 0.5 + 0.5) * 255; out.data[i + 2] = (n * 0.5 + 0.5) * 255; out.data[i + 3] = 255;
    }
    g.putImageData(out, 0, 0); return c;
  }

  // ---------- materials ----------
  const matIds = new Map();
  async function material(m, geo) {
    const metres = m.bumpMap ? uvScale(geo, m.bumpMap) : 0; // how many metres one repeat of the bump covers on this mesh
    const key = m.uuid + (metres ? '|' + Math.round(Math.log2(metres) * 2) : '');
    if (matIds.has(key)) return matIds.get(key);
    const basic = m.isMeshBasicMaterial || m.isLineBasicMaterial, lambert = m.isMeshLambertMaterial;
    const o = { name: (m.blending === THREE.AdditiveBlending ? 'Add|' : '') + (basic && m.toneMapped !== false ? 'Tone|' : '') + (m.polygonOffset ? 'Lift|' : '') + (m.name || (basic ? 'Unlit' : 'Lit')), pbrMetallicRoughness: { baseColorFactor: [...lin(m.color), m.opacity ?? 1], metallicFactor: basic || lambert ? 0 : m.metalness, roughnessFactor: basic || lambert ? 1 : m.roughness }, doubleSided: m.side === THREE.DoubleSide };
    let alpha = false;
    if (m.map?.image) { const c = canvasOf(m.map); alpha = m.transparent && hasAlpha(c); o.pbrMetallicRoughness.baseColorTexture = { index: await addTexture(m.map.uuid + alpha, c, alpha) }; }
    if (m.bumpMap?.image) {
      const rise = m.bumpScale * canvasOf(m.bumpMap).width / Math.max(0.02, metres);
      o.normalTexture = { index: await addTexture(m.bumpMap.uuid + key, normalFrom(m.bumpMap, Math.min(6, rise)), false) };
    } else if (m.normalMap?.image) o.normalTexture = { index: await addTexture(m.normalMap.uuid, canvasOf(m.normalMap), false), scale: m.normalScale.x };
    if (m.emissive && m.emissive.getHex()) o.emissiveFactor = lin(m.emissive).map(v => Math.min(1, v * m.emissiveIntensity));
    if (m.transparent) o.alphaMode = 'BLEND'; else if (m.alphaTest) { o.alphaMode = 'MASK'; o.alphaCutoff = m.alphaTest; }
    if (basic) o.extensions = { KHR_materials_unlit: {} };
    J.materials.push(o); matIds.set(key, J.materials.length - 1); return J.materials.length - 1;
  }
  // Metres covered by one repeat of a texture on a mesh, from the area of its triangles in space and in UV.
  function uvScale(geo, tex) {
    const p = geo.attributes.position, uv = geo.attributes.uv, ix = geo.index; if (!uv) return 1;
    let A = 0, U = 0; const a = new THREE.Vector3(), b = new THREE.Vector3(), c = new THREE.Vector3(), n = ix ? ix.count : p.count, step = Math.max(3, Math.floor(n / 900) * 3);
    for (let i = 0; i + 2 < n; i += step) {
      const [x, y, z] = [0, 1, 2].map(k => ix ? ix.getX(i + k) : i + k);
      a.fromBufferAttribute(p, x); b.fromBufferAttribute(p, y).sub(a); c.fromBufferAttribute(p, z).sub(a);
      A += b.cross(c).length();
      U += Math.abs((uv.getX(y) - uv.getX(x)) * (uv.getY(z) - uv.getY(x)) - (uv.getX(z) - uv.getX(x)) * (uv.getY(y) - uv.getY(x))) * tex.repeat.x * tex.repeat.y;
    }
    return U > 1e-9 ? Math.sqrt(A / U) : 1;
  }

  // ---------- geometry ----------
  const floats = (at, n) => { const f = new Float32Array(at.count * n); for (let i = 0; i < at.count; i++) for (let k = 0; k < n; k++) f[i * n + k] = at.getComponent(i, k); return f; };
  async function primitive(geo, m, group) {
    const p = floats(geo.attributes.position, 3);
    const attributes = { POSITION: acc(p, 'VEC3', 5126, 34962, true) };
    if (!m.isLineBasicMaterial) {
      if (!geo.attributes.normal) geo.computeVertexNormals();
      const nn = floats(geo.attributes.normal, 3);
      for (let i = 0; i < nn.length; i += 3) { const l = Math.hypot(nn[i], nn[i + 1], nn[i + 2]) || 1; nn[i] /= l; nn[i + 1] /= l; nn[i + 2] /= l; if (!nn[i] && !nn[i + 1] && !nn[i + 2]) nn[i + 1] = 1; }
      attributes.NORMAL = acc(nn, 'VEC3', 5126, 34962);
    }
    const tex = m.map || m.bumpMap || m.normalMap;
    if (tex && geo.attributes.uv) {
      const uv = floats(geo.attributes.uv, 2); tex.updateMatrix(); const v = new THREE.Vector2();
      for (let i = 0; i < uv.length; i += 2) { v.set(uv[i], uv[i + 1]).applyMatrix3(tex.matrix); uv[i] = v.x; uv[i + 1] = tex.flipY ? 1 - v.y : v.y; }
      attributes.TEXCOORD_0 = acc(uv, 'VEC2', 5126, 34962);
    }
    const col = m.vertexColors && geo.attributes.color ? floats(geo.attributes.color, 3) : null;
    if (col) attributes.COLOR_0 = acc(col, 'VEC3', 5126, 34962);
    const out = { attributes, material: await material(m, geo) };
    if (m.isLineBasicMaterial) out.mode = 3;
    let ix = geo.index ? Array.from(geo.index.array) : null;
    if (group) ix = (ix || [...Array(geo.attributes.position.count).keys()]).slice(group.start, group.start + group.count);
    if (ix) out.indices = geo.attributes.position.count > 65535 ? acc(new Uint32Array(ix), 'SCALAR', 5125, 34963) : acc(new Uint16Array(ix), 'SCALAR', 5123, 34963);
    if (geo.userData.morphs) out.targets = geo.userData.morphs.map(t => ({ POSITION: acc(t.position, 'VEC3', 5126, 34962, true), NORMAL: acc(t.normal, 'VEC3', 5126, 34962) }));
    return out;
  }
  const meshIds = new Map();
  async function meshOf(o) {
    const mats = Array.isArray(o.material) ? o.material : [o.material], key = o.geometry.uuid + mats.map(m => m.uuid).join();
    if (meshIds.has(key)) return meshIds.get(key);
    const primitives = [];
    if (mats.length > 1) for (const g of o.geometry.groups) { if (!isHidden(mats[g.materialIndex])) primitives.push(await primitive(o.geometry, mats[g.materialIndex], g)); }
    else primitives.push(await primitive(o.geometry, mats[0]));
    J.meshes.push({ primitives, ...(o.geometry.userData.morphs ? { weights: o.geometry.userData.morphs.map(() => 0) } : {}) });
    meshIds.set(key, J.meshes.length - 1); return J.meshes.length - 1;
  }
  // The copies of an InstancedMesh: one shape and a list of places (EXT_mesh_gpu_instancing, with a colour each).
  // The Unity importer bakes them into tiles of ground, so that they can be culled.
  function instances(im) {
    const n = im.count, T = new Float32Array(n * 3), R = new Float32Array(n * 4), S = new Float32Array(n * 3), C = new Float32Array(n * 3).fill(1), m4 = new THREE.Matrix4(), c = new THREE.Color(), t = new THREE.Vector3(), q = new THREE.Quaternion(), k = new THREE.Vector3();
    for (let i = 0; i < n; i++) {
      im.getMatrixAt(i, m4); m4.decompose(t, q, k); t.toArray(T, i * 3); q.toArray(R, i * 4); k.toArray(S, i * 3);
      if (im.instanceColor) { im.getColorAt(i, c); c.toArray(C, i * 3); }
    }
    if (!J.extensionsUsed.includes('EXT_mesh_gpu_instancing')) J.extensionsUsed.push('EXT_mesh_gpu_instancing');
    return { EXT_mesh_gpu_instancing: { attributes: { TRANSLATION: acc(T, 'VEC3', 5126), ROTATION: acc(R, 'VEC4', 5126), SCALE: acc(S, 'VEC3', 5126), _COLOR_0: acc(C, 'VEC3', 5126) } } };
  }

  // ---------- nodes ----------
  const v = [new THREE.Vector3(), new THREE.Quaternion(), new THREE.Vector3()];
  async function node(o) {
    if (empty(o) || o.isLight || o.isSprite || o.isPoints || o.userData.skip || o.isCamera) return -1;
    o.updateMatrix(); o.matrix.decompose(...v);
    const j = { name: o.name || 'n', translation: v[0].toArray(), rotation: v[1].toArray(), scale: v[2].toArray() };
    if (o.isInstancedMesh) { if (o.count) { j.mesh = await meshOf(o); j.extensions = instances(o); } }
    else if ((o.isMesh || o.isLine) && !o.material.isShaderMaterial && !(Array.isArray(o.material) ? o.material.every(isHidden) : isHidden(o.material))) j.mesh = await meshOf(o);
    for (const c of o.children) { const k = await node(c); if (k >= 0) (j.children ||= []).push(k); }
    J.nodes.push(j); return J.nodes.length - 1;
  }
  J.scenes[0].nodes = [await node(root)];
  pad(); J.buffers[0].byteLength = size;
  for (const k of ['textures', 'images', 'materials', 'meshes']) if (!J[k].length) delete J[k];
  if (!J.textures) delete J.samplers;
  const js = new TextEncoder().encode(JSON.stringify(J)), jl = js.length + (4 - js.length % 4) % 4, total = 12 + 8 + jl + 8 + size, out = new Uint8Array(total), dv = new DataView(out.buffer);
  dv.setUint32(0, 0x46546C67, true); dv.setUint32(4, 2, true); dv.setUint32(8, total, true); dv.setUint32(12, jl, true); dv.setUint32(16, 0x4E4F534A, true);
  out.fill(32, 20, 20 + jl); out.set(js, 20); dv.setUint32(20 + jl, size, true); dv.setUint32(24 + jl, 0x004E4942, true);
  let at = 28 + jl; for (const p of parts) { out.set(p, at); at += p.length; }
  let tris = 0; for (const m of J.meshes || []) for (const q of m.primitives) tris += (q.indices !== undefined ? J.accessors[q.indices].count : J.accessors[q.attributes.POSITION].count) / 3;
  return { bytes: out, tris: Math.round(tris), meshes: J.meshes?.length || 0, materials: J.materials?.length || 0, images: J.images?.length || 0 };
}
