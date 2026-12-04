// A scripted game for /scene/table.html?demo=1, so the scene can be previewed without a server.
// &players=3 to 12 sets how many sit at the table (5 by default).
const NAMES = ['Ada', 'Bram', 'Cleo', 'Dev', 'Elif', 'Finn', 'Gus', 'Hana', 'Ivo', 'Jun', 'Kit', 'Lev'];
const FINAL = ['Seer', 'Werewolf', 'Villager', 'Pickpocket', 'Meddler', 'Villager', 'Hunter', 'Werewolf', 'Villager', 'Spy', 'Villager', 'Jester'];

export function demoViews() {
  const asked = Number(new URLSearchParams(location.search).get('players'));
  const names = NAMES.slice(0, asked >= 3 && asked <= 12 ? Math.round(asked) : 5);
  const players = names.map((name, i) => ({ id: `p${i}`, name, isHost: i === 0, isBot: false, connected: true, seat: i, waiting: false, wins: 0, played: 0 }));
  const roster = ['Werewolf', 'Werewolf', 'Seer', 'Pickpocket', 'Meddler', 'Villager', 'Villager', 'Jester'];
  const order = ['Werewolf', 'Seer', 'Pickpocket', 'Meddler'];
  const base = { roomCode: 'DEMO', paused: false, round: 1, players, roster, nightOrder: order, seatNames: names, step: null, countdown: null, lockedCount: 0, lockedSeats: [], result: null };
  const at = (extra) => ({ ...base, serverNowMs: Date.now(), ...extra });
  const views = [];
  const push = (ms, make) => views.push({ ms, get view() { return make(); } });
  push(4000, () => at({ phase: 'Lobby', players: players.slice(0, 3).map((p) => ({ ...p, seat: null })) }));
  push(4000, () => at({ phase: 'Lobby', players: players.map((p) => ({ ...p, seat: null })) }));
  order.forEach((role, i) => push(4500, () => at({ phase: 'Night', step: { index: i, count: order.length, role, overdue: false } })));
  push(8000, () => at({ phase: 'Day', countdown: { deadlineMs: Date.now() + 8000, pausedRemainingMs: null } }));
  for (let k = 0; k <= 5; k++) {
    push(1300, () => at({ phase: 'Voting', countdown: { deadlineMs: Date.now() + 15000 - k * 1300, pausedRemainingMs: null }, lockedCount: k, lockedSeats: [0, 3, 1, 4, 2].filter((s) => s < names.length).slice(0, k) }));
  }
  push(9000, () => at({
    phase: 'Results',
    result: { outcome: { finalPlayerRoles: FINAL.slice(0, names.length), finalCenterRoles: ['Werewolf', 'Villager', 'Jester'], dead: [1], winners: names.map((_, i) => i).filter((i) => FINAL[i] !== 'Werewolf'), winningTeams: ['Village'] }, table: [], frames: [], knewBySeat: [], deaths: [] },
  }));
  // Classic Werewolf: ?demo=1&at=Night&classic=1
  if (new URLSearchParams(location.search).get('classic') === '1') return classicViews(base, at);
  return views;
}

function classicViews(base, at) {
  const deaths = [];
  const dawns = [];
  const c = (extra) => ({ day: 1, voteRound: 0, alive: [0, 1, 2, 3, 4], candidates: [], deaths, dawns, ...extra });
  const v = [];
  const push = (ms, make) => v.push({ ms, get view() { return make(); } });
  push(5000, () => at({ phase: 'Night', nightOrder: ['Werewolf'], step: { index: 0, count: 1, role: 'Werewolf', overdue: false }, classic: c({}) }));
  push(6000, () => at({ phase: 'Day', countdown: { deadlineMs: Date.now() + 6000, pausedRemainingMs: null },
    classic: c({ alive: [0, 2, 3, 4], deaths: [{ seat: 1, day: 1, byVote: false }], dawns: [{ day: 1, killed: 1, answers: [{ question: 'Who is the hardest to read?', seat: 3 }] }] }) }));
  push(5000, () => at({ phase: 'Voting', countdown: { deadlineMs: Date.now() + 5000, pausedRemainingMs: null }, lockedCount: 2, lockedSeats: [0, 4],
    classic: c({ voteRound: 2, alive: [0, 2, 3, 4], candidates: [2, 3], deaths: [{ seat: 1, day: 1, byVote: false }] }) }));
  push(9000, () => at({ phase: 'Results',
    result: { outcome: { finalPlayerRoles: ['Villager', 'Villager', 'Werewolf', 'Villager', 'Villager'], finalCenterRoles: [], dead: [1, 2], winners: [0, 1, 3, 4], winningTeams: ['Village'] }, table: [], frames: [], knewBySeat: [], deaths: [], saves: [] },
    classic: c({ day: 2, alive: [0, 3, 4], deaths: [{ seat: 1, day: 1, byVote: false }, { seat: 2, day: 1, byVote: true }] }) }));
  return v;
}
