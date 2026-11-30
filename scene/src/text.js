// Player-facing words for the table scene, mirroring src/Nightglass.Web/Services/Text.cs.
export const TEAM_COLOURS = { Village: '#e8a94f', Wolves: '#d9475a', Solo: '#a678e8' };

const NAMES = { NightWatch: 'Night Watch' };
export const roleName = (role) => NAMES[role] || role;
export const roleTeam = (role) => (role === 'Werewolf' || role === 'Henchman' ? 'Wolves' : role === 'Jester' ? 'Solo' : 'Village');

export function stepTitle(role) {
  if (role === 'Werewolf') return 'The Werewolves wake';
  if (role === 'Sibling') return 'The Siblings wake';
  return `The ${roleName(role)} wakes`;
}

export function winners(teams) {
  if (!teams || teams.length === 0) return 'Nobody wins this time.';
  const parts = teams.map((t) => (t === 'Village' ? 'the village' : t === 'Wolves' ? 'the werewolves' : 'the Jester'));
  const sentence = parts.length === 1 ? parts[0] : parts.slice(0, -1).join(', ') + ' and ' + parts[parts.length - 1];
  const plural = teams.length > 1 || teams[0] === 'Wolves';
  return sentence.charAt(0).toUpperCase() + sentence.slice(1) + (plural ? ' win.' : ' wins.');
}

export function clock(ms) {
  const total = Math.ceil(Math.max(0, ms) / 1000);
  return `${Math.floor(total / 60)}:${String(total % 60).padStart(2, '0')}`;
}
