// Run from any directory: node native/tools/export-data.mjs [--check]
import { FACTIONS } from '../../src/data.js';
import { writeFileSync, readFileSync } from 'node:fs';
const roster = {
  covenant: { units: ['laborer', 'spearman', 'archer', 'hero_nimrod'], buildings: ['city_center','granary','barracks','foundry','temple','watchtower'] },
  nephilim: { units: ['thrall','raider','champion'], buildings: ['clan_hearth','bone_pit','war_lodge'] },
};
const definitions=[];
for(const [faction, groups] of Object.entries(roster)) for(const [group, keys] of Object.entries(groups)) for(const id of keys) {
  const d=FACTIONS[faction][group][id];
  if(!d) throw new Error(`Unknown definition ${faction}/${id}`);
  const a=d.attack||{}, ab=d.ability||{}, buff=ab.buff||{}, building=group==='buildings';
  definitions.push({id,name:d.name,faction,model:d.model,requires:d.requires||'',trainedAt:d.trainedAt||'',building,
    worker:!!d.worker,hero:!!d.hero,main:!!d.main,dropoff:!!d.dropoff,cost:d.cost||{},hp:d.hp,damage:a.dmg||0,
    range:a.range||0,cooldown:a.cooldown||1,armor:d.armor||0,speed:d.speed||0,radius:building?(d.size||2):d.radius,
    sight:d.sight||12,buildTime:d.buildTime||1,favorRate:d.favorRate||0,aoe:a.aoe||0,size:d.size||0,supply:d.supply||0,
    supplyProvided:d.supplyProvided||0,trains:(d.trains||[]).filter(k=>roster[faction].units.includes(k)),tags:d.tags||[],
    bonuses:Object.entries(a.bonus||{}).map(([tag,multiplier])=>({tag,multiplier})),
    abilityName:ab.name||'',abilityType:ab.type||'',abilityCooldown:ab.cooldown||0,abilityDuration:ab.duration||0,
    abilityRadius:ab.radius||0,abilityDamage:ab.dmgMult||0,buffArmor:buff.armorAdd||0,buffSpeed:buff.spdMult||1,
    buffDamage:buff.dmgMult||1,firstHit:!!buff.firstHit});
}
const path=new URL('../unity/Assets/ShadowOfTheWatchers/Resources/BattleData.json',import.meta.url);
const content=JSON.stringify({definitions},null,2)+'\n';
if(process.argv.includes('--check')) { if(readFileSync(path,'utf8')!==content) throw new Error('BattleData.json is out of date. Run export-data.mjs.'); }
else writeFileSync(path,content);
console.log(`${definitions.length} native definitions ${process.argv.includes('--check')?'verified':'exported'} from browser data.`);
