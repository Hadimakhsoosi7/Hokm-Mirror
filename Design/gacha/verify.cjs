const fs=require('fs'),vm=require('vm'),assert=require('assert/strict'),path=require('path');
const Balance=require('./balance-core.js');
const html=fs.readFileSync(path.join(__dirname,'GameDesign-gacha.html'),'utf8');
const seed=html.match(/<script id="seed" type="application\/json">([\s\S]*?)<\/script>/)[1];
const script=html.match(/<script>\s*([\s\S]*?)<\/script>/)[1];
const nodes=new Map();const get=id=>{if(!nodes.has(id))nodes.set(id,{textContent:id==='seed'?seed:'',innerHTML:'',addEventListener(){},querySelectorAll(){return []}});return nodes.get(id)};
const saved=new Map(),ctx=vm.createContext({document:{getElementById:get,addEventListener(){}},structuredClone,localStorage:{getItem:k=>saved.get(k),setItem:(k,v)=>saved.set(k,v)},confirm:()=>true,setTimeout,clearTimeout,console});
vm.runInContext(script,ctx);const run=s=>vm.runInContext(s,ctx),json=s=>JSON.parse(run('JSON.stringify('+s+')'));
const near=(a,b,t=1e-9)=>assert.ok(Math.abs(a-b)<t,`${a} != ${b}`);
run('validate(d)');
assert.deepEqual(json('Object.keys(names)'),['accountProgression','items','rarityDesign','chests','shopChests','levels','economy','cycle','rules']);
assert.equal(run('names.unity'),undefined);assert.equal(run('names.review'),undefined);
assert.equal(run('tab'),'accountProgression');
run('tab="chests";selectMobileReward("silver",5)');
assert.equal(run('mobileRewardRows.silver'),5);
assert.ok(run('mobileRewardEditor(d.chests[0],["chests",0])').includes('&quot;rewardRows&quot;,5,&quot;minCoin&quot;'));
assert.ok(run('chestEditor(d.chests[0],["chests",0],false)').includes('desktop-reward-grid'));
assert.ok(html.includes('font-size:16px'));assert.ok(html.includes('.responsive-table td:before'));
assert.deepEqual(json('[0,1,179,180,181,480,720,1440].map(instant)'),[0,1,1,1,2,3,4,8]);
assert.equal(run('d.cycle.length'),240);assert.equal(run('d.cycle.filter(c=>c==="gold").length'),52);
assert.equal(run('d.cycle[7]'),'magical');assert.equal(run('d.cycle[47]'),'giant');
for(const name of ['review','items','levels','chests','shopChests','cycle','economy','rules','unity','rarityDesign','accountProgression']){
 const rendered=run(`${name}()`);assert.ok(rendered.length>100);assert.ok(!/NaN|undefined/.test(rendered),name);
 run(`tab='${name}';render()`);assert.ok(get('view').innerHTML.length>100);
}
assert.equal(run('d.rarities.map(r=>d.items.filter(i=>i.rarity===r.id).length).join(",")'),'6,4,2,1');
assert.equal(run('d.items.find(i=>i.name==="تخت پادشاهی").level'),9);
assert.deepEqual(json('d.items.filter(i=>i.unlockAccountLevel===3).map(i=>[i.id,i.rarity])'),[[1,'common'],[3,'common'],[7,'rare'],[8,'epic'],[6,'legendary']]);
assert.ok(run('d.items.every(i=>i.unlockAccountLevel>=3&&!i.owned)'));
assert.ok(run('Balance.keys.every(r=>Balance.pool(d,2,r).length===0)'));
assert.deepEqual(json('d.progression.roomLevels'),[3,5,7,9,11,13]);
assert.ok(run('d.items.every(i=>i.id!==2)'));
assert.deepEqual(json('d.chests.map(c=>accountChestContents(d,c,3).pools.common.map(i=>i.id))'),Array.from({length:4},()=>[1,3]));
assert.deepEqual(json('d.chests.map(c=>Balance.keys.map(r=>accountChestContents(d,c,3).pools[r].map(i=>i.id)))'),Array.from({length:4},()=>[[1,3],[7],[8],[6]]));
assert.equal(run('accountChestContents(d,d.chests[0],13).pools.legendary[0].id'),6);
assert.equal(run('accountChestContents(d,d.chests[0],4).minCoin'),29);
assert.equal(run('accountChestContents(d,d.chests[0],15).minCoin'),99);
assert.equal(run('typeof simulateAccount'),'undefined');
assert.ok(run('accountProgression().includes("معنی ستون‌ها") && accountProgression().includes("سکهٔ تجمعی تا این لول")'));
assert.ok(!run('accountProgression().includes("روز با فشار میز گران")'));
assert.deepEqual(json('accountUpgradePlan(d).slice(3,4).map(({cards,coins,xp})=>[cards,coins,xp])'),[[32,226,30]]);
assert.equal(run('accountUpgradePlan(d).reduce((total,step)=>total+step.coins,0)'),400428);
assert.equal(run('accountUpgradePlan(d).some(step=>step.invalid)'),false);
assert.deepEqual(json('[1,2,3,1000,1010,30000].map(games=>accountMatchXp(d.progression,games))'),[1,2,3,1000,1001,3000]);
assert.deepEqual(json('d.economy.tables.map(table=>table.xp)'),[1,1,1,1,1]);
assert.ok(run('economy().includes("XP پایه") && economy().includes("XP پایهٔ مشترک")'));
run('const oldTableXp=structuredClone(d);delete oldTableXp.progression.matchXpPerGame;oldTableXp.economy.tables[0].xp=15;oldTableXp.economy.tables[0].entry=125;migrateUI(oldTableXp);validate(oldTableXp)');
assert.equal(run('oldTableXp.economy.tables[0].xp'),1);
assert.equal(run('oldTableXp.economy.tables[0].entry'),125);
run('const oldCatalog=structuredClone(d);delete oldCatalog.progression;oldCatalog.itemCatalogVersion=2;oldCatalog.items=[...oldCatalog.items.filter(i=>i.id===1||i.id===3),{id:2,name:"اتاق"},{id:6,name:"مبل"}];oldCatalog.items[0].cards=17;migrateUI(oldCatalog);validate(oldCatalog)');
assert.equal(run('oldCatalog.items.find(i=>i.id===1).cards'),17);
assert.deepEqual(json('oldCatalog.items.filter(i=>i.unlockAccountLevel===3).map(i=>i.id).sort((a,b)=>a-b)'),[1,3,6,7,8]);
run('const oldStarter=structuredClone(d);oldStarter.itemCatalogVersion=3;Object.assign(oldStarter.items.find(i=>i.id===6),{owned:true,unlockAccountLevel:1,cards:7});Object.assign(oldStarter.items.find(i=>i.id===4),{owned:false,unlockAccountLevel:5});oldStarter.progression.thresholds[14]=12000;migrateUI(oldStarter);validate(oldStarter)');
assert.deepEqual(json('oldStarter.items.filter(i=>i.unlockAccountLevel===3).map(i=>i.id).sort((a,b)=>a-b)'),[1,3,6,7,8]);
assert.deepEqual(json('oldStarter.items.filter(i=>i.id===6).map(i=>[i.unlockAccountLevel,i.owned,i.cards])'),[[3,false,7]]);
assert.equal(run('oldStarter.progression.thresholds[14]'),12000);
run('const oldV4Starter=structuredClone(d);oldV4Starter.itemCatalogVersion=4;for(const item of oldV4Starter.items.filter(i=>i.unlockAccountLevel===3)){item.unlockAccountLevel=1;item.owned=true;}migrateUI(oldV4Starter);validate(oldV4Starter)');
assert.ok(run('oldV4Starter.items.every(i=>i.unlockAccountLevel>=3&&!i.owned)'));
run('const oldV5Starter=structuredClone(d);oldV5Starter.itemCatalogVersion=5;oldV5Starter.items.find(i=>i.id===4).unlockAccountLevel=3;oldV5Starter.items.find(i=>i.id===6).unlockAccountLevel=13;migrateUI(oldV5Starter);validate(oldV5Starter)');
assert.deepEqual(json('oldV5Starter.items.filter(i=>i.unlockAccountLevel===3).map(i=>i.id).sort((a,b)=>a-b)'),[1,3,6,7,8]);
assert.equal(run('oldV5Starter.items.find(i=>i.id===4).unlockAccountLevel'),5);
assert.ok(html.includes('margin:0 252px 0 0'));assert.ok(!/__UI_|__DATA__|__FONT__/.test(html));
assert.ok(run('chests()').includes('minCoin'));assert.ok(run('chests()').includes('maxDiffCards'));
const model=json('d');
const common=model.rarityDesign.rarities[0];
const legendary=model.rarityDesign.rarities.find(r=>r.id==='legendary');
assert.equal(legendary.configured,true);assert.equal(legendary.startLevel,9);assert.equal(legendary.CoinCost,60000);assert.equal(legendary.GemCost,100);
assert.deepEqual(legendary.curve.map(r=>r.count),[0,0,0,0,0,0,0,0,1,2,4,10,20,50,100]);
assert.deepEqual(legendary.curve.map(r=>r.coin),[0,0,0,0,0,0,0,0,0,7500,30000,75000,150000,240000,330000]);
assert.deepEqual(legendary.curve.map(r=>r.xp),[0,0,0,0,0,0,0,0,0,250,600,800,1600,2560,3520]);
assert.deepEqual(json('totals(d.items.find(i=>i.rarity==="legendary"))'),{gold:832500,cards:186,xp:9330,missing:0});
run('const rarityV3=structuredClone(d);rarityV3.rarityDesign.version=3;rarityV3.rarityDesign.coinsPerCash=750;rarityV3.rarityDesign.rarities[0].curve[14].coin=111111;rarityV3.rarityDesign.rarities[1].curve[14].coin=222222;rarityV3.rarityDesign.rarities[2].curve[14].coin=333333;rarityV3.rarityDesign.rarities[3].configured=false;migrateUI(rarityV3);validate(rarityV3)');
assert.equal(run('rarityV3.rarityDesign.version'),4);assert.equal(run('rarityV3.rarityDesign.rarities[3].GemCost'),80);
assert.deepEqual(json('rarityV3.rarityDesign.rarities.slice(0,3).map(r=>r.curve[14].coin)'),[111111,222222,333333]);
const epic=model.rarityDesign.rarities.find(r=>r.id==='epic');
assert.equal(epic.configured,true);assert.equal(epic.startLevel,6);assert.equal(epic.CoinCost,1500);assert.equal(epic.GemCost,2.5);
assert.deepEqual(epic.curve.map(r=>r.count),[0,0,0,0,0,1,2,4,10,20,50,100,200,400,800]);
assert.deepEqual(epic.curve.map(r=>r.coin),[0,0,0,0,0,0,600,3000,6000,12000,30000,75000,150000,240000,330000]);
assert.deepEqual(epic.curve.map(r=>r.xp),[0,0,0,0,0,0,25,100,200,400,600,800,1600,2560,3520]);
assert.equal(run('totals(d.items.find(i=>i.rarity==="epic")).gold'),epic.curve.slice(6).reduce((s,r)=>s+r.coin,0));
assert.equal(run('totals(d.items.find(i=>i.rarity==="epic")).cards'),epic.curve.slice(6).reduce((s,r)=>s+r.count,0));
assert.equal(run('totals(d.items.find(i=>i.rarity==="epic")).xp'),epic.curve.slice(6).reduce((s,r)=>s+r.xp,0));
run('const rarityV2=structuredClone(d);rarityV2.rarityDesign.version=2;rarityV2.rarityDesign.coinsPerCash=750;rarityV2.rarityDesign.rarities[0].curve[14].coin=111111;rarityV2.rarityDesign.rarities[1].curve[14].coin=222222;rarityV2.rarityDesign.rarities[2].configured=false;migrateUI(rarityV2);validate(rarityV2)');
assert.equal(run('rarityV2.rarityDesign.version'),4);assert.equal(run('rarityV2.rarityDesign.rarities[2].GemCost'),2);assert.equal(run('rarityV2.rarityDesign.rarities[0].curve[14].coin'),111111);assert.equal(run('rarityV2.rarityDesign.rarities[1].curve[14].coin'),222222);
const rare=model.rarityDesign.rarities.find(r=>r.id==='rare');
assert.equal(rare.configured,true);assert.equal(rare.startLevel,3);assert.equal(rare.CoinCost,150);assert.equal(rare.GemCost,.25);
assert.deepEqual(rare.curve.map(r=>r.count),[0,0,1,2,4,10,20,50,100,200,400,800,1000,2000,5000]);
assert.deepEqual(rare.curve.map(r=>r.coin),[0,0,0,75,225,600,1500,3000,6000,12000,30000,75000,150000,240000,330000]);
assert.deepEqual(rare.curve.map(r=>r.xp),[0,0,0,6,10,25,50,100,200,400,600,800,1600,2560,3520]);
assert.equal(run('totals(d.items.find(i=>i.rarity==="rare")).gold'),rare.curve.slice(3).reduce((s,r)=>s+r.coin,0));
assert.equal(run('totals(d.items.find(i=>i.rarity==="rare")).cards'),rare.curve.slice(3).reduce((s,r)=>s+r.count,0));
run('const rarityV1=structuredClone(d);rarityV1.rarityDesign.version=1;rarityV1.rarityDesign.rarities[0].curve[14].coin=123456;rarityV1.rarityDesign.rarities[1].configured=false;migrateUI(rarityV1);validate(rarityV1)');
assert.equal(run('rarityV1.rarityDesign.version'),4);assert.equal(run('rarityV1.rarityDesign.rarities[0].curve[14].coin'),123456);assert.equal(run('rarityV1.rarityDesign.rarities[1].configured'),true);
assert.deepEqual(common.curve.map(r=>r.index),Array.from({length:15},(_,i)=>i));
assert.deepEqual(common.curve.map(r=>r.count),[1,2,4,10,20,50,100,200,400,800,1000,2000,5000,8000,11000]);
assert.deepEqual(common.curve.map(r=>r.coin),[0,8,30,75,225,600,1500,3000,6000,12000,30000,75000,150000,240000,330000]);
assert.deepEqual(common.curve.map(r=>r.xp),[0,4,5,6,10,25,50,100,200,400,600,800,1600,2560,3520]);
assert.equal(common.CoinCost,15);assert.equal(common.GemCost,.025);
for(const r of model.rarityDesign.rarities){for(const k of ['DonateValue','DonateXp','DonateCoin'])assert.equal(r.donation[k],null);assert.equal(r.donation.byAccountLevel.length,11);assert.ok(r.donation.byAccountLevel.every(p=>p.DonateRequestCount===null&&p.MaxUserDonate===null));}
for(const p of model.store.coinPacks)assert.equal(p.coins/p.cashCost,600);
assert.equal(run('totals(d.items.find(i=>i.rarity==="common")).gold'),common.curve.reduce((s,p)=>s+p.coin,0));
run('change(["rarityDesign","rarities",0,"CoinCost"],"30","number")');assert.equal(run('d.rarityDesign.rarities[0].GemCost'),.05);run('undo()');
run('change(["rarityDesign","rarities",0,"curve",14,"coin"],"300000","number")');assert.equal(run('totals(d.items.find(i=>i.rarity==="common")).gold'),common.curve.reduce((s,p)=>s+p.coin,0)-30000);run('undo()');
run('change(["rarityDesign","rarities",0,"donation","DonateCoin"],"","number")');assert.equal(run('d.rarityDesign.rarities[0].donation.DonateCoin'),null);
run('const oldNoRarity=structuredClone(d);delete oldNoRarity.rarityDesign;migrateUI(oldNoRarity);validate(oldNoRarity)');assert.equal(run('oldNoRarity.rarityDesign.rarities[0].GemCost'),.025);
const grid=Array.from({length:11},(_,i)=>i+3);
const endpoints=[[[4,19],[21,99],[24,114]],[[8,38],[84,399],[96,456]],[[20,94],[240,1128],[240,1128]],[[70,329],[472,2220],[472,2220]]];
model.chests.forEach((c,i)=>{
 assert.deepEqual(c.rewardRows.map(r=>r.accountLevel),grid);
 c.rewardRows.forEach((r,j)=>['totalCards','minCoin','maxCoin'].forEach((k,index)=>{const [lo,hi]=endpoints[i][index];assert.equal(r[k],Math.round(lo+(hi-lo)*j/10));}));
});
model.shopChests.forEach(c=>assert.deepEqual(c.rewardRows.map(r=>r.accountLevel),grid));
const shopEndpoints=[[[81,129],[615,975]],[[162,258],[1650,2700]],[[240,360],[4350,6450]]];
model.shopChests.forEach((c,i)=>{
 assert.equal(c.cashCost,[15,40,100][i]);assert.equal(c.pureLegendary,false);
 c.rewardRows.forEach((r,j)=>{for(const [k,index] of [['totalCards',0],['minCoin',1],['maxCoin',1]]){const [lo,hi]=shopEndpoints[i][index];assert.equal(r[k],Math.round(lo+(hi-lo)*j/10));}});
});
for(const c of [...model.chests,...model.shopChests])for(const r of c.rewardRows){assert.ok(!('minGem' in r));assert.ok(!('maxGem' in r));}
assert.ok(!run('chests()').includes('اسکناس داخل'));assert.ok(!run('shopChests()').includes('اسکناس حداقل'));
assert.ok(model.items.every(i=>!('unlockTrophies' in i)));
assert.ok(!Object.keys(model.balance).some(key=>key.startsWith('monthly')));
assert.deepEqual(model.progression.thresholds,[0,1,3,100,125,240,400,620,970,1490,2700,3510,5120,6970,11560]);
const expectedLegendary=[19/6/10000,38/6/5700,94/6/10000,329/6/600];
model.chests.forEach((c,i)=>near(Balance.contents(model,c,15).present.legendary,expectedLegendary[i]));
for(const c of [...model.chests,...model.shopChests]){
 assert.equal(c.rewardRows.length,11);assert.equal(c.gold,undefined);
 for(let level=2;level<=15;level++){
  const a=Balance.contents(model,c,level),r=Balance.row(c,level);
  assert.equal(a.n,r.totalCards);assert.equal(a.minCoin,r.minCoin);assert.equal(a.maxCoin,r.maxCoin);near(a.gold,(r.minCoin+r.maxCoin)/2);
  near(a.outcomes.reduce((s,o)=>s+o.probability,0),1);
  for(const o of a.outcomes){assert.equal(Balance.keys.reduce((s,k)=>s+o[k],0),a.n);for(const k of Balance.keys)assert.ok(Number.isInteger(o[k])&&o[k]>=0);}
  for(const k of Balance.keys)near(a.outcomes.reduce((s,o)=>s+o.probability*o[k],0),a.mean[k]);
  if(!a.locked){const stats=Balance.itemStats(a);near(Object.values(stats.items).reduce((s,i)=>s+i.copies,0),a.n);for(const i of Object.values(stats.items))assert.ok(i.present>=0&&i.present<=1+1e-10);}
 }
}
const wood=model.chests[0];
assert.equal(Balance.row(wood,2).accountLevel,3);assert.equal(Balance.row(wood,4).accountLevel,4);assert.equal(Balance.row(wood,15).accountLevel,13);
assert.equal(Balance.contents(model,wood,3).minCoin,21);assert.equal(Balance.contents(model,wood,15).minCoin,99);assert.equal(Balance.contents(model,wood,15).maxCoin,114);
const floors=[[[13,1,0],[21,2,0]],[[32,5,0],[51,8,0]],[[48,16,1],[72,24,1]]];
model.shopChests.forEach((chest,i)=>{
 assert.equal(Balance.contents(model,chest,2).locked,true);
 for(let level=3;level<=15;level++){
  const result=Balance.contents(model,chest,level);
  assert.equal(result.locked,false);
  const [start,end]=floors[i];
  const expected=start.map((n,k)=>Math.round(n+(end[k]-n)*Math.min(level-3,10)/10));
  assert.deepEqual([result.row.rareCards,result.row.epicCards,result.row.legendaryCards],expected);
  assert.equal(result.fixed.legendary,expected[2]);
  assert.equal(result.present.legendary===1,i===2);
 }
});
// Hand-counted case: exactly two distinct, including the one new item.
const a={pools:{common:[{id:1,owned:true},{id:2,owned:true},{id:3,owned:false}],rare:[],epic:[],legendary:[]},row:{minDiffCards:2,maxDiffCards:2,newCharacters:1},outcomes:[{probability:1,common:6,rare:0,epic:0,legendary:0}]};
const stats=Balance.itemStats(a);near(stats.items[3].present,1);near(stats.items[3].copies,3);near(stats.items[1].present,.5);near(stats.items[1].copies,1.5);
const owned=structuredClone(a);owned.pools.common.forEach(i=>i.owned=true);assert.equal(Balance.itemStats(owned).newGuaranteed,0);assert.equal(Balance.itemStats(owned).relaxed,true);
run('change(["progression","previewLevel"],"15","number")');
run('change(["chests",0,"rewardRows",0,"minCoin"],"20","number")');assert.equal(run('atPreview(d.chests[0]).minCoin'),99);
run('change(["progression","previewLevel"],"3","number")');assert.equal(run('atPreview(d.chests[0]).minCoin'),20);run('undo();undo();undo()');
run('change(["chests",0,"rewardRows",0,"minCoin"],"999999","number")');assert.equal(run('d.chests[0].rewardRows[0].minCoin'),21);
run('change(["chests",0,"rewardRows",1,"accountLevel"],"3","number")');assert.equal(run('d.chests[0].rewardRows[1].accountLevel'),4);
run('change(["chests",0,"rewardRows",0,"maxGem"],"3","number")');assert.equal(run('d.chests[0].rewardRows[0].maxGem'),undefined);
run('change(["chests",0,"rewardRows",0,"totalCards"],"1.5","number")');assert.equal(run('d.chests[0].rewardRows[0].totalCards'),4);
run('change(["chests",0,"rareFactor"],"0","number")');assert.equal(run('d.chests[0].rareFactor'),12);
run('addRewardRow(["chests",0,"rewardRows"])');assert.equal(run('d.chests[0].rewardRows.at(-1).accountLevel'),14);run('undo()');
run('removeRewardRow(["chests",0,"rewardRows"],0)');assert.equal(run('d.chests[0].rewardRows.length'),11);
run('removeRewardRow(["chests",0,"rewardRows"],5)');assert.equal(run('d.chests[0].rewardRows.length'),10);
run('addRewardRow(["chests",0,"rewardRows"])');assert.equal(run('d.chests[0].rewardRows.length'),11);assert.equal(run('d.chests[0].rewardRows[5].accountLevel'),8);run('undo();undo()');
run(`const legacy=structuredClone(d);
legacy.balanceVersion=5;
legacy.balance.monthlyLegendaryUnlock=10000;
legacy.balance.monthlyLegendaryCopies=2;
legacy.progression.earlyBonuses=[19,48];
legacy.progression.thresholds.splice(1,3,20,70,110);
legacy.progression.rewardLevels=Array.from({length:11},(_,i)=>i+3);
for(const chest of [...legacy.chests,...legacy.shopChests]){
 chest.unlockTrophies=10000;delete chest.unlockAccountLevel;
 chest.rewardRows=chest.rewardRows.map(({accountLevel,...row})=>({...row,trophies:(accountLevel-3)*1000}));
}
for(const rarity of legacy.rarityDesign.rarities){
 rarity.donation.byTrophy=rarity.donation.byAccountLevel.map(({accountLevel,...row})=>({...row,trophies:(accountLevel-3)*1000}));
 delete rarity.donation.byAccountLevel;
}
legacy.rarityDesign.rarities[0].donation.byTrophy[1].DonateRequestCount=7;
legacy.shopChests[0].cashCost=17;
legacy.shopChests[1].rewardRows[0].rareCards=0;
legacy.shopChests[1].rewardRows[0].epicCards=0;
legacy.shopChests[1].rewardRows[0].legendaryCards=1;
legacy.shopChests[2].rewardRows[0].epicCards=17;
migrateUI(legacy);validate(legacy)`);
assert.equal(run('legacy.shopChests[0].cashCost'),17);
assert.equal(run('legacy.shopChests[1].rewardRows[0].legendaryCards'),0);
assert.equal(run('legacy.shopChests[2].rewardRows[0].epicCards'),17);
assert.ok(run('legacy.shopChests.every(chest=>!accountChestContents(legacy,chest,3).locked)'));
assert.equal(run('legacy.rarityDesign.rarities[0].donation.byAccountLevel[1].DonateRequestCount'),7);
assert.ok(!run('Object.keys(legacy.balance).some(key=>key.startsWith("monthly"))'));
assert.deepEqual(json('legacy.progression.thresholds.slice(0,4)'),[0,1,3,110]);
assert.equal(run('legacy.progression.earlyBonuses'),undefined);
run('setCap(16)');assert.equal(run('d.levels.at(-1).gold'),null);assert.ok(run('totals(d.items[0]).missing')>0);run('undo()');
run('setCap(12)');assert.equal(run('d.levels.length'),11);run('undo()');
run('change(["rules","cashPerMinutes"],"0","number")');assert.equal(run('d.rules.cashPerMinutes'),180);
run('change(["meta","name"],"<img src=x onerror=alert(1)>","text")');assert.ok(run('rules()').includes('&lt;img'));run('undo()');
run('save();validate(JSON.parse(localStorage.getItem(KEY)))');
console.log('PASS: 12 views, account/room progression, timed chest cycle and economy, rarity curves, reward curves, probability conservation, migration and save/undo.');


run('const oldV4=structuredClone(d);oldV4.balanceVersion=4;oldV4.chests[0].rewardRows[0].minCoin=24;oldV4.shopChests[0].cashCost=17;migrateUI(oldV4);validate(oldV4)');
assert.equal(run('oldV4.chests[0].rewardRows[0].minCoin'),21);assert.equal(run('oldV4.shopChests[0].cashCost'),17);assert.equal(run('oldV4.balanceVersion'),6);
