// Shared art helpers for the table scene: procedural textures and geometry. No game logic.
import * as THREE from 'three';
import { mergeVertices } from 'three/examples/jsm/utils/BufferGeometryUtils.js';

const V = (x, y, z) => new THREE.Vector3(x, y, z);
const rad = (d) => (d * Math.PI) / 180;
const clamp01 = (x) => Math.min(1, Math.max(0, x));
const sm = (x) => { x = clamp01(x); return x * x * (3 - 2 * x); };
const smt = (x) => { x = clamp01(x); return x * x * x * (x * (x * 6 - 15) + 10); };

// Deterministic noise for textures
let seed = 7;
const rnd = () => { seed = (seed * 16807) % 2147483647; return (seed - 1) / 2147483646; };

function canvasTex(w, h, draw, srgb = true) {
  const cv = document.createElement('canvas');
  cv.width = w; cv.height = h;
  draw(cv.getContext('2d'), w, h);
  const t = new THREE.CanvasTexture(cv);
  if (srgb) t.colorSpace = THREE.SRGBColorSpace;
  t.anisotropy = 8;
  return t;
}

// ---------- Textures ----------
function woodTextures() {
  const draw = (g, w, h, rough) => {
    g.fillStyle = rough ? '#8a8a8a' : '#5b3a24';
    g.fillRect(0, 0, w, h);
    const planks = 7;
    for (let p = 0; p < planks; p++) {
      const y0 = (p * h) / planks;
      const tone = rnd() * 0.25;
      g.fillStyle = rough ? `rgba(255,255,255,${tone * 0.4})` : `rgba(${30 + tone * 60},${18 + tone * 30},${8},${0.35})`;
      g.fillRect(0, y0, w, h / planks);
      for (let i = 0; i < 70; i++) {
        const y = y0 + rnd() * (h / planks);
        g.strokeStyle = rough ? `rgba(0,0,0,${0.1 + rnd() * 0.2})` : `rgba(${20 + rnd() * 40},${10 + rnd() * 20},4,${0.15 + rnd() * 0.35})`;
        g.lineWidth = 0.5 + rnd() * 2.2;
        g.beginPath();
        g.moveTo(0, y);
        for (let x = 0; x <= w; x += 32) g.lineTo(x, y + Math.sin(x * 0.01 + p * 3 + i) * (2 + rnd() * 3));
        g.stroke();
      }
      g.fillStyle = rough ? 'rgba(255,255,255,0.6)' : 'rgba(10,5,2,0.85)';
      g.fillRect(0, y0, w, 3);
    }
  };
  return { map: canvasTex(1024, 1024, (g, w, h) => { seed = 11; draw(g, w, h, false); }), rough: canvasTex(1024, 1024, (g, w, h) => { seed = 11; draw(g, w, h, true); }, false) };
}

function stoneTextures() {
  const draw = (g, w, h, rough) => {
    g.fillStyle = rough ? '#333' : '#0c0e1a';
    g.fillRect(0, 0, w, h);
    const n = 6;
    const s = w / n;
    for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) {
      const off = (r % 2) * s * 0.5;
      const x = c * s + off, y = r * s;
      const t = rnd();
      g.fillStyle = rough ? `rgb(${150 + t * 80},${150 + t * 80},${150 + t * 80})` : `rgb(${30 + t * 16},${33 + t * 16},${52 + t * 18})`;
      const pad = 5;
      const rr = 10;
      const draw1 = (xx) => {
        g.beginPath();
        g.roundRect(xx + pad, y + pad, s - pad * 2, s - pad * 2, rr);
        g.fill();
      };
      draw1(x); if (x + s > w) draw1(x - w);
      for (let k = 0; k < 40; k++) {
        g.fillStyle = rough ? `rgba(255,255,255,${rnd() * 0.15})` : `rgba(0,0,0,${rnd() * 0.18})`;
        g.beginPath();
        g.arc(x + pad + rnd() * (s - pad * 2), y + pad + rnd() * (s - pad * 2), 2 + rnd() * 9, 0, Math.PI * 2);
        g.fill();
      }
    }
  };
  const map = canvasTex(1024, 1024, (g, w, h) => { seed = 3; draw(g, w, h, false); });
  const rough = canvasTex(1024, 1024, (g, w, h) => { seed = 3; draw(g, w, h, true); }, false);
  [map, rough].forEach((t) => { t.wrapS = t.wrapT = THREE.RepeatWrapping; });
  return { map, rough };
}

