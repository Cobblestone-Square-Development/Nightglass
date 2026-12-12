// Entry for /scene/table.html: the 3D table for a room. Watches the room as a table screen (public
// information only) and draws it. Query: ?room=CODE[&you=SEAT][&embed=1][&server=URL][&mode=tv][&shadows=on|off] or
// ?demo=1 for a scripted game.
// mode=tv: drawn for a TV, whose graphics are usually far weaker than its screen is big: no shadows. shadows=on|off
// overrides that either way.
// server=URL: the page was loaded from somewhere else (the iOS app's bundle), so connect to that game server.
import { HubConnectionBuilder, HttpTransportType, LogLevel } from '@microsoft/signalr';
import { mountTable } from './table.js';
import { stepTitle, winners, clock } from './text.js';
import { demoViews } from './demo.js';

const q = new URLSearchParams(location.search);
const room = (q.get('room') || '').trim().toUpperCase();
const embed = q.get('embed') === '1';
const demo = q.get('demo') === '1' || !room;
const youParam = q.get('you');
const server = (q.get('server') || '').replace(/\/+$/, '');
const tv = q.get('mode') === 'tv';
const shadows = q.has('shadows') ? q.get('shadows') !== 'off' : !tv;
document.body.classList.toggle('embed', embed);

const $ = (id) => document.getElementById(id);
const el = { code: $('code'), eyebrow: $('eyebrow'), title: $('title'), sub: $('sub'), steps: $('steps'),
  join: $('join'), joinUrl: $('join-url'), joinCode: $('join-code'), qr: $('qr'), badge: $('badge') };

let current = null;
let offset = 0;                  // server clock minus local clock

function text(node, value) { node.textContent = value ?? ''; node.hidden = !value; }

function hud(v) {
  current = v;
  offset = v.serverNowMs - Date.now();
  text(el.code, embed ? '' : v.roomCode);
  el.steps.replaceChildren();
  el.join.hidden = embed || v.phase !== 'Lobby' || demo;
  if (!el.join.hidden) {
    el.joinUrl.textContent = `${location.host}/join`;
    el.joinCode.textContent = v.roomCode;
    el.qr.src = `${server}/qr/${encodeURIComponent(v.roomCode)}.svg`;
  }
  const n = v.phase === 'Lobby' ? v.players.length : v.seatNames.length;
  if (v.phase === 'Reveal') {
    text(el.eyebrow, 'The deal');
    text(el.title, 'Check your cards');
    text(el.sub, `${v.readyCount || 0} of ${v.seatNames.length} ready`);
    return tick();
  }
  if (v.classic) return classicHud(v), tick();
  switch (v.phase) {
    case 'Lobby':
      text(el.eyebrow, 'Waiting for players');
      text(el.title, `${n} ${n === 1 ? 'player' : 'players'}`);
      text(el.sub, '');
      break;
    case 'Night':
      if (v.step) {
        text(el.eyebrow, `Night · ${v.step.index + 1} of ${v.step.count}`);
        text(el.title, stepTitle(v.step.role));
        text(el.sub, v.step.overdue ? 'Waiting on someone…' : '');
        for (let i = 0; i < v.step.count; i++) {
          const dot = document.createElement('span');
          dot.className = i < v.step.index ? 'done' : i === v.step.index ? 'now' : '';
          el.steps.appendChild(dot);
        }
      }
      break;
    case 'Day':
      text(el.eyebrow, 'Day · talk it out');
      text(el.sub, '');
      break;
    case 'Voting':
      text(el.eyebrow, 'Vote');
      text(el.sub, 'Waiting for votes');
      break;
    case 'Results':
      text(el.eyebrow, 'Dawn');
      text(el.title, v.result ? winners(v.result.outcome) : '');
      text(el.sub, '');
      break;
  }
  text(el.badge, v.paused ? 'Paused' : '');
  tick();
}

/** Classic Werewolf: night number, dawn news (roles stay hidden), the vote and revote. */
function classicHud(v) {
  const c = v.classic;
  const name = (s) => v.seatNames[s];
  const dawn = c.dawns[c.dawns.length - 1];
  const news = dawn ? (dawn.killed != null ? `The Werewolves killed ${name(dawn.killed)}` : 'Nobody was killed') : '';
  switch (v.phase) {
    case 'Night':
      text(el.eyebrow, '');
      text(el.title, `Night ${c.day}`);
      text(el.sub, v.step?.overdue ? 'Waiting on someone…' : '');
      break;
    case 'Day':
      text(el.eyebrow, `Day ${c.day} · talk it out`);
      text(el.sub, news);
      break;
    case 'Voting':
      text(el.eyebrow, c.voteRound === 2 ? `Revote: ${c.candidates.map(name).join(' or ')}` : `Vote · day ${c.day}`);
      text(el.sub, 'Waiting for votes');
      break;
    case 'Results':
      text(el.eyebrow, 'The end');
      text(el.title, v.result ? winners(v.result.outcome) : '');
      text(el.sub, '');
      break;
  }
}

