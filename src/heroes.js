// Hero paths belong to a single life. All effects are computed from saved rank
// and choice, so they never depend on UI timing or accumulate on load.
export const HERO_XP = [0, 12, 30, 56, 92];
export const HERO_PATHS = {
  hero_nimrod: [
    { id: 'warden', name: 'Warden', icon: '⛨', desc: '+3 armor.', armor: 3,
      mastery: { name: 'Eternal Covenant', desc: 'Judgment recharges 25% faster.', cooldown: 0.75 } },
    { id: 'judge', name: 'Judge', icon: '⚖', desc: '+18% damage.', damage: 1.18,
      mastery: { name: 'Final Judgment', desc: 'Judgment reaches 2 units farther.', radius: 2 } },
  ],
  hero_fallen: [
    { id: 'oracle', name: 'Oracle', icon: '✧', desc: 'Void Rend recharges 25% faster.', cooldown: 0.75,
      mastery: { name: 'Time Unbound', desc: 'Void Rend stuns for 1 extra second.', stun: 1 } },
    { id: 'harbinger', name: 'Harbinger', icon: '✦', desc: '+18% damage.', damage: 1.18,
      mastery: { name: 'Starfall', desc: 'Void Rend reaches 2 units farther.', radius: 2 } },
  ],
  hero_og: [
    { id: 'ancient', name: 'Ancient', icon: '⛨', desc: '+3 armor.', armor: 3,
      mastery: { name: 'Undying Blood', desc: 'World-Ender’s Blow restores 120 HP to Og.', heal: 120 } },
    { id: 'destroyer', name: 'Destroyer', icon: '◆', desc: '+18% damage.', damage: 1.18,
      mastery: { name: 'Mountain Breaker', desc: 'World-Ender’s Blow reaches 2 units farther.', radius: 2 } },
  ],
};

export function heroPath(unit) {
  return HERO_PATHS[unit.key]?.find(p => p.id === unit.heroPath) || null;
}

export function heroBonus(unit, key, fallback = 0) {
  const path = heroPath(unit);
  const base = path?.[key] ?? fallback;
  const mastery = unit.level >= 5 ? path?.mastery[key] : undefined;
  return key === 'damage' || key === 'cooldown' ? base * (mastery ?? 1) : base + (mastery ?? 0);
}