function rugTexture() {
  return canvasTex(1024, 1024, (g, w, h) => {
    const cx = w / 2, cy = h / 2;
    const ring = (r, c) => { g.fillStyle = c; g.beginPath(); g.arc(cx, cy, r, 0, Math.PI * 2); g.fill(); };
    ring(512, '#2a1420');
    ring(490, '#7a3a2a');
    ring(470, '#2a1420');
    // diamond border
    for (let i = 0; i < 64; i++) {
      const a = (i / 64) * Math.PI * 2;
      g.save(); g.translate(cx + Math.cos(a) * 430, cy + Math.sin(a) * 430); g.rotate(a);
      g.fillStyle = i % 2 ? '#c8893f' : '#3b5a6a';
      g.beginPath(); g.moveTo(-18, 0); g.lineTo(0, -12); g.lineTo(18, 0); g.lineTo(0, 12); g.closePath(); g.fill();
      g.restore();
    }
    ring(395, '#1f2540');
    ring(380, '#3a1c2a');
    ring(372, '#24203a');
    // fibre noise
    seed = 21;
    for (let i = 0; i < 24000; i++) {
      g.fillStyle = `rgba(${rnd() > 0.5 ? 255 : 0},${rnd() > 0.5 ? 220 : 0},${200},${rnd() * 0.05})`;
      g.fillRect(rnd() * w, rnd() * h, 2, 2);
    }
  });
}

function skyTexture() {
  return canvasTex(512, 1024, (g, w, h) => {
    const gr = g.createLinearGradient(0, 0, 0, h);
    gr.addColorStop(0, '#0a1030');
    gr.addColorStop(0.55, '#1a2a5a');
    gr.addColorStop(1, '#2a3f78');
    g.fillStyle = gr; g.fillRect(0, 0, w, h);
    const mx = w * 0.62, my = h * 0.3;
    const halo = g.createRadialGradient(mx, my, 10, mx, my, 330);
    halo.addColorStop(0, 'rgba(220,230,255,0.9)');
    halo.addColorStop(0.25, 'rgba(160,180,255,0.35)');
    halo.addColorStop(1, 'rgba(120,140,255,0)');
    g.fillStyle = halo; g.fillRect(0, 0, w, h);
    g.fillStyle = '#fbf6e6'; g.beginPath(); g.arc(mx, my, 70, 0, Math.PI * 2); g.fill();
    g.fillStyle = 'rgba(200,195,180,0.5)';
    [[-20, -14, 14], [18, 10, 10], [-6, 26, 8], [24, -24, 6]].forEach((c) => { g.beginPath(); g.arc(mx + c[0], my + c[1], c[2], 0, Math.PI * 2); g.fill(); });
    seed = 5;
    for (let i = 0; i < 160; i++) {
      g.fillStyle = `rgba(255,255,255,${0.3 + rnd() * 0.7})`;
      const r = rnd() * 1.8 + 0.4;
      g.beginPath(); g.arc(rnd() * w, rnd() * h * 0.8, r, 0, Math.PI * 2); g.fill();
    }
    // distant rooftops
    g.fillStyle = '#060814';
    g.beginPath(); g.moveTo(0, h);
    let x = 0;
    while (x < w) { const bw = 40 + rnd() * 70; const bh = 80 + rnd() * 140; g.lineTo(x, h - bh); g.lineTo(x + bw * 0.5, h - bh - 40); g.lineTo(x + bw, h - bh); x += bw; }
    g.lineTo(w, h); g.closePath(); g.fill();
    for (let i = 0; i < 9; i++) { g.fillStyle = 'rgba(255,190,110,0.9)'; g.fillRect(rnd() * w, h - 40 - rnd() * 120, 6, 9); }
  });
}

