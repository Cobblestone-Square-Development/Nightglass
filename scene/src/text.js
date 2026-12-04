// Player-facing words for the table scene, mirroring src/Nightglass.Web/Services/Text.cs.
export const TEAM_COLOURS = { Village: '#e8a94f', Wolves: '#d9475a', Solo: '#a678e8' };

const NAMES = { NightWatch: 'Night Watch', WolfShaman: 'Wolf Shaman', ApprenticeJester: 'Apprentice Jester' };
export const roleName = (role) => NAMES[role] || role;
const WOLVES = ['Werewolf', 'Henchman', 'WolfShaman'];
const SOLO = ['Jester', 'ApprenticeJester'];
export const roleTeam = (role) => (WOLVES.includes(role) ? 'Wolves' : SOLO.includes(role) ? 'Solo' : 'Village');

export function stepTitle(role) {
  if (role === 'Werewolf') return 'The Werewolves wake';
  if (role === 'Sibling') return 'The Siblings wake';
  return `The ${roleName(role)} wakes`;
}

/** "The village wins." / "The werewolves and the Jester win." Solo roles win one by one, so they're named. */
export function winners(outcome) {
  const parts = [];
  if (outcome.winningTeams.includes('Village')) parts.push('the village');
  if (outcome.winningTeams.includes('Wolves')) parts.push('the werewolves');
  const solo = [...new Set(outcome.winners.map((s) => outcome.finalPlayerRoles[s]).filter((r) => roleTeam(r) === 'Solo'))];
  solo.map(roleName).sort().forEach((n) => parts.push(`the ${n}`));
  if (parts.length === 0) return 'Nobody wins this time.';
  const sentence = parts.length === 1 ? parts[0] : parts.slice(0, -1).join(', ') + ' and ' + parts[parts.length - 1];
  const plural = parts.length > 1 || parts[0] === 'the werewolves';
  return sentence.charAt(0).toUpperCase() + sentence.slice(1) + (plural ? ' win.' : ' wins.');
}

export function clock(ms) {
  const total = Math.ceil(Math.max(0, ms) / 1000);
  return `${Math.floor(total / 60)}:${String(total % 60).padStart(2, '0')}`;
}
