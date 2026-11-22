// Historical rarity factors; the trophy scaling and stack allocation are Hokm design.
const Balance = (()=>{
 const keys=['common','rare','epic','legendary'];
 function stage(x,t){return x.balance.stages.filter(s=>t>=s.trophies).at(-1)||x.balance.stages[0];}
 function pool(x,t,k,accountLevel){return x.items.filter(i=>i.rarity===k&&(accountLevel==null
  ?i.unlockTrophies!==null&&i.unlockTrophies<=t:i.unlockAccountLevel<=accountLevel))
  .map(i=>accountLevel==null?i:{...i,owned:true});}
 function row(c,t){return c.rewardRows?.filter(r=>t>=r.trophies).at(-1)||c.rewardRows?.[0];}
 function contents(x,c,t,unlockedTrophies=t,accountLevel){
  const s=stage(x,t),r=row(c,t),pools=Object.fromEntries(keys.map(k=>[k,pool(x,unlockedTrophies,k,accountLevel)]));
  const locked=unlockedTrophies<c.unlockTrophies||(c.pureLegendary&&pools.legendary.length===0);
  const n=r?r.totalCards:c.pureLegendary?1:Math.max(1,Math.round(c.totalCards*s.cardScale));
  const minCoin=r?r.minCoin:Math.round(c.gold*(c.pureLegendary?1:s.goldScale)),maxCoin=r?r.maxCoin:minCoin,gold=(minCoin+maxCoin)/2;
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
 function scenario(x,t,unlockedTrophies=t){
  const cs=x.cycle.map(id=>x.chests.find(c=>c.id===id)),avgHours=cs.reduce((a,c)=>a+c.hours,0)/cs.length;
  const opens=Math.min(x.rules.freeChestOpenPerDay,x.rules.freeMatchesPerDay*x.rules.freeMatchWinRate/100,avgHours?24/avgHours:Infinity);
  const avgGold=cs.reduce((a,c)=>a+contents(x,c,t,unlockedTrophies).gold,0)/cs.length;
  const minGold=cs.reduce((a,c)=>a+contents(x,c,t,unlockedTrophies).minCoin,0)/cs.length,maxGold=cs.reduce((a,c)=>a+contents(x,c,t,unlockedTrophies).maxCoin,0)/cs.length;
  const mean=Object.fromEntries(keys.map(k=>[k,cs.reduce((a,c)=>a+contents(x,c,t,unlockedTrophies).mean[k],0)/cs.length]));
  const table=x.economy.tables.find(v=>v.id===x.rules.freeTableId);
  const match=table?x.rules.freeMatchesPerDay*(x.rules.freeMatchWinRate/100*table.reward-table.entry):0;
  const pass=x.economy.pass.freeCoins.reduce((a,b)=>a+b,0)/30,daily=x.economy.daily.coins.reduce((a,b)=>a+b,0)/7;
  const net=opens*avgGold+match+pass+daily;
  const monthlyLegendary=unlockedTrophies>=x.balance.monthlyLegendaryUnlock&&pool(x,unlockedTrophies,'legendary').length?x.balance.monthlyLegendaryCopies:0;
  return {opens,avgHours,avgGold,minGold,maxGold,mean,match,pass,daily,net,monthlyLegendary,legendaryPerMonth:opens*mean.legendary*30+monthlyLegendary};
 }
 return {keys,stage,pool,row,contents,itemStats,scenario};
})();
if(typeof module!=='undefined')module.exports=Balance;