// The same view by day: a clear sky with a low sun and a few clouds over the rooftops, the windows unlit.
function daySkyTexture() {
  return canvasTex(512, 1024, (g, w, h) => {
    const gr = g.createLinearGradient(0, 0, 0, h);
    gr.addColorStop(0, '#3f7fd0');
    gr.addColorStop(0.55, '#7fb2ea');
    gr.addColorStop(1, '#cfe3f2');
    g.fillStyle = gr; g.fillRect(0, 0, w, h);
    const sx = w * 0.62, sy = h * 0.3;
    const halo = g.createRadialGradient(sx, sy, 10, sx, sy, 360);
    halo.addColorStop(0, 'rgba(255,250,225,1)');
    halo.addColorStop(0.2, 'rgba(255,236,180,0.55)');
    halo.addColorStop(1, 'rgba(255,230,170,0)');
    g.fillStyle = halo; g.fillRect(0, 0, w, h);
    g.fillStyle = '#fffbea'; g.beginPath(); g.arc(sx, sy, 62, 0, Math.PI * 2); g.fill();
    seed = 11;
    // soft clouds: clusters of overlapping puffs
    for (let c = 0; c < 6; c++) {
      const cx = rnd() * w, cy = h * (0.12 + rnd() * 0.5), n = 5 + Math.floor(rnd() * 4);
      for (let i = 0; i < n; i++) {
        const r = 22 + rnd() * 30;
        const px = cx + (i - n / 2) * r * 0.9, py = cy + (rnd() - 0.5) * r * 0.6;
        const cg = g.createRadialGradient(px, py, 2, px, py, r);
        cg.addColorStop(0, 'rgba(255,255,255,0.85)'); cg.addColorStop(1, 'rgba(255,255,255,0)');
        g.fillStyle = cg; g.beginPath(); g.arc(px, py, r, 0, Math.PI * 2); g.fill();
      }
    }
    // the same rooftops as at night (same seed), in daylight
    seed = 5;
    for (let i = 0; i < 160 * 4; i++) rnd();                 // skip the night sky's stars
    g.fillStyle = '#4a5068';
    g.beginPath(); g.moveTo(0, h);
    let x = 0;
    while (x < w) { const bw = 40 + rnd() * 70; const bh = 80 + rnd() * 140; g.lineTo(x, h - bh); g.lineTo(x + bw * 0.5, h - bh - 40); g.lineTo(x + bw, h - bh); x += bw; }
    g.lineTo(w, h); g.closePath(); g.fill();
  });
}

