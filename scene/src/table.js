// The 3D table: a candlelit room where every seat is a stand-in figure. It draws public information only
// (the same TableView the table screen gets), so it is safe on a shared TV and on every phone.
import * as THREE from 'three';
import { EffectComposer } from 'three/examples/jsm/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/examples/jsm/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/examples/jsm/postprocessing/UnrealBloomPass.js';
import { OutputPass } from 'three/examples/jsm/postprocessing/OutputPass.js';
import { ShaderPass } from 'three/examples/jsm/postprocessing/ShaderPass.js';
import { RoomEnvironment } from 'three/examples/jsm/environments/RoomEnvironment.js';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import * as SkeletonUtils from 'three/examples/jsm/utils/SkeletonUtils.js';
import {
  V, rad, sm, canvasTex, woodTextures, stoneTextures, rugTexture, skyTexture, daySkyTexture, cardTextures, softSprite,
  lathe, roundedRectShape, cardFaceGeo,
} from './art.js';
import { roleName, roleTeam, TEAM_COLOURS } from './text.js';

const TABLE_R = 1.92;
const CARD_R = 1.5;       // seat cards, at the table's full size (they move in with it; see tableScale)

// Outfit tints per seat, so figures are told apart by colour only (never by role).
const TINTS = [
  { vl_vest: '#4a3e33', vl_shirt: '#cfc4a6', vl_pants: '#5f5b3e', vl_cap: '#4b4d45', hair_brown: '#3b2a1e', skin_mid: '#cf9a74' },
  { vl_vest: '#34404e', vl_shirt: '#d8cfb4', vl_pants: '#4a4a3a', vl_cap: '#3a3631', hair_brown: '#1e1612', skin_mid: '#b98262' },
  { vl_vest: '#5a3a2a', vl_shirt: '#b9bfa8', vl_pants: '#55503c', vl_cap: '#55544a', hair_brown: '#6a4a2a', skin_mid: '#d9ab86' },
  { vl_vest: '#3f4a32', vl_shirt: '#e0d6bd', vl_pants: '#3e3b30', vl_cap: '#5a4a3a', hair_brown: '#2a1c14', skin_mid: '#8f5f45' },
  { vl_vest: '#5a2f38', vl_shirt: '#cdc7b8', vl_pants: '#4f4a40', vl_cap: '#3c3f48', hair_brown: '#4a3020', skin_mid: '#c48d6a' },
  { vl_vest: '#2f3a3a', vl_shirt: '#d4c19a', vl_pants: '#5a5040', vl_cap: '#6a5a40', hair_brown: '#1a1410', skin_mid: '#a9714f' },
];

function quality() {
  const touch = (navigator.maxTouchPoints || 0) > 0 || matchMedia('(pointer: coarse)').matches;
  const small = Math.min(screen.width || 9999, screen.height || 9999) < 900;
  return touch && small ? 'low' : 'high';
}

