// Animated 3D role models (art/README.md). One WebGL renderer for the whole page renders each visible model in
// turn and copies the frame into that model's own 2D canvas, so any number of models share one GL context and
// stack with the rest of the page like ordinary elements. Without WebGL, or if a model fails to load, the role's
// SVG icon stays in place.
import {
    WebGLRenderer, Scene, PerspectiveCamera, HemisphereLight, DirectionalLight, AnimationMixer, Color,
    NeutralToneMapping, SRGBColorSpace, Timer, GLTFLoader,
} from '../lib/three/three-models.js';

const FRAME_MS = 1000 / 30;           // 30 fps is plenty for idle loops and kinder to phone batteries.
const MAX_DPR = 2;
const STILL_AT = 1.0;                 // seconds into the loop to show when motion is reduced

const instances = new Map();          // host element -> instance
const byCanvas = new Map();           // canvas -> instance, for the resize observer
const models = new Map();             // url -> Promise<gltf>
const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
let renderer;                         // undefined: not tried yet; null: no WebGL
let loader;
let timer;
let raf = 0;
let last = 0;

const visibility = new IntersectionObserver(entries => {
    for (const entry of entries) {
        const inst = instances.get(entry.target);
        if (inst) { inst.visible = entry.isIntersecting; inst.dirty = true; }
    }
    start();
});

// Canvas sizes are cached here rather than read every frame (which forces layout), and a resize redraws.
const sizes = new ResizeObserver(entries => {
    for (const entry of entries) {
        const inst = byCanvas.get(entry.target);
        if (inst) { inst.cssW = entry.contentRect.width; inst.cssH = entry.contentRect.height; inst.dirty = true; }
    }
    start();
});

function gl() {
    if (renderer !== undefined) return renderer;
    try {
        renderer = new WebGLRenderer({ antialias: true, alpha: true, powerPreference: 'low-power' });
        renderer.outputColorSpace = SRGBColorSpace;
        renderer.toneMapping = NeutralToneMapping;
        renderer.setClearColor(0x000000, 0);
        renderer.setScissorTest(true);
        loader = new GLTFLoader();
        timer = new Timer();
    } catch {
        renderer = null;
    }
    return renderer;
}

function load(url) {
    if (!models.has(url)) {
        const p = loader.loadAsync(url);
        p.catch(() => models.delete(url));   // let a later mount retry
        models.set(url, p);
    }
    return models.get(url);
}

function stage(gltf, team) {
    const scene = new Scene();
    const model = gltf.scene.clone(true);
    scene.add(model);

    // Same lighting as the Blender previews (art/kit.py stage), converted to three's Y-up axes.
    scene.add(new HemisphereLight(0xb9c3ff, 0x1a1420, 1.1));
    const key = new DirectionalLight(0xffe2b8, 2.4);
    key.position.set(2.5, 3, 2.5);
    const fill = new DirectionalLight(0x8a9cff, 0.6);
    fill.position.set(-3, 1.5, 1.5);
    const rim = new DirectionalLight(new Color(team), 2.6);
    rim.position.set(0, 2, -3);
    scene.add(key, fill, rim);

    const camera = new PerspectiveCamera(37, 1, 0.1, 50);
    camera.position.set(1.9, 1.7, 3.6);
    camera.lookAt(0, 0.55, 0);

    const mixer = new AnimationMixer(model);
    for (const clip of gltf.animations) mixer.clipAction(clip).play();
    return { scene, camera, mixer };
}

/** Show the model at `url` inside `host` (which holds a canvas.role-model-canvas), rim-lit in the host's --team
 *  colour. Returns false if it can't, leaving the fallback icon showing. */
export async function mount(host, url) {
    unmount(host);
    const canvas = host.querySelector('canvas.role-model-canvas');
    if (!canvas || !gl()) return false;

    let gltf;
    try {
        gltf = await load(url);
    } catch {
        return false;
    }
    if (!host.isConnected || instances.has(host)) return false;   // removed or remounted while loading

    const team = getComputedStyle(host).getPropertyValue('--team').trim() || '#e8e6df';
    const inst = {
        host, canvas, ctx: canvas.getContext('2d'), ...stage(gltf, team),
        visible: false, dirty: true, cssW: canvas.clientWidth, cssH: canvas.clientHeight,
    };
    inst.mixer.setTime(STILL_AT);
    instances.set(host, inst);
    byCanvas.set(canvas, inst);
    visibility.observe(host);
    sizes.observe(canvas);
    start();
    return true;
}

export function unmount(host) {
    const inst = instances.get(host);
    if (!inst) return;
    instances.delete(host);
    byCanvas.delete(inst.canvas);
    visibility.unobserve(host);
    sizes.unobserve(inst.canvas);
    host.classList.remove('has-model');
    inst.mixer.stopAllAction();
}

function start() {
    if (!raf && instances.size) {
        last = 0;
        raf = requestAnimationFrame(frame);
    }
}

/** Whether there's anything to draw: a visible model that's animating, or one that needs redrawing. */
function busy() {
    const still = reducedMotion.matches;
    for (const inst of instances.values())
        if (inst.visible && inst.cssW && inst.cssH && (!still || inst.dirty)) return true;
    return false;
}

// The loop stops when nothing is on screen (or nothing moves, with reduced motion), so an idle page isn't woken
// 60 times a second. Anything that changes that (scrolling into view, a resize, a new model) calls start().
function frame(now) {
    raf = 0;
    if (!busy()) return;
    raf = requestAnimationFrame(frame);
    if (last && now - last < FRAME_MS) return;
    last = now;

    timer.update(now);
    const dt = Math.min(timer.getDelta(), 0.1);
    const still = reducedMotion.matches;
    const dpr = Math.min(devicePixelRatio || 1, MAX_DPR);

    for (const inst of instances.values()) {
        if (!inst.visible) continue;
        const w = Math.round(inst.cssW * dpr);
        const h = Math.round(inst.cssH * dpr);
        if (!w || !h) continue;
        if (inst.canvas.width !== w || inst.canvas.height !== h) {
            inst.canvas.width = w;
            inst.canvas.height = h;
            inst.dirty = true;
        }
        if (still) {
            if (!inst.dirty) continue;
            inst.mixer.setTime(STILL_AT);
        } else {
            inst.mixer.update(dt);
        }
        draw(inst, w, h);
        inst.dirty = false;
    }
}

function draw(inst, w, h) {
    // Pixel ratio stays 1: sizes here are already device pixels. The GL canvas only ever grows.
    const gl = renderer.domElement;
    if (gl.width < w || gl.height < h) renderer.setSize(Math.max(gl.width, w), Math.max(gl.height, h), false);
    const height = gl.height;

    inst.camera.aspect = w / h;
    inst.camera.updateProjectionMatrix();
    renderer.setViewport(0, 0, w, h);
    renderer.setScissor(0, 0, w, h);
    renderer.clear();
    renderer.render(inst.scene, inst.camera);

    // The viewport sits at the bottom-left of the GL canvas; copy it before anything else draws there.
    inst.ctx.clearRect(0, 0, w, h);
    inst.ctx.drawImage(renderer.domElement, 0, height - h, w, h, 0, 0, w, h);
    // Swap the icon for the model only once there's a frame to show (an off-screen model isn't drawn yet).
    inst.host.classList.add('has-model');
}

reducedMotion.addEventListener('change', () => {
    instances.forEach(i => { i.dirty = true; });
    start();
});