function cardTextures(kind) {
  const W = 512, H = 736;
  const pattern = (g, foil) => {
    const gold = foil ? '#ffffff' : '#d9a85a';
    g.strokeStyle = gold; g.fillStyle = gold;
    g.lineWidth = 5; g.beginPath(); g.roundRect(26, 26, W - 52, H - 52, 26); g.stroke();
    g.lineWidth = 2; g.beginPath(); g.roundRect(44, 44, W - 88, H - 88, 18); g.stroke();
    // corner flourishes
    [[60, 60, 0], [W - 60, 60, 1], [60, H - 60, 3], [W - 60, H - 60, 2]].forEach(([x, y, q]) => {
      g.beginPath(); g.arc(x, y, 30, rad(q * 90), rad(q * 90 + 90)); g.stroke();
      g.beginPath(); g.arc(x, y, 6, 0, Math.PI * 2); g.fill();
    });
  };
  if (kind === 'back') {
    const draw = (g, foil) => {
      g.fillStyle = foil ? '#000' : '#141a36';
      g.fillRect(0, 0, W, H);
      if (!foil) {
        seed = 9;
        for (let i = 0; i < 260; i++) { g.fillStyle = `rgba(160,170,255,${rnd() * 0.12})`; g.beginPath(); g.arc(rnd() * W, rnd() * H, rnd() * 3, 0, Math.PI * 2); g.fill(); }
      }
      pattern(g, foil);
      const cx = W / 2, cy = H / 2;
      const gold = foil ? '#fff' : '#e3b468';
      // sun-ray ring
      g.strokeStyle = gold; g.lineWidth = 3;
      for (let i = 0; i < 36; i++) {
        const a = (i / 36) * Math.PI * 2;
        const r0 = 110, r1 = i % 2 ? 140 : 160;
        g.beginPath(); g.moveTo(cx + Math.cos(a) * r0, cy + Math.sin(a) * r0); g.lineTo(cx + Math.cos(a) * r1, cy + Math.sin(a) * r1); g.stroke();
      }
      g.lineWidth = 4; g.beginPath(); g.arc(cx, cy, 98, 0, Math.PI * 2); g.stroke();
      // crescent
      g.fillStyle = gold; g.beginPath(); g.arc(cx, cy, 74, 0, Math.PI * 2); g.fill();
      g.fillStyle = foil ? '#000' : '#141a36'; g.beginPath(); g.arc(cx + 30, cy - 22, 66, 0, Math.PI * 2); g.fill();
      // small stars
      g.fillStyle = gold;
      [[cx, 120], [cx, H - 120], [110, cy], [W - 110, cy]].forEach(([x, y]) => {
        g.beginPath(); for (let k = 0; k < 8; k++) { const a = (k / 8) * Math.PI * 2; const r = k % 2 ? 6 : 18; g.lineTo(x + Math.cos(a) * r, y + Math.sin(a) * r); } g.closePath(); g.fill();
      });
    };
    return {
      map: canvasTex(W, H, (g) => draw(g, false)),
      metal: canvasTex(W, H, (g) => draw(g, true), false),
    };
  }
  // face: the Seer (an eye)
  const draw = (g, foil) => {
    if (foil) { g.fillStyle = '#000'; g.fillRect(0, 0, W, H); }
    else {
      const gr = g.createRadialGradient(W / 2, H / 2, 40, W / 2, H / 2, 480);
      gr.addColorStop(0, '#f6eed8'); gr.addColorStop(1, '#d9c9a2');
      g.fillStyle = gr; g.fillRect(0, 0, W, H);
      seed = 13;
      for (let i = 0; i < 9000; i++) { g.fillStyle = `rgba(90,60,20,${rnd() * 0.05})`; g.fillRect(rnd() * W, rnd() * H, 2, 2); }
    }
    pattern(g, foil);
    const cx = W / 2, cy = H / 2;
    const gold = foil ? '#fff' : '#b9862f';
    g.strokeStyle = gold; g.lineWidth = 3;
    for (let i = 0; i < 48; i++) {
      const a = (i / 48) * Math.PI * 2;
      const r1 = i % 2 ? 175 : 205;
      g.beginPath(); g.moveTo(cx + Math.cos(a) * 128, cy + Math.sin(a) * 128); g.lineTo(cx + Math.cos(a) * r1, cy + Math.sin(a) * r1); g.stroke();
    }
    g.lineWidth = 12;
    g.strokeStyle = foil ? '#fff' : '#2a2140';
    g.beginPath(); g.moveTo(cx - 140, cy); g.quadraticCurveTo(cx, cy - 120, cx + 140, cy); g.quadraticCurveTo(cx, cy + 120, cx - 140, cy); g.stroke();
    g.fillStyle = foil ? '#fff' : '#c9963c'; g.beginPath(); g.arc(cx, cy, 52, 0, Math.PI * 2); g.fill();
    g.fillStyle = foil ? '#000' : '#1b1630'; g.beginPath(); g.arc(cx, cy, 24, 0, Math.PI * 2); g.fill();
    g.fillStyle = foil ? '#000' : '#fff8e0'; g.beginPath(); g.arc(cx - 12, cy - 14, 8, 0, Math.PI * 2); g.fill();
  };
  return {
    map: canvasTex(W, H, (g) => draw(g, false)),
    metal: canvasTex(W, H, (g) => draw(g, true), false),
  };
}

