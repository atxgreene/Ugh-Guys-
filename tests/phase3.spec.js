import { test, expect } from '@playwright/test';

async function ready(page) {
  await page.goto('/');
  await page.waitForSelector('.fcard');
}

test('hero paths require rank, survive saves and command replay, and unlock mastery', async ({ page }) => {
  await ready(page);
  const result = await page.evaluate(() => {
    window.__campaignCheck('m2', 0, false);
    const g = window.__game, home = g.playerMain.pos;
    const hero = g.spawnUnit(0, 'hero_nimrod', home.x + 10, home.z + 10);
    const escort = g.spawnUnit(0, 'spearman', hero.pos.x + 2, hero.pos.z);
    const early = g.cmd('heroPath', { u: hero, path: 'warden' });
    const kill = (x = hero.pos.x + 2, summoned = false) => {
      const foe = g.spawnUnit(1, 'raider', x, hero.pos.z);
      foe.summoned = summoned; foe.die(escort);
    };
    kill(hero.pos.x + 50); kill(hero.pos.x + 2, true);
    const unearned = hero.xp;
    kill();
    const partial = g.serialize().units.find(u => u.k === hero.key);
    for (let i = 1; i < 15; i++) kill();
    const rank = hero.level;
    const invalid = g.cmd('heroPath', { u: hero, path: 'oracle' });
    const chosen = g.cmd('heroPath', { u: hero, path: 'warden' });
    const choiceCommand = g.rec.pending.at(-1);
    const duplicate = g.cmd('heroPath', { u: hero, path: 'judge' });
    const armor = hero.effArmor() - hero.def.armor;
    for (let i = 15; i < 46; i++) kill();
    const mastery = hero.ability.cooldown;
    const data = g.serialize(), maxHp = hero.maxHp;
    g.dispose();
    const copy = new g.constructor(document.getElementById('game-container'), data.pf, data.ef, { load: data });
    const saved = copy.units.find(u => u.hero);
    const restored = [saved.level, saved.heroPath, saved.maxHp === maxHp, saved.ability.cooldown === mastery];
    saved.heroPath = null;
    copy.dispatchRecorded(choiceCommand, new Map([[hero.id, saved]]));
    const replayed = saved.heroPath;
    copy.dispose();
    // Rank-one experience must survive too, before a single level has been earned.
    data.units = [partial];
    const low = new g.constructor(document.getElementById('game-container'), data.pf, data.ef, { load: data });
    const lowXp = low.units.find(u => u.hero).xp;
    low.dispose();
    return { early, unearned, rank, invalid, chosen, duplicate, armor, mastery, restored, replayed, lowXp };
  });
  expect(result).toEqual({ early: false, unearned: 0, rank: 3, invalid: false, chosen: true,
    duplicate: false, armor: 3, mastery: 28.5, restored: [5, 'warden', true, true], replayed: 'warden', lowXp: 2 });
});

test('chapter opening holds mission time and commands, supports skipping and automatic finish', async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem('sotw_settings_v1', JSON.stringify({ quality: 'low' })));
  await ready(page);
  await page.click('#btn-campaign'); await page.click('[data-id="m1"]'); await page.click('#brief-begin');
  await page.waitForFunction(() => !!window.__controls?.chapter);
  await expect(page.locator('#chapter-title')).toHaveText('The Shepherd’s Plea');
  const result = await page.evaluate(() => {
    const g = window.__game, c = window.__controls;
    const before = g.time, grain = g.me.resources.grain;
    const blocked = g.cmd('empower', { o: 0 });
    c.updateCamera(3);
    return { before, after: g.time, blocked, unchanged: grain === g.me.resources.grain, opening: g.opening };
  });
  expect(result).toEqual({ before: 0, after: 0, blocked: null, unchanged: true, opening: true });
  await page.keyboard.press('Enter');
  await expect(page.locator('#chapter-opening')).toBeHidden();
  expect(await page.evaluate(() => window.__game.opening)).toBe(false);
  const auto = await page.evaluate(() => {
    const c = window.__controls, g = window.__game;
    c.startChapter(g.mission);
    c.updateCamera(10);
    return { opening: g.opening, chapter: c.chapter, hidden: document.getElementById('chapter-opening').hidden };
  });
  expect(auto).toEqual({ opening: false, chapter: null, hidden: true });
});

test('phone layout offers a permanent hero path and buildings stay batched', async ({ page }) => {
  await page.setViewportSize({ width: 844, height: 390 });
  await ready(page); await page.locator('.fcard').first().click();
  await page.waitForFunction(() => !!window.__controls);
  const architecture = await page.evaluate(() => {
    const g = window.__game, c = window.__controls;
    c.skipIntro();
    const h = g.spawnUnit(0, 'hero_nimrod', g.playerMain.pos.x + 6, g.playerMain.pos.z);
    h.gainHeroXp({ def: { supply: 30 } });
    g.selection = [h]; g.emit('selection');
    return g.playerMain.mesh.children.filter(o => o.isMesh).length;
  });
  expect(architecture).toBeLessThanOrEqual(10);
  await expect(page.locator('#commands .cmd-path')).toHaveCount(2);
  await page.locator('#commands .cmd-path').filter({ hasText: 'Warden' }).click();
  await expect(page.locator('.hero-path-name')).toHaveText('Warden');
  await expect(page.locator('#commands .cmd-path')).toHaveCount(0);
});
