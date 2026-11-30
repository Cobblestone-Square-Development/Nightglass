// A scripted game for /scene/table.html?demo=1, so the scene can be previewed without a server.
export function demoViews() {
  const names = ['Ada', 'Bram', 'Cleo', 'Dev', 'Elif'];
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
    push(1300, () => at({ phase: 'Voting', countdown: { deadlineMs: Date.now() + 15000 - k * 1300, pausedRemainingMs: null }, lockedCount: k, lockedSeats: [0, 3, 1, 4, 2].slice(0, k) }));
  }
  push(9000, () => at({
    phase: 'Results',
    result: { outcome: { finalPlayerRoles: ['Seer', 'Werewolf', 'Villager', 'Pickpocket', 'Meddler'], finalCenterRoles: ['Werewolf', 'Villager', 'Jester'], dead: [1], winners: [0, 2, 3, 4], winningTeams: ['Village'] }, table: [], frames: [], knewBySeat: [], deaths: [] },
  }));
  return views;
}