function softSprite() {
  return canvasTex(128, 128, (g, w) => {
    const gr = g.createRadialGradient(w / 2, w / 2, 0, w / 2, w / 2, w / 2);
    gr.addColorStop(0, 'rgba(255,255,255,1)');
    gr.addColorStop(0.25, 'rgba(255,255,255,0.55)');
    gr.addColorStop(1, 'rgba(255,255,255,0)');
    g.fillStyle = gr; g.fillRect(0, 0, w, w);
  });
}

// ---------- Geometry helpers ----------
function lathe(profile, segs, folds = 0, amp = 0, phase = 0) {
  let g = new THREE.LatheGeometry(profile.map((p) => new THREE.Vector2(p[0], p[1])), segs);
  let ymax = 0;
  profile.forEach((p) => { ymax = Math.max(ymax, p[1]); });
  const pos = g.attributes.position;
  const v = new THREE.Vector3();
  for (let i = 0; i < pos.count; i++) {
    v.fromBufferAttribute(pos, i);
    const r = Math.hypot(v.x, v.z);
    if (r < 1e-4) continue;
    const th = Math.atan2(v.z, v.x);
    const h = Math.min(1, Math.max(0, v.y / ymax));
    const k = folds ? amp * Math.pow(1 - h, 1.4) * (Math.sin(folds * th + phase) + 0.4 * Math.sin((folds * 2 + 1) * th + 1.3 + phase)) : 0;
    const nr = r * (1 + k);
    pos.setXYZ(i, (v.x * nr) / r, v.y, (v.z * nr) / r);
  }
  g.deleteAttribute('normal');
  g.deleteAttribute('uv');
  g = mergeVertices(g, 1e-4);
  g.computeVertexNormals();
  return g;
}

function bend(g, k, axis = 'z') {
  const pos = g.attributes.position;
  for (let i = 0; i < pos.count; i++) {
    const y = pos.getY(i);
    if (axis === 'z') pos.setZ(i, pos.getZ(i) - k * y * y);
    else pos.setX(i, pos.getX(i) + k * y * y);
  }
  g.computeVertexNormals();
  return g;
}

function roundedRectShape(w, h, r) {
  const s = new THREE.Shape();
  const x = -w / 2, y = -h / 2;
  s.moveTo(x + r, y);
  s.lineTo(x + w - r, y); s.quadraticCurveTo(x + w, y, x + w, y + r);
  s.lineTo(x + w, y + h - r); s.quadraticCurveTo(x + w, y + h, x + w - r, y + h);
  s.lineTo(x + r, y + h); s.quadraticCurveTo(x, y + h, x, y + h - r);
  s.lineTo(x, y + r); s.quadraticCurveTo(x, y, x + r, y);
  return s;
}

function cardFaceGeo(w, h, r) {
  const g = new THREE.ShapeGeometry(roundedRectShape(w, h, r), 8);
  const pos = g.attributes.position, uv = g.attributes.uv;
  for (let i = 0; i < pos.count; i++) uv.setXY(i, (pos.getX(i) + w / 2) / w, (pos.getY(i) + h / 2) / h);
  return g;
}


export { V, rad, clamp01, sm, smt, canvasTex, woodTextures, stoneTextures, rugTexture, skyTexture, daySkyTexture, cardTextures, softSprite, lathe, bend, roundedRectShape, cardFaceGeo };
