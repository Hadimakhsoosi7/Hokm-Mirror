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
assert.deepEqual(json('Object.keys(names)'),['items','rarityDesign','chests','shopChests','road','levels','economy','cycle','rules']);
assert.equal(run('names.unity'),undefined);assert.equal(run('names.review'),undefined);
assert.equal(run('tab'),'items');
run('tab="chests";selectMobileReward("silver",5)');
assert.equal(run('mobileRewardRows.silver'),5);
assert.ok(run('mobileRewardEditor(d.chests[0],["chests",0])').includes('&quot;rewardRows&quot;,5,&quot;minCoin&quot;'));
assert.ok(run('chestEditor(d.chests[0],["chests",0],false)').includes('desktop-reward-grid'));
assert.ok(html.includes('font-size:16px'));assert.ok(html.includes('.responsive-table td:before'));
assert.deepEqual(json('[0,1,179,180,181,480,720,1440].map(instant)'),[0,1,1,1,2,3,4,8]);
assert.equal(run('d.cycle.length'),240);assert.equal(run('d.cycle.filter(c=>c==="gold").length'),52);
assert.equal(run('d.cycle[7]'),'magical');assert.equal(run('d.cycle[47]'),'giant');
for(const name of ['review','items','levels','chests','shopChests','cycle','economy','rules','unity','road','rarityDesign']){
 const rendered=run(`${name}()`);assert.ok(rendered.length>100);assert.ok(!/NaN|undefined/.test(rendered),name);
 run(`tab='${name}';render()`);assert.ok(get('view').innerHTML.length>100);
}
assert.equal(run('d.rarities.map(r=>d.items.filter(i=>i.rarity===r.id).length).join(",")'),'5,3,1,1');
assert.equal(run('d.items.find(i=>i.name==="مجسمه سیمرغ").level'),9);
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
for(const r of model.rarityDesign.rarities){for(const k of ['DonateValue','DonateXp','DonateCoin'])assert.equal(r.donation[k],null);assert.equal(r.donation.byTrophy.length,11);assert.ok(r.donation.byTrophy.every(p=>p.DonateRequestCount===null&&p.MaxUserDonate===null));}
for(const p of model.store.coinPacks)assert.equal(p.coins/p.cashCost,600);
assert.equal(run('totals(d.items.find(i=>i.rarity==="common")).gold'),common.curve.reduce((s,p)=>s+p.coin,0));
run('change(["rarityDesign","rarities",0,"CoinCost"],"30","number")');assert.equal(run('d.rarityDesign.rarities[0].GemCost'),.05);run('undo()');
run('change(["rarityDesign","rarities",0,"curve",14,"coin"],"300000","number")');assert.equal(run('totals(d.items.find(i=>i.rarity==="common")).gold'),common.curve.reduce((s,p)=>s+p.coin,0)-30000);run('undo()');
run('change(["rarityDesign","rarities",0,"donation","DonateCoin"],"","number")');assert.equal(run('d.rarityDesign.rarities[0].donation.DonateCoin'),null);
run('const oldNoRarity=structuredClone(d);delete oldNoRarity.rarityDesign;migrateUI(oldNoRarity);validate(oldNoRarity)');assert.equal(run('oldNoRarity.rarityDesign.rarities[0].GemCost'),.025);
const grid=Array.from({length:11},(_,i)=>i*1000);
assert.deepEqual(model.balance.stages.map(s=>s.trophies),grid);
const endpoints=[[[4,19],[21,99],[24,114]],[[8,38],[84,399],[96,456]],[[20,94],[240,1128],[240,1128]],[[70,329],[472,2220],[472,2220]]];
model.chests.forEach((c,i)=>{
 assert.deepEqual(c.rewardRows.map(r=>r.trophies),grid);
 c.rewardRows.forEach((r,j)=>['totalCards','minCoin','maxCoin'].forEach((k,index)=>{const [lo,hi]=endpoints[i][index];assert.equal(r[k],Math.round(lo+(hi-lo)*j/10));}));
});
model.shopChests.forEach(c=>assert.deepEqual(c.rewardRows.map(r=>r.trophies),grid));
const shopEndpoints=[[[81,129],[615,975]],[[162,258],[1650,2700]],[[240,360],[4350,6450]]];
model.shopChests.forEach((c,i)=>{
 assert.equal(c.cashCost,[15,40,100][i]);assert.equal(c.pureLegendary,false);
 c.rewardRows.forEach((r,j)=>{for(const [k,index] of [['totalCards',0],['minCoin',1],['maxCoin',1]]){const [lo,hi]=shopEndpoints[i][index];assert.equal(r[k],Math.round(lo+(hi-lo)*j/10));}});
});
for(const c of [...model.chests,...model.shopChests])for(const r of c.rewardRows){assert.ok(!('minGem' in r));assert.ok(!('maxGem' in r));}
assert.ok(!run('chests()').includes('اسکناس داخل'));assert.ok(!run('shopChests()').includes('اسکناس حداقل'));
assert.ok(model.items.every(i=>i.unlockTrophies%1000===0&&i.unlockTrophies<=10000));
const expectedLegendary=[.00038,38/5/5700,.00188,329/5/600];
model.chests.forEach((c,i)=>near(Balance.contents(model,c,10000).present.legendary,expectedLegendary[i]));
for(const c of [...model.chests,...model.shopChests]){
 assert.equal(c.rewardRows.length,11);assert.equal(c.gold,undefined);
 for(const t of [0,299,300,600,999,1000,1599,2400,3399,3400,4999,5000,99999])for(const high of [t,Math.max(10000,t)]){
  const a=Balance.contents(model,c,t,high),r=Balance.row(c,t);
  assert.equal(a.n,r.totalCards);assert.equal(a.minCoin,r.minCoin);assert.equal(a.maxCoin,r.maxCoin);near(a.gold,(r.minCoin+r.maxCoin)/2);
  near(a.outcomes.reduce((s,o)=>s+o.probability,0),1);
  for(const o of a.outcomes){assert.equal(Balance.keys.reduce((s,k)=>s+o[k],0),a.n);for(const k of Balance.keys)assert.ok(Number.isInteger(o[k])&&o[k]>=0);}
  for(const k of Balance.keys)near(a.outcomes.reduce((s,o)=>s+o.probability*o[k],0),a.mean[k]);
  if(!a.locked){const stats=Balance.itemStats(a);near(Object.values(stats.items).reduce((s,i)=>s+i.copies,0),a.n);for(const i of Object.values(stats.items))assert.ok(i.present>=0&&i.present<=1+1e-10);}
 }
}
const wood=model.chests[0];assert.equal(Balance.row(wood,999).trophies,0);assert.equal(Balance.row(wood,1000).trophies,1000);assert.equal(Balance.row(wood,99999).trophies,10000);
assert.equal(Balance.contents(model,wood,0).mean.legendary,0);assert.ok(Balance.contents(model,wood,0,10000).mean.legendary>0);
assert.equal(Balance.contents(model,wood,0,10000).minCoin,21);assert.equal(Balance.contents(model,wood,10000).minCoin,99);assert.equal(Balance.contents(model,wood,10000).maxCoin,114);
const legend=model.shopChests[1];assert.equal(Balance.contents(model,legend,0).locked,true);
assert.equal(Balance.contents(model,legend,10000).n,258);assert.equal(Balance.contents(model,legend,10000).fixed.legendary,1);assert.equal(Balance.contents(model,legend,10000).present.legendary,1);
// Hand-counted case: exactly two distinct, including the one new item.
const a={pools:{common:[{id:1,owned:true},{id:2,owned:true},{id:3,owned:false}],rare:[],epic:[],legendary:[]},row:{minDiffCards:2,maxDiffCards:2,newCharacters:1},outcomes:[{probability:1,common:6,rare:0,epic:0,legendary:0}]};
const stats=Balance.itemStats(a);near(stats.items[3].present,1);near(stats.items[3].copies,3);near(stats.items[1].present,.5);near(stats.items[1].copies,1.5);
const owned=structuredClone(a);owned.pools.common.forEach(i=>i.owned=true);assert.equal(Balance.itemStats(owned).newGuaranteed,0);assert.equal(Balance.itemStats(owned).relaxed,true);
run('change(["chests",0,"rewardRows",0,"minCoin"],"20","number")');assert.equal(run('atPreview(d.chests[0]).minCoin'),99);
run('change(["balance","previewTrophies"],"0","number")');assert.equal(run('atPreview(d.chests[0]).minCoin'),20);run('undo();undo()');
run('change(["chests",0,"rewardRows",0,"minCoin"],"999999","number")');assert.equal(run('d.chests[0].rewardRows[0].minCoin'),21);
run('change(["chests",0,"rewardRows",1,"trophies"],"0","number")');assert.equal(run('d.chests[0].rewardRows[1].trophies'),1000);
run('change(["chests",0,"rewardRows",0,"maxGem"],"3","number")');assert.equal(run('d.chests[0].rewardRows[0].maxGem'),undefined);
run('change(["chests",0,"rewardRows",0,"totalCards"],"1.5","number")');assert.equal(run('d.chests[0].rewardRows[0].totalCards'),4);
run('change(["chests",0,"rareFactor"],"0","number")');assert.equal(run('d.chests[0].rareFactor'),12);
run('addRewardRow(["chests",0,"rewardRows"])');assert.equal(run('d.chests[0].rewardRows.length'),11);
run('removeRewardRow(["chests",0,"rewardRows"],0)');assert.equal(run('d.chests[0].rewardRows.length'),11);
run('removeRewardRow(["chests",0,"rewardRows"],5)');assert.equal(run('d.chests[0].rewardRows.length'),10);
run('addRewardRow(["chests",0,"rewardRows"])');assert.equal(run('d.chests[0].rewardRows.length'),11);assert.equal(run('d.chests[0].rewardRows[5].trophies'),5000);run('undo();undo()');
run(`const legacy=structuredClone(d);legacy.balanceVersion=1;delete legacy.balance.previewHighestTrophies;for(const c of [...legacy.chests,...legacy.shopChests]){const r=c.rewardRows.at(-1);c.gold=(r.minCoin+r.maxCoin)/2;c.totalCards=r.totalCards;delete c.rewardRows;}legacy.chests[0].gold=9876;migrateUI(legacy);validate(legacy)`);
assert.equal(run('legacy.balanceVersion'),5);assert.equal(run('legacy.chests[0].rewardRows.at(-1).minCoin'),99);assert.ok(run('legacy.trophyGridArchive.chests[0].rewardRows.at(-1).minCoin')>8000);
run('const savedV2=structuredClone(d);savedV2.chests[0].rewardRows[0].minCoin=20;migrateUI(savedV2);validate(savedV2)');assert.equal(run('savedV2.chests[0].rewardRows[0].minCoin'),20);
run('const oldV3=structuredClone(d);oldV3.balanceVersion=3;oldV3.chests[0].rewardRows[0].minGem=2;oldV3.chests[0].rewardRows[0].maxGem=3;oldV3.shopChests[1].pureLegendary=true;oldV3.shopChests[1].rewardRows.forEach(r=>r.totalCards=1);migrateUI(oldV3);validate(oldV3)');
assert.equal(run('oldV3.balanceVersion'),5);assert.equal(run('oldV3.shopChests[1].rewardRows.at(-1).totalCards'),258);assert.equal(run('oldV3.chests[0].rewardRows[0].minGem'),undefined);assert.equal(run('oldV3.chestEconomyArchive.chests[0].rewardRows[0].minGem'),2);
run('setCap(16)');assert.equal(run('d.levels.at(-1).gold'),null);assert.ok(run('totals(d.items[0]).missing')>0);run('undo()');
run('setCap(12)');assert.equal(run('d.levels.length'),11);run('undo()');
run('change(["rules","cashPerMinutes"],"0","number")');assert.equal(run('d.rules.cashPerMinutes'),180);
run('change(["meta","name"],"<img src=x onerror=alert(1)>","text")');assert.ok(run('rules()').includes('&lt;img'));run('undo()');
run('save();validate(JSON.parse(localStorage.getItem(KEY)))');
const s=Balance.scenario(model,10000);assert.ok(s.avgGold>0);near(s.net,s.avgGold*3-250+580+7200/7);
console.log('PASS: 11 views; all four rarity 0..14 curves, 1.5x coins and 600 conversion; 7 editable reward curves; probability/card conservation; diversity/new guarantees; current vs highest trophies; boundaries; migration; invalid edits; cap/undo; save/escaping.');
console.log('Visual browser QA unavailable: local file URL blocked by browser policy.');

run('const oldV4=structuredClone(d);oldV4.balanceVersion=4;oldV4.chests[0].rewardRows[0].minCoin=24;oldV4.shopChests[0].cashCost=17;migrateUI(oldV4);validate(oldV4)');
assert.equal(run('oldV4.chests[0].rewardRows[0].minCoin'),21);assert.equal(run('oldV4.shopChests[0].cashCost'),17);assert.equal(run('oldV4.balanceVersion'),5);
