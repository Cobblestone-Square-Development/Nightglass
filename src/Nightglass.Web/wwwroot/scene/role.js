// Shows one role's animated model full-page on a transparent background: /scene/role.html?role=Seer.
// Reuses the web app's role model renderer (js/rolemodels.js), so it looks the same as the role panels.
import { mount } from '../js/rolemodels.js';

const TEAMS = { Werewolf: '#d9475a', Henchman: '#d9475a', WolfShaman: '#d9475a', Jester: '#a678e8', ApprenticeJester: '#a678e8' };
const ROLES = ['Mimic', 'Werewolf', 'Henchman', 'Sibling', 'Seer', 'Gravedigger', 'Pickpocket', 'Meddler',
    'Sleepwalker', 'NightWatch', 'Hunter', 'Jester', 'Villager', 'Spy', 'WolfShaman', 'ApprenticeJester', 'Matchmaker',
    'Protector'];

const role = new URLSearchParams(location.search).get('role');
const host = document.getElementById('host');
if (ROLES.includes(role)) {
    host.style.setProperty('--team', TEAMS[role] || '#e8a94f');
    // Relative, so it works from the server and from the iOS app's bundle alike.
    mount(host, new URL(`../models/${role.toLowerCase()}.glb`, location.href).href);
}