export function mountTable(canvas, opts = {}) {
  const base = opts.base || '/';
  const low = (opts.quality || quality()) === 'low';
  let dprCap = low ? 1.5 : 2;

  // Shadows on unless asked not to (opts.shadows === false, as for a TV): off, nothing is drawn into a shadow map,
  // which on a weak TV is most of each frame's work.
  const shadows = opts.shadows !== false;
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: false, powerPreference: 'high-performance' });
  renderer.shadowMap.enabled = shadows;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 0.95;
  renderer.outputColorSpace = THREE.SRGBColorSpace;

  const scene = new THREE.Scene();
  scene.background = new THREE.Color('#05060d');
  scene.fog = new THREE.FogExp2('#070915', 0.045);
  const pmrem = new THREE.PMREMGenerator(renderer);
  scene.environment = pmrem.fromScene(new RoomEnvironment(), 0.04).texture;
  scene.environmentIntensity = 0.15;
  const camera = new THREE.PerspectiveCamera(32, 16 / 9, 0.1, 80);

  const mesh = (g, m, parent, x = 0, y = 0, z = 0) => {
    const o = new THREE.Mesh(g, m); o.position.set(x, y, z); o.castShadow = true; o.receiveShadow = true;
    (parent || scene).add(o); return o;
  };
  const fabric = (c, sheen = '#ffffff') => new THREE.MeshPhysicalMaterial({ color: c, roughness: 0.82, sheen: 1, sheenColor: new THREE.Color(sheen), sheenRoughness: 0.35 });
  const brass = new THREE.MeshPhysicalMaterial({ color: '#d6a24a', metalness: 1, roughness: 0.28 });

  // ---------- Room ----------
  const stone = stoneTextures(); stone.map.repeat.set(5, 5); stone.rough.repeat.set(5, 5);
  const floorMat = new THREE.MeshPhysicalMaterial({ map: stone.map, roughnessMap: stone.rough, roughness: 1, color: '#9aa0c0' });
  mesh(new THREE.CircleGeometry(16, 96), floorMat).rotation.x = -Math.PI / 2;
  mesh(new THREE.CircleGeometry(4.4, 128), new THREE.MeshPhysicalMaterial({ map: rugTexture(), roughness: 1, sheen: 1, sheenColor: new THREE.Color('#ffb080'), sheenRoughness: 0.8 }), null, 0, 0.006, 0).rotation.x = -Math.PI / 2;
  const wallTex = stoneTextures(); wallTex.map.repeat.set(10, 3); wallTex.rough.repeat.set(10, 3);
  const wall = mesh(new THREE.CylinderGeometry(12, 12, 10, 96, 1, true), new THREE.MeshPhysicalMaterial({ map: wallTex.map, roughnessMap: wallTex.rough, color: '#7078a0', side: THREE.BackSide }), null, 0, 5, 0);
  wall.castShadow = false;
  const winW = 3.2, winH = 4.6, winY = 0.9, winZ = -11.85;
  const arch = new THREE.Shape();
  arch.moveTo(-winW / 2, 0); arch.lineTo(winW / 2, 0); arch.lineTo(winW / 2, winH - winW / 2);
  arch.absarc(0, winH - winW / 2, winW / 2, 0, Math.PI, false); arch.lineTo(-winW / 2, 0);
  const archGeo = new THREE.ShapeGeometry(arch, 48);
  { const p = archGeo.attributes.position, uv = archGeo.attributes.uv; for (let i = 0; i < p.count; i++) uv.setXY(i, (p.getX(i) + winW / 2) / winW, p.getY(i) / winH); }
  const sky = new THREE.Mesh(archGeo, new THREE.MeshBasicMaterial({ map: skyTexture(), toneMapped: false, fog: false, color: new THREE.Color(1.6, 1.6, 1.8) }));
  sky.position.set(0, winY, winZ); scene.add(sky);
  // By day (talk, vote, dawn) the day sky fades in over the night one.
  const daySky = new THREE.Mesh(archGeo, new THREE.MeshBasicMaterial({ map: daySkyTexture(), toneMapped: false, fog: false, transparent: true, opacity: 0, color: new THREE.Color(0.92, 0.92, 0.92) }));
  daySky.position.set(0, winY, winZ + 0.01); scene.add(daySky);
  const frameMat = new THREE.MeshPhysicalMaterial({ color: '#0d0f1c', roughness: 0.7 });
  [[0, winH / 2 - 0.3, 0.06, winH - 0.6], [0, 1.6, winW, 0.07], [0, 3.0, winW, 0.07]].forEach(([x, y, w, h]) => mesh(new THREE.BoxGeometry(w, h, 0.1), frameMat, null, x, winY + y, winZ + 0.05));
  const archFrame = new THREE.Shape();
  archFrame.moveTo(-winW / 2 - 0.3, -0.25); archFrame.lineTo(winW / 2 + 0.3, -0.25); archFrame.lineTo(winW / 2 + 0.3, winH - winW / 2);
  archFrame.absarc(0, winH - winW / 2, winW / 2 + 0.3, 0, Math.PI, false); archFrame.closePath(); archFrame.holes.push(arch);
  mesh(new THREE.ExtrudeGeometry(archFrame, { depth: 0.35, bevelEnabled: true, bevelSize: 0.04, bevelThickness: 0.04, curveSegments: 40 }), new THREE.MeshPhysicalMaterial({ color: '#3a3d55', roughness: 0.9 }), null, 0, winY, winZ - 0.1);

  // ---------- Lights ----------
  const hemi = new THREE.HemisphereLight('#5866a8', '#120c10', 0.35); scene.add(hemi);
  const moon = new THREE.DirectionalLight('#9fb4ff', 1.5);
  moon.position.set(0.8, 6.5, -11); moon.target.position.set(0, 0.6, 0.5); scene.add(moon, moon.target);
  moon.castShadow = true; moon.shadow.mapSize.set(low ? 1024 : 2048, low ? 1024 : 2048);
  Object.assign(moon.shadow.camera, { left: -6, right: 6, top: 6, bottom: -6, near: 1, far: 30 });
  moon.shadow.bias = -0.0004; moon.shadow.normalBias = 0.02;
  const fill = new THREE.SpotLight('#ffb070', 5, 18, rad(32), 0.9, 1.2);
  fill.position.set(1.0, 5.5, 6); fill.target.position.set(0, 1.5, -2.2); scene.add(fill, fill.target);
  const roomLight = new THREE.AmbientLight('#e8e4dc', 0); scene.add(roomLight);   // daylight filling the room
  const candle = new THREE.PointLight('#ff9a48', 5, 12, 2); candle.position.set(0, 1.62, 0);
  candle.castShadow = !low; candle.shadow.mapSize.set(1024, 1024); candle.shadow.bias = -0.002; scene.add(candle);
  const holoLight = new THREE.PointLight('#ffc070', 0, 4, 2); holoLight.position.set(0, 2.3, 0.6); scene.add(holoLight);

  // Moonbeam + dust
  const beamFrom = V(0, winY + 2.2, winZ + 0.2), beamTo = V(0.1, 0.9, 0.3);
  const beamLen = beamFrom.distanceTo(beamTo);
  const beamGeo = new THREE.CylinderGeometry(1.25, 3.2, beamLen, 48, 1, true); beamGeo.translate(0, -beamLen / 2, 0);
  const beamMat = new THREE.ShaderMaterial({
    transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, side: THREE.DoubleSide,
    uniforms: { uTime: { value: 0 }, uColor: { value: new THREE.Color('#8ea6ff') }, uStrength: { value: 0.42 } },
    vertexShader: `varying vec3 vN; varying vec3 vV; varying float vH; varying vec3 vP;
      void main(){ vec4 wp = modelMatrix*vec4(position,1.0); vP=position; vH = -position.y/${beamLen.toFixed(3)};
        vN = normalize(normalMatrix*normal); vec4 mv = viewMatrix*wp; vV = normalize(-mv.xyz); gl_Position = projectionMatrix*mv; }`,
    fragmentShader: `uniform float uTime; uniform vec3 uColor; uniform float uStrength; varying vec3 vN; varying vec3 vV; varying float vH; varying vec3 vP;
      void main(){ float f = pow(abs(dot(normalize(vN), normalize(vV))), 2.2);
        float fade = smoothstep(0.0, 0.12, vH) * (1.0 - smoothstep(0.3, 0.85, vH));
        float streak = 0.75 + 0.25*sin(atan(vP.z, vP.x)*9.0 + uTime*0.2) * sin(vP.y*1.3 - uTime*0.15);
        gl_FragColor = vec4(uColor * f * fade * streak * uStrength, 1.0); }`,
  });
  const beam = new THREE.Mesh(beamGeo, beamMat);
  beam.position.copy(beamFrom);
  beam.quaternion.setFromUnitVectors(V(0, -1, 0), beamTo.clone().sub(beamFrom).normalize());
  scene.add(beam);
  const sprite = softSprite();
  const dustN = low ? 120 : 240;
  const dustGeo = new THREE.BufferGeometry();
  const dustPos = new Float32Array(dustN * 3);
  const dustSeed = Array.from({ length: dustN }, () => [Math.random(), Math.random() * Math.PI * 2, Math.sqrt(Math.random()) * (1.1 + Math.random() * 1.8), Math.random()]);
  dustGeo.setAttribute('position', new THREE.BufferAttribute(dustPos, 3));
  scene.add(new THREE.Points(dustGeo, new THREE.PointsMaterial({ map: sprite, size: 0.05, color: '#c9d4ff', transparent: true, opacity: 0.55, depthWrite: false, blending: THREE.AdditiveBlending })));
  const beamDir = beamTo.clone().sub(beamFrom).normalize();

  // ---------- Table ----------
  const wood = woodTextures();
  const woodMat = new THREE.MeshPhysicalMaterial({ color: '#8a7060', map: wood.map, roughnessMap: wood.rough, roughness: 0.9, clearcoat: 0.35, clearcoatRoughness: 0.35 });
  const darkWood = new THREE.MeshPhysicalMaterial({ color: '#3a2416', roughness: 0.55, clearcoat: 0.4, clearcoatRoughness: 0.3 });
  // Modelled at full size (2.0 to the rim) and scaled across (never in height) to fit the people around it.
  const tableG = new THREE.Group(); scene.add(tableG);
  mesh(new THREE.CircleGeometry(TABLE_R, 128), woodMat, tableG, 0, 1.0, 0).rotation.x = -Math.PI / 2;
  mesh(lathe([[1.91, 1.0], [1.97, 0.985], [2.0, 0.95], [1.985, 0.9], [1.92, 0.87], [1.65, 0.85], [0.3, 0.85]], 128), darkWood, tableG);
  mesh(lathe([[0, 0.02], [1.05, 0.02], [1.1, 0.07], [0.9, 0.12], [0.45, 0.2], [0.3, 0.35], [0.36, 0.5], [0.26, 0.62], [0.32, 0.78], [0.55, 0.86], [0, 0.86]], 64), darkWood, tableG);
  mesh(new THREE.RingGeometry(0.86, 1.68, 128), fabric('#16303a', '#4fa3b8'), tableG, 0, 1.003, 0).rotation.x = -Math.PI / 2;
  mesh(new THREE.TorusGeometry(1.695, 0.014, 12, 160), brass, tableG, 0, 1.006, 0).rotation.x = Math.PI / 2;
  mesh(new THREE.TorusGeometry(0.85, 0.012, 12, 120), brass, tableG, 0, 1.006, 0).rotation.x = Math.PI / 2;
  // The candle burns at night and goes out by day, when the window lights the room and a flame would only glare.
  const wax = new THREE.MeshPhysicalMaterial({ color: '#f1e6cc', roughness: 0.45, sheen: 0.4, sheenColor: new THREE.Color('#fff0d0'), emissive: new THREE.Color('#ff9a40'), emissiveIntensity: 0.06 });
  mesh(lathe([[0, 1.0], [0.26, 1.0], [0.3, 1.03], [0.28, 1.05], [0.18, 1.04], [0.14, 1.07], [0.13, 1.1], [0, 1.1]], 48), brass);
  mesh(lathe([[0, 1.1], [0.1, 1.1], [0.102, 1.22], [0.098, 1.29], [0.082, 1.31], [0.0, 1.305]], 40, 7, 0.08), wax);
  const flameCore = new THREE.Mesh(new THREE.SphereGeometry(0.035, 16, 12), new THREE.MeshBasicMaterial({ color: new THREE.Color(4, 3, 1.6), toneMapped: false }));
  flameCore.position.set(0, 1.39, 0); flameCore.scale.set(1, 2.3, 1); scene.add(flameCore);
  const flameGlow = new THREE.Sprite(new THREE.SpriteMaterial({ map: sprite, color: new THREE.Color(1.6, 0.8, 0.3), transparent: true, opacity: 0.9, depthWrite: false, blending: THREE.AdditiveBlending, toneMapped: false }));
  flameGlow.position.set(0, 1.40, 0); flameGlow.scale.set(0.55, 0.75, 1); scene.add(flameGlow);

  // ---------- Cards ----------
  const backT = cardTextures('back');
  const backMat = new THREE.MeshPhysicalMaterial({ map: backT.map, metalnessMap: backT.metal, metalness: 1, roughness: 0.42, clearcoat: 0.35, clearcoatRoughness: 0.35 });
  const edgeMat = new THREE.MeshPhysicalMaterial({ color: '#e9dfc6', roughness: 0.5 });
  const CW = 0.5, CH = 0.72, CT = 0.02;
  const edgeGeo = new THREE.ExtrudeGeometry(roundedRectShape(CW, CH, 0.045), { depth: CT, bevelEnabled: false, curveSegments: 6 });
  edgeGeo.translate(0, 0, -CT / 2);
  const faceGeo = cardFaceGeo(CW, CH, 0.045);
  const blankFace = new THREE.MeshPhysicalMaterial({ color: '#d9c9a2', roughness: 0.5 });
  const faceCache = new Map();
  // A card's face: the role's character (wwwroot/cards, the same picture as the cards in the app) over its name, in
  // the team's colour. The name shows at once; the picture is drawn in when it has loaded.
  const faceFor = (role) => {
    if (!faceCache.has(role)) {
      const col = TEAM_COLOURS[roleTeam(role)];
      const draw = (g, w, h, art) => {
        const gr = g.createRadialGradient(w / 2, h * 0.38, 40, w / 2, h * 0.45, 520);
        gr.addColorStop(0, '#f6eed8'); gr.addColorStop(1, '#d6c49c');
        g.fillStyle = gr; g.fillRect(0, 0, w, h);
        g.strokeStyle = col; g.lineWidth = 14; g.beginPath(); g.roundRect(22, 22, w - 44, h - 44, 26); g.stroke();
        if (art) {
          // Fit inside the space above the name, centred (the picture is already centred on the character's head).
          const top = 60, bottom = h * 0.76, maxW = w - 110, sc = Math.min(maxW / art.width, (bottom - top) / art.height);
          const aw = art.width * sc, ah = art.height * sc;
          g.drawImage(art, (w - aw) / 2, bottom - ah, aw, ah);
        }
        g.fillStyle = '#1b1630'; g.textAlign = 'center'; g.textBaseline = 'middle';
        g.font = '600 54px Georgia, "Iowan Old Style", serif';
        g.fillText(roleName(role), w / 2, h * 0.86, w - 90);
      };
      const map = canvasTex(512, 736, (g, w, h) => draw(g, w, h, null));
      const art = new Image();
      art.onload = () => { draw(map.image.getContext('2d'), map.image.width, map.image.height, art); map.needsUpdate = true; };
      art.src = base + 'cards/' + role.toLowerCase() + '.webp';
      faceCache.set(role, new THREE.MeshPhysicalMaterial({ map, roughness: 0.45, clearcoat: 0.4 }));
    }
    return faceCache.get(role);
  };
  const makeCard = () => {
    const g = new THREE.Group(); g.scale.setScalar(0.52);
    const inner = new THREE.Group(); inner.rotation.x = -Math.PI / 2; g.add(inner);
    mesh(edgeGeo, edgeMat, inner);
    mesh(faceGeo, backMat, inner, 0, 0, CT / 2 + 0.0008);
    const f = mesh(faceGeo, blankFace, inner, 0, 0, -CT / 2 - 0.0008); f.rotation.y = Math.PI;
    scene.add(g);
    return { g, face: f, flip: 0, flipTo: 0, delay: 0, base: V(), yaw: 0 };
  };
  const cardY = 1.0 + CT / 2 + 0.003;

  // ---------- Bone helpers (pose the stand-ins) ----------
  const restQ = new Map();
  const qa = new THREE.Quaternion(), qb = new THREE.Quaternion(), qc = new THREE.Quaternion();
  const wa = V(), wb = V(), wc = V();
  const boneMap = (root) => { const m = {}; root.traverse((o) => { if (o.isBone) m[o.name.replace(/[^a-z]/gi, '').toLowerCase()] = o; }); return m; };
  const resetPose = (B) => { for (const k in B) { const q = restQ.get(B[k]); if (q) B[k].quaternion.copy(q); } };
  function aimBone(bone, child, target) {
    bone.updateWorldMatrix(true, true);
    bone.getWorldPosition(wa); child.getWorldPosition(wb);
    qa.setFromUnitVectors(wb.sub(wa).normalize(), wc.copy(target).sub(wa).normalize());
    bone.getWorldQuaternion(qb); qb.premultiply(qa);
    bone.parent.getWorldQuaternion(qc); bone.quaternion.copy(qc.invert().multiply(qb));
    bone.updateWorldMatrix(false, true);
  }
  function turnBone(bone, axis, ang) {
    bone.updateWorldMatrix(true, false);
    qa.setFromAxisAngle(axis, ang);
    bone.getWorldQuaternion(qb); qb.premultiply(qa);
    bone.parent.getWorldQuaternion(qc); bone.quaternion.copy(qc.invert().multiply(qb));
    bone.updateWorldMatrix(false, true);
  }
  function reachTo(B, sd, P, pole) {
    const up = B['upperarm' + sd], fo = B['forearm' + sd], ha = B['hand' + sd];
    if (!up || !fo || !ha) return;
    up.updateWorldMatrix(true, true);
    const S0 = up.getWorldPosition(V()), E0 = fo.getWorldPosition(V()), H0 = ha.getWorldPosition(V());
    const a = S0.distanceTo(E0), b = E0.distanceTo(H0);
    const dir = P.clone().sub(S0); let d = dir.length(); dir.normalize();
    d = Math.min(Math.max(d, 0.08), a + b - 0.002);
    const cosA = (a * a + d * d - b * b) / (2 * a * d), sinA = Math.sqrt(Math.max(0, 1 - cosA * cosA));
    const bd = pole.clone().addScaledVector(dir, -pole.dot(dir)).normalize();
    aimBone(up, fo, S0.clone().addScaledVector(dir, a * cosA).addScaledVector(bd, a * sinA));
    aimBone(fo, ha, S0.clone().addScaledVector(dir, d));
  }

  // ---------- Stand-ins ----------
  const loader = new GLTFLoader();
  let standin = null;
  loader.load(base + 'scene/standin.glb', (g) => { standin = g.scene; layoutKey = ''; apply(); }, undefined, (e) => console.warn('stand-in failed to load', e));

  // The people at the table are the Villager's looks (a girl, a bearded villager), taking turns by seat. They're
  // sculpted without a skeleton, so they're posed as a whole (see frame()); the stand-in above, which has one, is
  // the fallback if they can't load.
  const FIGURE_H = 1.9;      // tall enough that their shoulders clear the table edge
  const RIM_FULL = 2.0;      // the table's outer edge at full size (see the Table section)
  const LEAN_MAX = 0.12;     // the most a villager leans forward (dead); they stand back far enough for it
  // Room for each person around the table: the widest character, arms out in their pose, is 0.72 as wide as tall.
  const SEAT_W = 0.75 * FIGURE_H;
  let rimR = RIM_FULL;       // the rim as the table is now scaled (layout())
  let ringNow = 2.5;         // how far out the seats are now (layout())
  let looks = null, looksFailed = false;    // [{ scene, animations }] in seat order
  Promise.all([0, 1].map((k) => loader.loadAsync(base + 'models/villager' + (k ? '-' + (k + 1) : '') + '.glb')))
    .then((gs) => { looks = gs; layoutKey = ''; apply(); })
    .catch((e) => { looksFailed = true; layoutKey = ''; apply(); console.warn('villagers failed to load', e); });
  const useStandin = () => !looks && looksFailed && !!standin;
  const figureReady = () => !!looks || useStandin();

  const labels = document.createElement('div');
  labels.className = 'scene-labels';
  (opts.overlay || canvas.parentElement).appendChild(labels);

  let seats = [];         // { root, B, mats, label, card, angle, w: {...} }
  let centers = [];
  let layoutKey = '';
  let view = null;
  let you = opts.you ?? null;
  // Closer in on a phone or computer playing the game (the TV keeps the wide view of the room).
  const zoom = opts.zoom ?? 1;

  function seatAngles(n) {
    const span = Math.min(300, Math.max(0, (n - 1) * 40));
    return Array.from({ length: n }, (_, i) => 270 - span / 2 + (n === 1 ? 0 : (span * i) / (n - 1)));
  }
  // How far out the seats are: just far enough that neighbours never touch.
  function ringR(n) {
    if (n < 2) return 0;
    const step = rad(seatAngles(n)[1] - seatAngles(n)[0]);
    return SEAT_W / (2 * Math.sin(step / 2));
  }
  // The table is as small as it can be (0.82 of full size) until the ring of people needs it bigger, so nobody stands
  // far back from it. 0.5 is a typical person's depth and the room they keep from the rim.
  const tableScale = (n) => Math.min(1, Math.max(0.82, (ringR(n) - 0.5) / RIM_FULL));

  function clearSeats() {
    for (const s of seats) {
      scene.remove(s.root); scene.remove(s.card.g); s.label.remove(); scene.remove(s.lantern); scene.remove(s.ring); scene.remove(s.poof);
      if (s.fig) scene.remove(s.fig.g);
    }
    for (const c of centers) scene.remove(c.g);
    seats = []; centers = [];
  }

  function names(v) {
    if (v.phase === 'Lobby') return v.players.map((p) => p.name);
    return v.seatNames;
  }

  function layout() {
    const list = names(view);
    const key = (looks ? 'v' : useStandin() ? 's' : '-') + view.phase.charAt(0) + '|' + list.join('|');
    if (key === layoutKey) return;
    layoutKey = key;
    clearSeats();
    const n = list.length;
    const angs = seatAngles(n), ts = tableScale(n);
    tableG.scale.set(ts, 1, ts);
    rimR = RIM_FULL * ts;
    const r = Math.max(ringR(n), rimR + 0.5);
    ringNow = r;
    list.forEach((name, i) => {
      const ang = angs[i];
      let root, mixer = null, headY = 1.75, seatAt = r;
      const mats = [];
      if (looks) {
        // One of the villagers, without its plinth, scaled to the table and playing its idle loop.
        const g = looks[i % looks.length];
        const m = SkeletonUtils.clone(g.scene);
        m.traverse((o) => {
          if (/^(Plinth|TeamRing|Moon)/.test(o.name)) o.visible = false;
          if (o.isMesh) {
            o.castShadow = true; o.receiveShadow = true; o.frustumCulled = false;
            o.material = o.material.clone();
            mats.push({ m: o.material, base: o.material.color.clone(), glow: o.material.emissiveIntensity ?? 0, eye: false });
          }
        });
        m.updateMatrixWorld(true);
        const box = new THREE.Box3();
        m.traverse((o) => { if (o.isMesh && shown(o)) box.expandByObject(o); });
        const h = box.isEmpty() ? 1 : Math.max(0.2, box.max.y - box.min.y);
        const sc = FIGURE_H / h;
        m.scale.setScalar(sc);
        if (!box.isEmpty()) m.position.y = -box.min.y * sc;
        root = new THREE.Group(); root.add(m);
        headY = FIGURE_H * 0.92;
        // Stand back from the table by the figure's own depth, so nothing pokes through the rim, even leaning.
        const front = box.isEmpty() ? 0.35 : Math.max(Math.abs(box.min.z), Math.abs(box.max.z)) * sc;
        seatAt = Math.max(ringR(n), rimR + front + 0.06 + 1.0 * LEAN_MAX);
        if (g.animations && g.animations.length) {
          mixer = new THREE.AnimationMixer(m);
          g.animations.forEach((clip) => mixer.clipAction(clip).play());
          mixer.update((i * 0.7) % 4);      // not all in step
        }
      } else if (useStandin()) {
        root = SkeletonUtils.clone(standin);
        const tint = TINTS[i % TINTS.length];
        root.traverse((o) => {
          if (o.isMesh) {
            o.castShadow = true; o.receiveShadow = true; o.frustumCulled = false;
            o.material = o.material.clone();
            if (tint[o.material.name]) o.material.color.set(tint[o.material.name]);
            mats.push({ m: o.material, base: o.material.color.clone(), eye: /pupil|eyew/i.test(o.name) });
          }
          if (o.isBone) restQ.set(o, o.quaternion.clone());
        });
      } else {
        root = new THREE.Group();
      }
      root.position.set(seatAt * Math.cos(rad(ang)), 0, seatAt * Math.sin(rad(ang)));
      root.lookAt(0, 0, 0);
      const baseQ = root.quaternion.clone();
      scene.add(root);
      const label = document.createElement('div');
      label.className = 'scene-label';
      label.textContent = name;
      labels.appendChild(label);
      const card = makeCard();
      card.base.set(CARD_R * ts * Math.cos(rad(ang)), cardY, CARD_R * ts * Math.sin(rad(ang)));
      card.yaw = -rad(ang) - Math.PI / 2;
      card.delay = i * 0.12;
      const lantern = new THREE.Sprite(new THREE.SpriteMaterial({ map: sprite, color: new THREE.Color(2.2, 1.4, 0.6), transparent: true, opacity: 0, depthWrite: false, blending: THREE.AdditiveBlending, toneMapped: false }));
      lantern.scale.setScalar(0.35); scene.add(lantern);
      const ring = new THREE.Mesh(new THREE.RingGeometry(0.32, 0.42, 48), new THREE.MeshBasicMaterial({ color: new THREE.Color(2.0, 1.3, 0.5), transparent: true, opacity: 0, depthWrite: false, blending: THREE.AdditiveBlending, toneMapped: false }));
      ring.rotation.x = -Math.PI / 2; ring.position.set(root.position.x, 0.02, root.position.z); scene.add(ring);
      // A burst of light while this player changes into their role's figure.
      const poof = new THREE.Sprite(new THREE.SpriteMaterial({ map: sprite, color: new THREE.Color(2.4, 1.6, 0.8), transparent: true, opacity: 0, depthWrite: false, blending: THREE.AdditiveBlending, toneMapped: false }));
      poof.position.set(root.position.x, 1.0, root.position.z); poof.scale.setScalar(2.2); scene.add(poof);
      seats.push({ root, B: useStandin() ? boneMap(root) : null, mixer, baseQ, headY, mats, label, card, angle: ang, i, lantern, ring, poof,
        fig: null, roleWant: null,
        w: { sleep: 0, table: 0, dead: 0, win: 0, lock: 0, present: 1, role: 0 } });
    });
    [[-0.42, 0.42, 0.3], [0.0, 0.56, -0.08], [0.42, 0.42, -0.35]].forEach(([x, z, yaw], k) => {
      const c = makeCard(); c.base.set(x, cardY, z); c.yaw = yaw; c.delay = (n + k) * 0.12; centers.push(c);
    });
  }

  // ---------- Step hologram (the role that is awake, from the role models in /models) ----------
  const holo = { group: null, role: null, mixer: null, fade: 0, cache: new Map() };
  function setHolo(role) {
    if (role === holo.role) return;
    holo.role = role;
    if (holo.group) { scene.remove(holo.group); holo.group = null; holo.mixer = null; }
    if (!role) return;
    const url = base + 'models/' + role.toLowerCase() + '.glb';
    if (!holo.cache.has(url)) holo.cache.set(url, loader.loadAsync(url));
    holo.cache.get(url).then((g) => {
      if (holo.role !== role) return;
      const grp = new THREE.Group();
      const m = SkeletonUtils.clone(g.scene);
      grp.add(m); grp.scale.setScalar(0.001); grp.position.set(0, 1.8, 0);
      scene.add(grp);
      holo.group = grp; holo.fade = 0;
      if (g.animations && g.animations.length) {
        holo.mixer = new THREE.AnimationMixer(m);
        g.animations.forEach((clip) => holo.mixer.clipAction(clip).play());
      }
    }).catch(() => {});
  }

  // ---------- Role figures ----------
  // A player's stand-in changes into their role's model: on their own phone as the night begins, staying their role
  // through every turn and the day after (the phone tells its own copy of the scene, see setMe; nothing private ever
  // reaches the server's table view), and for everyone at the end, as the cards they finished with.
  let me = { role: null, awake: false };
  // Roles with more than one look (RoleModels.cs): each seat gets one, so two Villagers don't look alike.
  const LOOKS = { villager: 2 };
  const modelUrl = (role, seat = 0) => {
    const id = role.toLowerCase(), k = seat % (LOOKS[id] || 1);
    return base + 'models/' + id + (k ? '-' + (k + 1) : '') + '.glb';
  };
  const loadRole = (role, seat) => {
    const url = modelUrl(role, seat);
    if (!holo.cache.has(url)) holo.cache.set(url, loader.loadAsync(url));
    return holo.cache.get(url);
  };
  // Every role has its full character model (art/generate_models.py), so a figure can change into its role.
  const ROLE_FIGURES = true;
  // Each model is built at its height beside the villagers (art/roles/*.py: 1.3 for a grown-up, less for a child,
  // more for the Werewolf), so one scale for all keeps them in proportion: the villagers' 1.3 becomes FIGURE_H here.
  const ROLE_SCALE = FIGURE_H / 1.3;
  const YOURS = new Set(['Night', 'Day', 'Voting']);   // the phases your own figure is your role
  function roleTarget(i) {
    if (!ROLE_FIGURES) return null;
    const out = view.result && view.result.outcome;
    if (view.phase === 'Results' && out) return out.finalPlayerRoles[i] || null;
    if (YOURS.has(view.phase) && me.role && you === i) return me.role;
    return null;
  }
  const shown = (o) => { for (let p = o; p; p = p.parent) if (!p.visible) return false; return true; };
  function setRoleFigure(s, role) {
    if (s.roleWant === role) return;
    s.roleWant = role;
    if (!role) return;   // shrinks away in frame(), then goes
    loadRole(role, s.i).then((g) => {
      if (s.roleWant !== role || !seats.includes(s)) return;
      if (s.fig) scene.remove(s.fig.g);
      const m = SkeletonUtils.clone(g.scene);
      m.traverse((o) => {
        if (/^(Plinth|TeamRing|Moon)/.test(o.name)) o.visible = false;
        if (o.isMesh) { o.castShadow = true; o.frustumCulled = false; }
      });
      m.updateMatrixWorld(true);
      const box = new THREE.Box3();
      m.traverse((o) => { if (o.isMesh && shown(o)) box.expandByObject(o); });
      if (!box.isEmpty()) m.position.y = -box.min.y;          // stand on the floor
      const grp = new THREE.Group(); grp.add(m);
      scene.add(grp);
      let mixer = null;
      if (g.animations && g.animations.length) {
        mixer = new THREE.AnimationMixer(m);
        g.animations.forEach((clip) => mixer.clipAction(clip).play());
      }
      s.fig = { g: grp, mixer, role, scale: ROLE_SCALE };
    }).catch(() => {});
  }

  // ---------- Overlay text ----------
  const hud = opts.hud || null;

  // ---------- Post ----------
  const rt = new THREE.WebGLRenderTarget(4, 4, { type: THREE.HalfFloatType, samples: low ? 0 : 4 });
  const composer = new EffectComposer(renderer, rt);
  composer.addPass(new RenderPass(scene, camera));
  const bloom = new UnrealBloomPass(new THREE.Vector2(4, 4), 0.55, 0.55, 0.82);
  composer.addPass(bloom);
  composer.addPass(new OutputPass());
  const grade = new ShaderPass({
    uniforms: { tDiffuse: { value: null }, uTime: { value: 0 }, uAspect: { value: 1.7 } },
    vertexShader: 'varying vec2 vUv; void main(){ vUv = uv; gl_Position = projectionMatrix*modelViewMatrix*vec4(position,1.0); }',
    fragmentShader: `uniform sampler2D tDiffuse; uniform float uTime; uniform float uAspect; varying vec2 vUv;
      float h(vec2 p){ return fract(sin(dot(p, vec2(12.9898,78.233))) * 43758.5453); }
      void main(){ vec4 c = texture2D(tDiffuse, vUv); vec2 d = (vUv-0.5)*vec2(uAspect,1.0);
        float v = smoothstep(1.05, 0.25, length(d)); c.rgb *= mix(0.45, 1.0, v);
        c.rgb += (h(vUv*vec2(1920.0,1080.0) + fract(uTime)*100.0) - 0.5) * 0.024;
        gl_FragColor = c; }`,
  });
  composer.addPass(grade);

  let aspect = 16 / 9;
  // Insets (px) covered by the page's own UI, e.g. instructions on top and the phone's tray at the bottom. The table
  // is framed in the band between them, and the picture still fills the whole canvas behind that UI.
  const inset = { top: opts.insetTop || 0, bottom: opts.insetBottom || 0, left: 0, right: opts.insetRight || 0 };
  const insetNow = { ...inset };
  function frame3(w, h) {
    const band = Math.max(h * 0.3, h - insetNow.top - insetNow.bottom);
    const bandW = Math.max(w * 0.3, w - insetNow.left - insetNow.right);
    aspect = bandW / band;
    camera.aspect = aspect;
    camera.fov = aspect < 1 ? Math.min(75, (2 * Math.atan(Math.tan(rad(25)) / aspect) * 180) / Math.PI)
      : aspect < 16 / 9 ? (2 * Math.atan((Math.tan(rad(16)) * Math.max(1.55, aspect)) / aspect) * 180) / Math.PI : 32;
    if (band < h - 0.5 || bandW < w - 0.5) camera.setViewOffset(bandW, band, -insetNow.left, -insetNow.top, w, h);
    else camera.clearViewOffset();
    camera.updateProjectionMatrix();
  }
  function resize() {
    const w = Math.max(2, canvas.clientWidth), h = Math.max(2, canvas.clientHeight);
    renderer.setPixelRatio(Math.min(dprCap, window.devicePixelRatio || 1));
    renderer.setSize(w, h, false);
    composer.setPixelRatio(renderer.getPixelRatio());
    composer.setSize(w, h);
    if (low) bloom.setSize((w * renderer.getPixelRatio()) / 2, (h * renderer.getPixelRatio()) / 2);
    frame3(w, h);
    grade.uniforms.uAspect.value = w / h;
  }
  const ro = new ResizeObserver(resize); ro.observe(canvas); resize();

  // Drag to look around
  let yaw = 0, pitch = 0, dragging = false, lx = 0, ly = 0;
  const pd = (e) => { dragging = true; lx = e.clientX; ly = e.clientY; try { canvas.setPointerCapture(e.pointerId); } catch (_) { /* ignore */ } };
  // All the way round the table: yaw is free; only the height is limited.
  const pm = (e) => { if (!dragging) return; yaw = yaw - (e.clientX - lx) * 0.005; pitch = Math.max(-0.2, Math.min(0.3, pitch + (e.clientY - ly) * 0.003)); lx = e.clientX; ly = e.clientY; };
  const pu = () => { dragging = false; };
  canvas.addEventListener('pointerdown', pd); canvas.addEventListener('pointermove', pm);
  canvas.addEventListener('pointerup', pu); canvas.addEventListener('pointercancel', pu);

  // ---------- Applying a TableView ----------
  function apply() {
    if (!view) return;
    layout();
    const ph = view.phase;
    const out = view.result && view.result.outcome;
    const locked = new Set(view.lockedSeats || []);
    seats.forEach((s, i) => {
      const t = s.w;
      t.sleepTo = ph === 'Night' ? 1 : 0;
      t.tableTo = ph === 'Lobby' ? 0 : 1;
      const classicDead = !!view.classic && view.classic.deaths.some((d) => d.seat === i);
      t.deadTo = (out && out.dead.includes(i)) || classicDead ? 1 : 0;
      t.winTo = out && out.winners.includes(i) ? 1 : 0;
      t.lockTo = ph === 'Voting' && locked.has(i) ? 1 : 0;
      const p = ph === 'Lobby' ? view.players[i] : view.players.find((pp) => pp.seat === i);
      s.label.classList.toggle('away', !!p && !p.connected);
      s.label.classList.toggle('you', you === i);
      s.label.classList.toggle('dead', t.deadTo > 0);
      s.card.flipTo = ph === 'Results' && out ? 1 : 0;
      s.card.g.visible = ph !== 'Lobby';
      if (out) s.card.face.material = faceFor(out.finalPlayerRoles[i]);
      setRoleFigure(s, roleTarget(i));
    });
    centers.forEach((c, k) => {
      c.flipTo = ph === 'Results' && out ? 1 : 0;
      c.g.visible = ph !== 'Lobby' && !view.classic;   // classic games have no center cards
      if (out && out.finalCenterRoles[k]) c.face.material = faceFor(out.finalCenterRoles[k]);
    });
    // No hologram over the candle: the phones say who's awake (and your own figure changes on your phone).
    if (hud) hud(view);
  }

  // ---------- Frame ----------
  let alive = true, raf = 0, prev = performance.now(), fpsN = 0, fpsT = -1;
  const camPos = V(), camLook = V(), lookCur = V(0, 1.4, -1.2), headP = V(), proj = V();
  let nightW = 0, dayW = 0, firstFrame = true, readySent = false;
  // Night light through the window, and daylight: the moon becomes a warm sun, the room's fill sky blue.
  const NIGHT = { moon: new THREE.Color('#9fb4ff'), sky: new THREE.Color('#5866a8'), ground: new THREE.Color('#120c10'), beam: new THREE.Color('#8ea6ff'), fog: new THREE.Color('#070915'), wall: new THREE.Color('#7078a0'), floor: new THREE.Color('#9aa0c0') };
  const DAY = { moon: new THREE.Color('#ffe9c4'), sky: new THREE.Color('#b4cff5'), ground: new THREE.Color('#5a4a3c'), beam: new THREE.Color('#ffd8a0'), fog: new THREE.Color('#b9b2a6'), wall: new THREE.Color('#d6cbb8'), floor: new THREE.Color('#c8bca8') };
  const spinQ = new THREE.Quaternion(), UP = new THREE.Vector3(0, 1, 0), tmpV = new THREE.Vector3();
  function frame(now) {
    if (!alive) return;
    raf = requestAnimationFrame(frame);
    const real = Math.min(0.5, (now - prev) / 1000); prev = now;
    const dt = Math.min(0.1, real);
    const clock = now / 1000;
    const k = 1 - Math.exp(-real * 1.8);
    const ph = view ? view.phase : 'Lobby';

    nightW += ((ph === 'Night' ? 1 : ph === 'Voting' ? 0.6 : 0.25) - nightW) * k * 0.6;
    dayW += ((ph === 'Day' || ph === 'Voting' || ph === 'Results' ? 1 : 0) - dayW) * k * 0.6;
    daySky.material.opacity = dayW;
    daySky.visible = dayW > 0.002;
    moon.color.lerpColors(NIGHT.moon, DAY.moon, dayW);
    moon.intensity = 1.5 - 0.2 * dayW;
    scene.fog.color.lerpColors(NIGHT.fog, DAY.fog, dayW);
    scene.background.lerpColors(NIGHT.fog, DAY.fog, dayW);
    scene.fog.density = 0.045 - 0.025 * dayW;                    // thinner haze by day, so the walls show
    wall.material.color.lerpColors(NIGHT.wall, DAY.wall, dayW);  // pale stone by day
    floorMat.color.lerpColors(NIGHT.floor, DAY.floor, dayW);
    hemi.color.lerpColors(NIGHT.sky, DAY.sky, dayW);
    hemi.groundColor.lerpColors(NIGHT.ground, DAY.ground, dayW);
    beamMat.uniforms.uColor.value.lerpColors(NIGHT.beam, DAY.beam, dayW);
    // By day the window lights the room: the lamp over the table steps back, shadows soften, the table's varnish
    // stops shining, and a soft light fills the room so its walls and floor show.
    hemi.intensity = 0.3 + 0.35 * (1 - nightW) + 0.55 * dayW;
    fill.intensity = (4.5 + 3 * (1 - nightW)) * (1 - 0.6 * dayW);
    moon.shadow.intensity = 1 - 0.6 * dayW;
    woodMat.clearcoat = 0.35 * (1 - 0.8 * dayW);
    roomLight.intensity = 1.1 * dayW;
    // The candle: lit at night, out by day.
    const lit = 1 - dayW, fl = 0.85 + 0.1 * Math.sin(clock * 13.1) + 0.06 * Math.sin(clock * 23.7);
    candle.intensity = (5 + 2.5 * (1 - nightW)) * fl * lit;
    wax.emissiveIntensity = 0.06 * lit;
    flameCore.visible = flameGlow.visible = lit > 0.01;
    flameCore.scale.set(lit, 2.3 * lit * (0.9 + 0.12 * Math.sin(clock * 17)), lit);
    flameGlow.material.opacity = 0.75 * fl * lit;
    bloom.strength = 0.55 * (1 - 0.5 * dayW);
    beamMat.uniforms.uStrength.value = (0.25 + 0.3 * nightW) * (1 - 0.55 * dayW);
    beamMat.uniforms.uTime.value = clock; grade.uniforms.uTime.value = clock;

    // Seats
    seats.forEach((s) => {
      const t = s.w;
      t.sleep += (t.sleepTo - t.sleep) * k; t.table += (t.tableTo - t.table) * k;
      t.dead += (t.deadTo - t.dead) * k; t.win += (t.winTo - t.win) * k; t.lock += (t.lockTo - t.lock) * k * 2;
      s.lantern.material.opacity = 0.9 * t.lock;
      s.ring.material.opacity = 0.55 * t.win * (0.8 + 0.2 * Math.sin(clock * 2 + s.i));
      for (const mm of s.mats) {
        mm.m.color.copy(mm.base).multiplyScalar(1 - 0.72 * t.dead);       // eliminated: much darker, same size
        if (mm.glow) mm.m.emissiveIntensity = mm.glow * (1 - 0.9 * t.dead);
        if (mm.eye) mm.m.color.lerp(new THREE.Color('#b98262'), t.sleep > 0.5 ? 1 : 0);
      }
      if (s.B && s.B.spine) {
        const B = s.B;
        resetPose(B);
        s.root.updateMatrixWorld(true);
        const right = V(1, 0, 0).transformDirection(s.root.matrixWorld);
        const fwd = V(0, 0, 1).transformDirection(s.root.matrixWorld);
        const br = Math.sin(clock * 1.2 + s.i * 1.7);
        const awake = 1 - t.sleep;
        turnBone(B.spine, right, 0.04 + 0.14 * t.table + 0.08 * t.sleep + 0.01 * br);
        turnBone(B.chest, right, 0.05 * t.table);
        const look = awake * (1 - t.dead) * (0.55 * Math.sin(clock * 0.31 + s.i * 1.9) + 0.2 * Math.sin(clock * 0.83 + s.i));
        turnBone(B.head, V(0, 1, 0), look);
        turnBone(B.head, right, 0.5 * t.sleep + 0.03 * br - 0.08 * t.win);
        ['l', 'r'].forEach((sd) => {
          const x = sd === 'l' ? 1 : -1;
          const onTable = s.root.localToWorld(V(0.16 * x, 1.04, 0.5));
          const hang = s.root.localToWorld(V(0.27 * x, 0.92, 0.08 + 0.02 * br));
          reachTo(B, sd, hang.lerp(onTable, t.table), right.clone().multiplyScalar(x).add(V(0, -1, 0)).addScaledVector(fwd, -0.3));
        });
        B.head.getWorldPosition(headP);
      } else if (s.mixer) {
        // A villager, posed as a whole: a glance around while awake, a nod forward asleep, still when eliminated.
        s.mixer.update(dt);
        const awake = 1 - t.sleep;
        const look = awake * (1 - t.dead) * (0.35 * Math.sin(clock * 0.31 + s.i * 1.9) + 0.12 * Math.sin(clock * 0.83 + s.i));
        const lean = Math.min(LEAN_MAX, 0.02 + 0.06 * t.sleep + 0.03 * t.table) - 0.04 * t.win;
        s.root.quaternion.copy(s.baseQ)
          .multiply(qa.setFromAxisAngle(UP, look))
          .multiply(qb.setFromAxisAngle(V(1, 0, 0), lean));
        headP.copy(s.root.position).setY(s.headY);
      } else {
        headP.copy(s.root.position).setY(1.9);
      }
      // Changing into the role's figure: the stand-in shrinks away as the figure spins up in a burst of light.
      const want = s.roleWant && s.fig && s.fig.role === s.roleWant ? 1 : 0;
      t.role += (want - t.role) * Math.min(1, real * 2.2);
      const rw = sm(t.role);
      s.root.scale.setScalar(Math.max(0.001, 1 - rw));
      s.root.visible = rw < 0.995;
      s.poof.material.opacity = 1.1 * Math.sin(Math.PI * Math.min(1, Math.max(0, t.role)));
      if (s.fig) {
        s.fig.g.visible = rw > 0.005;
        s.fig.g.position.copy(s.root.position);
        s.fig.g.quaternion.copy(s.root.quaternion).multiply(spinQ.setFromAxisAngle(UP, (1 - rw) * Math.PI * 2));
        s.fig.g.scale.setScalar(s.fig.scale * Math.max(0.001, rw));
        if (s.fig.mixer) s.fig.mixer.update(dt);
        if (!s.roleWant && t.role < 0.003) { scene.remove(s.fig.g); s.fig = null; }
      }
      headP.lerp(tmpV.set(s.root.position.x, 1.75, s.root.position.z), rw);
      s.lantern.position.copy(headP).add(V(0, 0.55, 0));
      // name label
      proj.copy(headP).add(V(0, 0.42, 0)).project(camera);
      const vis = proj.z < 1 && Math.abs(proj.x) < 1.1 && Math.abs(proj.y) < 1.1;
      s.label.style.display = vis ? '' : 'none';
      if (vis) s.label.style.transform = `translate(-50%, -100%) translate(${((proj.x + 1) / 2) * canvas.clientWidth}px, ${((1 - proj.y) / 2) * canvas.clientHeight}px)`;
    });

    // Cards: flip face up at the end, one after another
    [...seats.map((s) => s.card), ...centers].forEach((c) => {
      if (c.flipTo > 0) {
        c.delayLeft = (c.delayLeft ?? c.delay) - real;
        if (c.delayLeft <= 0) c.flip = Math.min(1, c.flip + real * 1.6);
      } else {
        c.delayLeft = c.delay;
        c.flip = Math.max(0, c.flip - dt * 2);
      }
      const f = sm(c.flip);
      c.g.position.copy(c.base); c.g.position.y += 0.18 * Math.sin(Math.PI * f);
      c.g.rotation.set(0, c.yaw, 0); c.g.rotateZ(Math.PI * f);
    });

    // Hologram of the waking role
    if (holo.group) {
      holo.fade = Math.min(1, holo.fade + real * 1.2);
      holo.group.rotation.y += dt * 0.5;
      holo.group.position.y = 1.8 + 0.04 * Math.sin(clock * 1.3);
      holo.group.scale.setScalar(0.6 * sm(holo.fade));
      if (holo.mixer) holo.mixer.update(dt);
    }
    holoLight.intensity += ((holo.group ? 2.2 : 0) - holoLight.intensity) * k;

    // Dust
    for (let i = 0; i < dustN; i++) {
      const [tt0, a0, r0, phs] = dustSeed[i];
      const tl = (tt0 + clock * 0.006 * (0.5 + phs)) % 1;
      const ang = a0 + clock * 0.05 * (phs - 0.5);
      const rr = r0 * (0.45 + tl * 0.55);
      const bx = beamFrom.x + beamDir.x * beamLen * (0.15 + tl * 0.8), by = beamFrom.y + beamDir.y * beamLen * (0.15 + tl * 0.8), bz = beamFrom.z + beamDir.z * beamLen * (0.15 + tl * 0.8);
      dustPos[i * 3] = bx + Math.cos(ang) * rr * 0.9;
      dustPos[i * 3 + 1] = by + Math.sin(ang) * rr * 0.35 + Math.sin(clock * 0.4 + phs * 9) * 0.05;
      dustPos[i * 3 + 2] = bz + Math.sin(ang) * rr * 0.6;
    }
    dustGeo.attributes.position.needsUpdate = true;

    // Ease towards new insets (the tray grows and shrinks between phases)
    if (['top', 'bottom', 'left', 'right'].some((s) => Math.abs(insetNow[s] - inset[s]) > 0.5)) {
      const k = firstFrame ? 1 : 1 - Math.exp(-real * 6);
      for (const s of ['top', 'bottom', 'left', 'right']) insetNow[s] += (inset[s] - insetNow[s]) * k;
      frame3(Math.max(2, canvas.clientWidth), Math.max(2, canvas.clientHeight));
    }

    // Camera: frame the seats, drift a little
    const n = Math.max(1, seats.length);
    const wide = Math.max(0, n - 5);
    const tall = aspect < 1;
    const yy = yaw + (dragging ? 0 : 0.05 * Math.sin(clock * 0.17));
    // Closer on a phone; a computer's wide screen keeps the full view.
    // A small group stands closer round a smaller table, so come in by as much (2.5 is where seats used to start).
    const dist = ((tall ? 6.2 : 5.7) + wide * (tall ? 0.5 : 0.4) + Math.min(0, ringNow - 2.5)) * (canvas.clientWidth < 900 ? zoom : 1);
    // On a phone, look down more steeply: the round table then fills more of a narrow screen without losing seats.
    const phone = canvas.clientWidth < 900;
    const hgt = (tall ? 3.6 : phone ? 3.9 : 2.7) + wide * 0.22 + pitch * 5;
    camPos.set(Math.sin(yy) * dist, hgt, Math.cos(yy) * dist);
    const ck = firstFrame ? 1 : 1 - Math.exp(-real * 2.5);
    camera.position.lerp(camPos, ck);
    // Look past the candle to the far side of the table, whichever way round the camera has gone.
    const lookZ = tall ? -0.7 : -1.2 + wide * 0.08;
    camLook.set(Math.sin(yy) * lookZ, tall ? 1.1 : phone ? 0.95 : 1.38, Math.cos(yy) * lookZ);
    lookCur.lerp(camLook, ck);
    firstFrame = false;
    camera.lookAt(lookCur);

    composer.render(dt);
    // The first frame with the table and its people in it: the page around us can drop its loading screen.
    if (!readySent && figureReady() && view) { readySent = true; try { opts.onReady?.(); } catch (_) { /* ignore */ } }
    fpsN++; fpsT += dt;
    if (fpsT > 2) {
      const fps = fpsN / fpsT; fpsN = 0; fpsT = 0;
      if (fps < 40 && dprCap > 1) { dprCap = Math.max(1, dprCap - 0.25); resize(); }
    }
  }
  raf = requestAnimationFrame(frame);

  return {
    setTable(v) { view = v; apply(); },
    setYou(seat) { you = seat; apply(); },
    /** Your role and whether it's your turn: only from your own phone, never from the server's public view. */
    setMe(m) { me = { role: (m && m.role) || null, awake: !!(m && m.awake) }; apply(); },
    setInsets(top, bottom, left = 0, right = 0) {
      inset.top = Math.max(0, +top || 0); inset.bottom = Math.max(0, +bottom || 0);
      inset.left = Math.max(0, +left || 0); inset.right = Math.max(0, +right || 0);
    },
    dispose() { alive = false; cancelAnimationFrame(raf); ro.disconnect(); renderer.dispose(); labels.remove(); },
  };
}