function tick() {
  const v = current;
  if (!v || (v.phase !== 'Day' && v.phase !== 'Voting') || !v.countdown) return;
  const c = v.countdown;
  const left = c.pausedRemainingMs ?? (c.deadlineMs - (Date.now() + offset));
  text(el.title, clock(left));
  el.title.classList.toggle('urgent', left < (v.phase === 'Day' ? 30000 : 5000));
}
setInterval(tick, 250);

// Tell whoever hosts this page (the web app's room page, or the iOS app) that the table is drawn, so they can drop
// their loading screen.
const ready = () => {
  try { if (window.parent !== window) window.parent.postMessage({ type: 'nightglass:ready' }, '*'); } catch (_) { /* ignore */ }
  try { window.webkit?.messageHandlers?.nightglass?.postMessage('ready'); } catch (_) { /* ignore */ }
};
// The scene needs WebGL 2 (three.js dropped WebGL 1). Some browsers turn it off, e.g. Mullvad and Tor Browser against
// fingerprinting, and some older phone web views lack it. Without it, show the words on a plain night backdrop instead
// of a blank screen: the room page's instructions and tray work just the same.
function hasWebGL2() {
  try {
    const gl = document.createElement('canvas').getContext('webgl2');
    gl?.getExtension('WEBGL_lose_context')?.loseContext();
    return !!gl;
  } catch { return false; }
}

function flatTable() {
  document.body.classList.add('no-3d');
  $('stage').hidden = true;
  const note = $('no-3d');
  note.hidden = false;
  // The 2D table screen shows the players and the night's progress without WebGL.
  if (!embed && !demo && !server) {
    const link = $('no-3d-link');
    link.href = `/table/${encodeURIComponent(room)}`;
    link.hidden = false;
  }
  ready();
  return { setTable: (v) => hud(v), setYou() {}, setMe() {}, setInsets() {}, dispose() {} };
}

function mount() {
  if (!hasWebGL2()) return flatTable();
  try {
    return mountTable($('stage'), { overlay: $('labels'), hud, onReady: ready, shadows, you: youParam != null ? Number(youParam) : null,
      zoom: embed ? 0.75 : 1,
      insetTop: Number(q.get('top')) || 0, insetBottom: Number(q.get('bottom')) || 0, insetRight: Number(q.get('right')) || 0 });
  } catch (e) {
    console.warn('The 3D table could not start', e);
    $('labels').replaceChildren();
    return flatTable();
  }
}
const scene = mount();
// For the apps around the scene: which seat is "you", and how much of the screen their UI covers (px).
window.nightglassScene = { setYou: (seat) => scene.setYou(seat), setInsets: (top, bottom, left, right) => scene.setInsets(top, bottom, left, right),
  setMe: (role, awake) => scene.setMe({ role, awake }) };
// Preview: ?demo=1&you=2&me=Seer shows seat 2 changing into the Seer during the night.
if (q.get('me')) scene.setMe({ role: q.get('me'), awake: true });
// The web app hosts the scene in an iframe and reports its insets as its tray changes size.
window.addEventListener('message', (e) => {
  if (e.origin !== location.origin || !e.data) return;
  if (e.data.type === 'nightglass:insets') scene.setInsets(e.data.top, e.data.bottom, e.data.left, e.data.right);
  if (e.data.type === 'nightglass:you') scene.setYou(e.data.seat == null ? null : Number(e.data.seat));
  if (e.data.type === 'nightglass:me') scene.setMe(e.data);
});

if (demo) {
  const views = demoViews();
  // ?demo=1&at=Results starts the script at that phase.
  const at = q.get('at');
  let i = Math.max(0, views.findIndex((x) => x.view.phase.toLowerCase() === (at || '').toLowerCase()));
  const hold = q.get('hold') === '1';   // stay on that phase
  const next = () => { scene.setTable(views[i].view); if (!hold) setTimeout(next, views[i].ms); i = (i + 1) % views.length; };
  next();
} else {
  const hub = new HubConnectionBuilder()
    // From another origin, go straight to the WebSocket: no negotiate request, so no CORS needed on the server.
    .withUrl(server ? `${server}/hub` : '/hub', server ? { skipNegotiation: true, transport: HttpTransportType.WebSockets } : {})
    .withAutomaticReconnect({ nextRetryDelayInMilliseconds: (c) => [0, 1000, 2000, 5000][Math.min(c.previousRetryCount, 3)] })
    .configureLogging(LogLevel.Warning)
    .build();
  hub.on('Table', (v) => scene.setTable(v));
  hub.on('RoomClosed', () => text(el.badge, 'This room has closed'));
  const watch = async () => {
    const error = await hub.invoke('WatchTable', room);
    if (error) text(el.badge, error);
  };
  hub.onreconnecting(() => text(el.badge, 'Reconnecting…'));
  hub.onreconnected(async () => { text(el.badge, current?.paused ? 'Paused' : ''); await watch(); });
  hub.onclose(() => setTimeout(start, 2000));
  async function start() {
    try { await hub.start(); await watch(); } catch { setTimeout(start, 3000); }
  }
  start();
}
