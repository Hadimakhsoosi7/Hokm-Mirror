// Historical rarity factors; the trophy scaling and stack allocation are Hokm design.
const Balance = (()=>{
 const keys=['common','rare','epic','legendary'];
 function roomItemWeights(design) {
  const rarities=new Map(design.rarities.map(rarity=>[rarity.id,rarity]));
  const items=design.items.map((item,index)=>{
   const rarity=rarities.get(item.rarity);
   return {item,index,rarity,steps:item.maxLevel-rarity.startLevel};
  });
  const upgradeableCount=items.filter(entry=>entry.steps>0).length;
  return items.map(entry=>({
   ...entry,
   weight:entry.steps>0?100/upgradeableCount/entry.steps:0
  }));
 }

 function roomItemProgress(weightedItems, roomLevel) {
  const progress=weightedItems.reduce((sum,{item,rarity,weight})=>
   sum+(item.unlockRoomLevel<=roomLevel?(item.level-rarity.startLevel)*weight:0),0);
  return Math.min(100,progress);
 }

 function roomProgress(p, items, accountLevel) {
  let stage=0;
  let itemPercent=roomItemProgress(items,stage);
  while(stage<p.roomLevels.length && accountLevel>=p.roomLevels[stage] && itemPercent+1e-9>=p.roomItemThresholds[stage]){
   stage++;
   itemPercent=roomItemProgress(items,stage);
  }
  return {stage,itemPercent};
 }

 function pool(x,room,rarity){
  return x.items.filter(item=>item.rarity===rarity&&item.unlockRoomLevel<=room)
   .map(item=>({...item,owned:true}));
 }
 function row(c,level){return c.rewardRows.findLast(reward=>reward.accountLevel<=level)??c.rewardRows[0];}
 function contents(x,c,level){
  const room=roomProgress(x.progression,roomItemWeights(x),level).stage;
  const r=row(c,level),pools=Object.fromEntries(keys.map(k=>[k,pool(x,room,k)]));
  const locked=level<c.unlockAccountLevel;
  const n=r.totalCards;
  const {minCoin,maxCoin}=r,gold=(minCoin+maxCoin)/2;
  const mean={common:0,rare:0,epic:0,legendary:0};
  if(c.pureLegendary)mean.legendary=1;
  else {
   mean.rare=pools.rare.length?Math.max(r?.rareCards??0,n/c.rareFactor):0;
   mean.epic=pools.epic.length?Math.max(r?.epicCards??0,n/c.epicFactor):0;
   mean.legendary=pools.legendary.length&&pools.common.length?Math.max(r?.legendaryCards??0,n*pools.legendary.length/pools.common.length/c.legendaryFactor):0;
  }
  const fixed={},extra={},present={};
  for(const k of keys.slice(1)){fixed[k]=Math.floor(mean[k]);extra[k]=mean[k]-fixed[k];present[k]=Math.min(1,mean[k]);}
  const commonMax=n-keys.slice(1).reduce((a,k)=>a+fixed[k],0);
  const commonMin=commonMax-keys.slice(1).filter(k=>extra[k]>1e-10).length;
  if(commonMin<0)throw Error('تعداد کارت و ضرایب ناسازگارند؛ مجموع کمیابی‌ها از کل بیشتر است.');
  mean.common=n-mean.rare-mean.epic-mean.legendary;fixed.common=commonMin;extra.common=0;
  // Independent fractional rolls are an explicit Hokm assumption, not verified CR server code.
  let outcomes=[{probability:1,rare:fixed.rare,epic:fixed.epic,legendary:fixed.legendary}];
  for(const k of keys.slice(1))if(extra[k]>1e-10)outcomes=outcomes.flatMap(o=>[{...o,probability:o.probability*(1-extra[k])},{...o,[k]:o[k]+1,probability:o.probability*extra[k]}]);
  outcomes=outcomes.map(o=>({...o,common:n-o.rare-o.epic-o.legendary}));
  present.common=outcomes.filter(o=>o.common>0).reduce((a,o)=>a+o.probability,0);
  return {n,gold,minCoin,maxCoin,locked,pools,mean,fixed,extra,present,commonMin,commonMax,outcomes,row:r};
 }
 function choose(n,k){if(k<0||k>n)return 0;let v=1;for(let i=1;i<=Math.min(k,n-k);i++)v=v*(n-i+1)/i;return v;}
 function allocation(a,o){
  const r=a.row??{minDiffCards:1,maxDiffCards:4,newCharacters:0};
  const groups=keys.map(k=>({k,n:o[k],fresh:a.pools[k].filter(i=>!i.owned),owned:a.pools[k].filter(i=>i.owned)}));
  let configs=[{count:0,fresh:0,weight:1,parts:[]}];
  for(const g of groups){const options=[];for(let k=g.n?1:0;k<=Math.min(g.n,g.fresh.length+g.owned.length,r.maxDiffCards);k++)for(let j=0;j<=Math.min(k,g.fresh.length);j++){const weight=choose(g.fresh.length,j)*choose(g.owned.length,k-j);if(weight)options.push({k,j,weight});}configs=configs.flatMap(c=>options.filter(v=>c.count+v.k<=r.maxDiffCards).map(v=>({count:c.count+v.k,fresh:c.fresh+v.j,weight:c.weight*v.weight,parts:[...c.parts,v]})));}
  // If requested maximum is below the number of active rarities, keep one per rarity.
  if(!configs.length&&r.maxDiffCards<4)return {...allocation({...a,row:{...r,maxDiffCards:4}},o),relaxed:true};
  if(!configs.length)throw Error('هیچ ترکیب معتبر آیتم برای این پاداش وجود ندارد.');
  const greatest=Math.max(...configs.map(c=>c.count)),least=Math.min(r.minDiffCards,greatest);
  configs=configs.filter(c=>c.count>=least);
  const fresh=Math.min(r.newCharacters,Math.max(...configs.map(c=>c.fresh)));
  configs=configs.filter(c=>c.fresh>=fresh);
  const counts=[...new Set(configs.map(c=>c.count))],weights=new Map(counts.map(n=>[n,configs.filter(c=>c.count===n).reduce((v,c)=>v+c.weight,0)]));
  const items=Object.fromEntries(keys.flatMap(k=>a.pools[k].map(i=>[i.id,{present:0,copies:0}])));
  for(const c of configs){const p=c.weight/weights.get(c.count)/counts.length;groups.forEach((g,index)=>{const v=c.parts[index];if(!v.k)return;for(const [group,selected] of [[g.fresh,v.j],[g.owned,v.k-v.j]])for(const i of group){const hit=p*selected/group.length;items[i.id].present+=hit;items[i.id].copies+=hit*g.n/v.k;}});}
  return {items,minDistinct:Math.min(...counts),maxDistinct:Math.max(...counts),newGuaranteed:fresh,relaxed:fresh<r.newCharacters||least<r.minDiffCards||Math.min(...counts)>r.maxDiffCards};
 }
 function itemStats(a){const items={};let relaxed=false,minDistinct=Infinity,maxDistinct=0,newGuaranteed=Infinity;for(const o of a.outcomes){const v=allocation(a,o);for(const [id,s] of Object.entries(v.items)){items[id]??={present:0,copies:0};items[id].present+=o.probability*s.present;items[id].copies+=o.probability*s.copies;}relaxed||=v.relaxed;minDistinct=Math.min(minDistinct,v.minDistinct);maxDistinct=Math.max(maxDistinct,v.maxDistinct);newGuaranteed=Math.min(newGuaranteed,v.newGuaranteed);}return {items,minDistinct,maxDistinct,newGuaranteed,relaxed};}
 return {keys,pool,row,contents,itemStats,roomItemWeights,roomProgress};
})();
if(typeof module!=='undefined')module.exports=Balance;
