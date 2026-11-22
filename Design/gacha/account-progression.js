function syncAccountTableXp(design) {
 design.progression.matchXpPerGame = defaults.progression.matchXpPerGame;
 for (const table of design.economy.tables) table.xp = design.progression.matchXpPerGame;
 return design;
}

function migrateAccountProgression(design) {
 if (design.itemCatalogVersion === defaults.itemCatalogVersion && design.progression) return syncAccountTableXp(design);
 if ([3,4,5].includes(design.itemCatalogVersion) && design.progression) {
  for (const id of [1,3,4,6,7,8]) {
   const item = design.items.find(candidate => candidate.id === id);
   const model = defaults.items.find(candidate => candidate.id === id);
   if (item) {
    if (design.itemCatalogVersion === 3) item.rarity = model.rarity;
    item.unlockAccountLevel = model.unlockAccountLevel;
    item.owned = model.owned;
    const start = design.rarities.find(rarity => rarity.id === item.rarity).startLevel;
    item.maxLevel = Math.max(start,item.maxLevel);
    item.level = Math.max(start,item.level);
   } else {
    const start = design.rarities.find(rarity => rarity.id === model.rarity).startLevel;
    design.items.push({...model, maxLevel:Math.min(model.maxLevel,design.meta.maxLevel), level:start});
   }
  }
  for (const item of design.items) item.unlockAccountLevel = Math.max(3,item.unlockAccountLevel);
  design.itemCatalogVersion = defaults.itemCatalogVersion;
  design.meta.notes = defaults.meta.notes;
  design.decisions[0] = structuredClone(defaults.decisions[0]);
  return syncAccountTableXp(design);
 }
 const previous = design.items;
 const retired = new Set(['اتاق','چراغ','مبل','سنتور','مجسمه سیمرغ']);
 const consumed = new Set();
 design.items = defaults.items.map(item => {
  const saved = previous.find(candidate => candidate.name === item.name ||
   (item.id === 8 && candidate.name === 'مجسمه شیر') ||
   (item.id === 7 && candidate.name === 'صندوقچه تزئینی'));
  if (!saved) return {...item, maxLevel:Math.min(item.maxLevel, design.meta.maxLevel), level:design.rarities.find(r=>r.id===item.rarity).startLevel};
  consumed.add(saved);
  const start = design.rarities.find(r => r.id === item.rarity).startLevel;
  const cap = Math.max(start, Math.min(item.maxLevel, saved.maxLevel, design.meta.maxLevel));
  return {...item, icon:saved.icon, cards:saved.cards, maxLevel:cap,
   level:Math.max(start, Math.min(cap, saved.level)), owned:item.unlockAccountLevel===3 || item.id===6?item.owned:saved.owned};
 });
 let nextId = Math.max(14, ...previous.map(item => item.id)) + 1;
 for (const item of previous) {
  if (!consumed.has(item) && !retired.has(item.name)) {
   design.items.push({...item, id:nextId++, unlockAccountLevel:3});
  }
 }
 design.itemCatalogVersion = defaults.itemCatalogVersion;
 design.progression = structuredClone(defaults.progression);
 design.meta.notes = defaults.meta.notes;
 design.decisions[0] = structuredClone(defaults.decisions[0]);
 for (const key of ['unlockPolicy','poolPolicy','rewardSnapshot']) design.rules[key] = defaults.rules[key];
 return syncAccountTableXp(design);
}

function validateAccountProgression(design) {
 const p = design.progression;
 if (p.matchXpPerGame !== defaults.progression.matchXpPerGame ||
     design.economy.tables.some(table=>table.xp!==p.matchXpPerGame)) {
  throw Error('XP پایهٔ مسابقه در همهٔ میزها یکسان است.');
 }
 const intBetween = (value,min,max) => Number.isInteger(value) && value>=min && value<=max;
 if (p.thresholds.length!==15 || p.thresholds.slice(0,3).join()!=='0,20,70' ||
     p.thresholds.some((xp,i)=>!intBetween(xp,0,1000000000) || (i>0 && xp<=p.thresholds[i-1]))) {
  throw Error('آستانه‌های XP باید صعودی باشند. سه آستانهٔ اول ۰، ۲۰ و ۷۰ هستند.');
 }
 if (!intBetween(p.sleepHours,0,23) || !intBetween(p.matchMinutes,1,60) ||
     !intBetween(p.usableCardPercent,1,100) || !intBetween(p.previewLevel,3,15) ||
     !intBetween(p.starterCards,0,10000) || p.tableShares.length!==design.economy.tables.length ||
     p.tableShares.some(share=>!intBetween(share,0,100)) || p.tableShares.reduce((a,b)=>a+b,0)!==100) {
  throw Error('پارامترهای شبیه‌سازی یا سهم میزها معتبر نیستند. مجموع سهم میزها باید ۱۰۰٪ باشد.');
 }
 if (design.items.some(item=>!intBetween(item.unlockAccountLevel,3,15))) {
  throw Error('آزادسازی آیتم‌های قصر از لول ۳ حساب شروع می‌شود.');
 }
 if (!design.cycle.length || design.cycle.every(id=>!design.chests.find(c=>c.id===id)?.hours)) {
  throw Error('چرخه به دست‌کم یک صندوق زمان‌دار نیاز دارد.');
 }
}

function accountRewardKey(design, level) {
 return Math.max(0, design.progression.rewardLevels.findLastIndex(minimum => level >= minimum))*1000;
}

function accountRewardLevelForRow(design, row) {
 return design.progression.rewardLevels[row.trophies/1000];
}

function accountChestContents(design, chest, level) {
 const key=accountRewardKey(design,level);
 return Balance.contents(design, chest, key, key, level);
}

function accountMatchXp(p, games) {
 const bonus = (games>=1?p.earlyBonuses[0]:0)+(games>=3?p.earlyBonuses[1]:0);
 return Math.min(p.matchXpCap, bonus+Math.min(p.fullRateMatches,games)*p.matchXpPerGame+
  Math.floor(Math.max(0,games-p.fullRateMatches)/p.laterMatchesPerXp));
}

function accountMatchXpPolicy(p) {
 return `همهٔ میزها تا ${fmt(p.fullRateMatches)} مسابقهٔ کامل، برای هر برد یا باخت ${fmt(p.matchXpPerGame)} XP می‌دهند. بعد از آن هر ${fmt(p.laterMatchesPerXp)} مسابقه ۱ XP می‌دهد. سقف مجموع XP مسابقه ${fmt(p.matchXpCap)} است و پاداش‌های یک‌بارهٔ شروع هم در همین سقف حساب می‌شوند.`;
}

function accountUpgradePlan(design) {
 const p=design.progression, items=new Map(design.items.map(item=>[item.id,item]));
 const starts=new Map(design.rarityDesign.rarities.map(r=>[r.id,r]));
 const levels=new Map();
 return p.upgrades.map((changes,index)=>{
  const result={cards:0,coins:0,xp:0,targets:[],invalid:false};
  for (const [key,target] of Object.entries(changes)) {
   const id=Number(key), item=items.get(id), rarity=starts.get(item?.rarity);
   const from=levels.get(id)??rarity?.startLevel;
   if (!item || !rarity || Math.max(3,item.unlockAccountLevel)>index || target>item.maxLevel || target<from) {
    result.invalid=true;
    continue;
   }
   result.targets.push({name:item.name,from,target});
   for (let next=from; next<target; next++) {
    const upgrade=rarity.curve[next];
    if (!upgrade || [upgrade.count,upgrade.coin,upgrade.xp].some(n=>!Number.isFinite(n))) {
     result.invalid=true;
     break;
    }
    result.cards+=upgrade.count;
    result.coins+=upgrade.coin;
    result.xp+=upgrade.xp;
   }
   levels.set(id,target);
  }
  return result;
 });
}

function accountTableEconomy(design, shares) {
 const win=design.rules.freeMatchWinRate/100;
 return design.economy.tables.map((table,index)=>({
  ...table, share:shares[index], net:win*table.reward-table.entry,
  breakEven:table.reward>0?100*table.entry/table.reward:null
 }));
}

function simulateAccount(design, shares=design.progression.tableShares, cycleOnly=false) {
 const p=design.progression, plan=accountUpgradePlan(design), tables=accountTableEconomy(design,shares);
 const net=tables.reduce((sum,table)=>sum+table.share*table.net/100,0);
 const win=design.rules.freeMatchWinRate/100, awakeMinutes=(24-p.sleepHours)*60;
 const dayMinutes=1440, duration=p.matchMinutes, slots=design.meta.chestSlots;
 const chests=new Map(design.chests.map(chest=>[chest.id,chest]));
 const daily=design.economy.daily.coins, freePass=design.economy.pass.freeCoins.reduce((sum,n)=>sum+n,0)/30;
 const snapshot = () => ({day:1+Math.floor(time/dayMinutes),time,games,claimed,wallet});
 const wake = time => time%dayMinutes<awakeMinutes?time:(Math.floor(time/dayMinutes)+1)*dayMinutes;
 let games=cycleOnly?0:3, time=games*duration, day=-1, level=3, earned=0, claimed=0, wins=0;
 const earlyCards=Math.min(p.starterCards,plan[3].cards);
 let active=null, wallet=design.economy.welcome.coins, usefulCards=earlyCards, totalCoins=0, upgradeXp=0;
 let firstEarned=null, firstFull=null, minimumWallet=wallet;
 const waiting=[], firstShortage={}, rows=[], checkpoints={};
 if (!cycleOnly) rows.push({level:1,games:0,day:1,totalCoins:0},{level:2,games:1,day:1,totalCoins:0},{level:3,games:3,day:1,totalCoins:0});
 if (duration>awakeMinutes || slots<1) return {rows,checkpoints,firstShortage,net,minimumWallet,blocked:true};
 while ((cycleOnly?claimed<design.cycle.length:level<15) && time<dayMinutes*3000) {
  while (day<Math.floor(time/dayMinutes)) {
   day++;
   if (p.includeDaily) wallet+=daily[day%daily.length]??0;
   if (p.includePass) wallet+=freePass;
  }
  if (active && active.ready<=time) {
   const row=active.chest.rewardRows.filter(row=>row.trophies<=active.rewardKey).at(-1)??active.chest.rewardRows[0];
   wallet+=(row.minCoin+row.maxCoin)/2;
   usefulCards+=row.totalCards*p.usableCardPercent/100;
   claimed++;
   active=null;
   if ([1,30,120,design.cycle.length].includes(claimed)) checkpoints[claimed]=snapshot();
  }
  if (!cycleOnly) {
   const target=level+1, upgrade=plan[level];
   if (upgrade.invalid) break;
   const xp=accountMatchXp(p,games)+upgradeXp+upgrade.xp;
   const canLevel=usefulCards>=upgrade.cards && xp>=p.thresholds[level];
   if (canLevel && wallet<upgrade.coins && !firstShortage[target]) firstShortage[target]={...snapshot(),coins:upgrade.coins-wallet};
   if (canLevel && wallet>=upgrade.coins) {
    wallet-=upgrade.coins;
    usefulCards-=upgrade.cards;
    totalCoins+=upgrade.coins;
    upgradeXp+=upgrade.xp;
    level++;
    rows.push({level,totalCoins,...snapshot()});
    continue;
   }
  }
  if (cycleOnly && claimed===design.cycle.length) break;
  if (win===0 && claimed>0 && (cycleOnly || (games>=10 && usefulCards<plan[level].cards))) break;
  if (!active && waiting.length) {
   const next=waiting.shift();
   active={...next,ready:time+(claimed===0 && design.rules.firstChestInstant?0:next.chest.hours*60)};
   if (active.ready===time) continue;
  }
  if (waiting.length+(active?1:0)>=slots) {
   firstFull??=snapshot();
   time=wake(active.ready);
   continue;
  }
  if (time%dayMinutes+duration>awakeMinutes) {
   time=(Math.floor(time/dayMinutes)+1)*dayMinutes;
   continue;
  }
  time+=duration;
  games++;
  if (!cycleOnly && games===10) usefulCards+=p.starterCards-earlyCards;
  wallet+=net;
  minimumWallet=Math.min(minimumWallet,wallet);
  const scheduledWins=Math.floor((games-(cycleOnly?0:3))*win+1e-10);
  const earnedWin=scheduledWins>wins;
  wins=scheduledWins;
  if (earned===0 || earnedWin) {
   const chest=chests.get(design.cycle[earned%design.cycle.length]);
   const earnedLevel=p.thresholds.findLastIndex(xp=>xp<=accountMatchXp(p,games)+upgradeXp)+1;
   waiting.push({chest,rewardKey:accountRewardKey(design,cycleOnly?level:earnedLevel)});
   firstEarned??=snapshot();
   earned++;
  }
 }
 return {rows,checkpoints,firstEarned,firstFull,firstShortage,net,minimumWallet,blocked:cycleOnly?claimed<design.cycle.length:level<15};
}

function accountProgression() {
 const p=d.progression, plan=accountUpgradePlan(d), base=simulateAccount(d), cycle=simulateAccount(d,p.tableShares,true);
 const sensitivityShares=[...p.tableShares];
 const donor=sensitivityShares.findIndex((share,index)=>index>0 && index<sensitivityShares.length-1 && share>0);
 if (donor>=0) {sensitivityShares[donor]--;sensitivityShares[sensitivityShares.length-1]++;}
 const stress=donor>=0?simulateAccount(d,sensitivityShares):null;
 const tables=accountTableEconomy(d,p.tableShares);
 const amount=value=>value==null?'—':fmt(Math.round(value));
 const elapsed=event=>event?[[Math.floor(event.time/1440),'روز'],[Math.floor(event.time%1440/60),'ساعت'],[Math.floor(event.time%60),'دقیقه']]
  .filter(([value])=>value>0).map(([value,unit])=>fmt(value)+' '+unit).join(' و ')||'فوری':'—';
 const rowAt=(model,level)=>model?.rows.find(row=>row.level===level);
 const starterRow=rowAt(base,5);
 const openItems=level=>d.items.filter(item=>item.unlockAccountLevel===level).map(item=>esc(item.name)).join('، ');
 return `<section><h2>پیشرفت حساب و اتاق</h2><p>کلن در لول ۲ باز می‌شود. در لول ۳، قصر و اتاق اول همراه ${openItems(3)} باز می‌شوند. اتاق با لول حساب خودکار ارتقا می‌یابد.</p>
 <p>اتاق در چرخهٔ کارت حضور ندارد و هزینه یا XP مستقیم ندارد. بازی‌های ۱ و ۳ پاداش یک‌بارهٔ شروع دارند. ${accountMatchXpPolicy(p)} این طرح برای بررسی در HTML است.</p>
 <div class="scroll"><table><tr><th>مرحلهٔ اتاق</th><th>لول حساب</th><th>باز شدن آیتم</th></tr>${p.roomLevels.map((level,i)=>`<tr><td>${fmt(i+1)}</td><td>${fmt(level)}</td><td>${openItems(level)||'—'}</td></tr>`).join('')}</table></div></section>
 <section><h2>ورودی شبیه‌سازی</h2><div class="grid">${[['sleepHours','ساعت خواب در روز'],['matchMinutes','دقیقه در هر مسابقه'],['usableCardPercent','درصد کارت قابل‌استفاده'],['starterCards','کارت هدفمند شروع'],['includeDaily','پاداش روزانه'],['includePass','میانگین روزانهٔ پاس رایگان']].map(([key,title])=>field(p[key],['progression',key],title)).join('')}${field(d.rules.freeMatchWinRate,['rules','freeMatchWinRate'],'درصد برد')}</div>
 <p>اولین مسابقهٔ کامل بعد از باز شدن لول ۳ (مسابقهٔ چهارم در مسیر نمونه)، با برد یا باخت دقیقاً یک صندوق می‌دهد.${d.rules.firstChestInstant?' زمان انتظار صندوق اول صفر است.':''} بعد از آن، صندوق با برد و اسلات خالی به دست می‌آید. بازیکن از ${fmt(d.meta.chestSlots)} اسلات و یک تایمر رایگان استفاده می‌کند. باز کردن به‌ترتیب دریافت است و پس از تکمیل تایمر، کالکت و شروع تایمر بعدی در نخستین زمان بیداری انجام می‌شود.</p>
 <p>بخشی از کارت‌های هدفمند در شروع قصر و بقیه در مسابقهٔ دهم داده می‌شوند. کارت قابل‌استفاده یک برآورد تجمعی است. شبیه‌سازی میانگین سکه و الگوی منظم برد را به‌کار می‌برد. اگر کیف برای ورودی میز کافی نباشد بازیکن واقعی باید میز را عوض کند یا منتظر بماند.</p>
 <div class="scroll"><table><tr><th>نقطهٔ چرخه</th><th>زمان از باز شدن قصر</th><th>بازی</th></tr><tr><td>دریافت اولین صندوق</td><td>${elapsed(cycle.firstEarned)}</td><td>${amount(cycle.firstEarned?.games)}</td></tr><tr><td>پر شدن اسلات‌ها</td><td>${elapsed(cycle.firstFull)}</td><td>${amount(cycle.firstFull?.games)}</td></tr>${[...new Set([30,120,d.cycle.length])].filter(count=>count<=d.cycle.length).map(count=>`<tr><td>${fmt(count)} صندوق کالکت شده</td><td>${elapsed(cycle.checkpoints[count])}</td><td>${amount(cycle.checkpoints[count]?.games)}</td></tr>`).join('')}</table></div></section>
 <section><h2>میزها و کسری سکه</h2><p>سود خالص = احتمال برد × جایزهٔ برد − ورودی. سهم میزها را با هم ویرایش کن.</p>
 <div class="scroll"><table><tr><th>میز</th><th>سهم از مسابقه‌ها (%)</th><th>ورودی</th><th>جایزهٔ برد</th><th>خالص میانگین</th><th>برد سربه‌سر (%)</th></tr>${tables.map((table,i)=>`<tr><td>${esc(table.name)}</td><td><input aria-label="سهم ${esc(table.name)}" data-table-share="${i}" type="number" min="0" max="100" value="${table.share}"></td><td>${fmt(table.entry)}</td><td>${fmt(table.reward)}</td><td>${fmt(table.net)}</td><td>${table.breakEven==null?'—':fmt(Math.round(table.breakEven*10)/10)}</td></tr>`).join('')}</table></div>
 <button type="button" onclick="applyAccountTableShares()">اعمال سهم میزها</button><p>خالص میانگین هر بازی ${fmt(base.net)} سکه است.${donor>=0?` ستون فشار، یک واحد درصد از «${esc(tables[donor].name)}» را به «${esc(tables.at(-1).name)}» منتقل می‌کند و خالص آن ${fmt(stress.net)} سکه در هر بازی است.`:''}</p>
 ${starterRow?`<p>موجودی میانگین بعد از رسیدن به لول ۵، ${amount(starterRow.wallet)} سکه است. میزهای گران‌تر از این موجودی: ${tables.filter(table=>table.entry>starterRow.wallet).map(table=>esc(table.name)).join('، ')||'—'}.</p>`:''}</section>
 <section><h2>مسیر نمونهٔ لول ۱ تا ۱۵</h2><p>فقط تغییرهای این لول در ستون ارتقا آمده‌اند. بازی‌ها، صندوق‌ها و سکهٔ خرج‌شده تجمعی‌اند. هر ترکیب دیگری از ارتقاها که XP کافی بدهد، همان لول حساب را باز می‌کند.</p>
 <div class="scroll"><table><tr><th>لول حساب</th><th>XP لازم</th><th>ارتقای جدید آیتم</th><th>بازی / صندوق</th><th>سکهٔ خرج‌شده</th><th>روز پایه</th><th>روز با فشار میز گران</th><th>اولین کسری ارتقا، پایه / فشار</th></tr>${p.thresholds.map((xp,i)=>{
  const level=i+1,row=rowAt(base,level),stressRow=rowAt(stress,level), shortage=base.firstShortage[level], stressShortage=stress?.firstShortage[level];
  return `<tr><td>${fmt(level)}</td><td>${i<3?fmt(xp):field(xp,['progression','thresholds',i],'XP لول '+fmt(level))}</td><td>${plan[i].invalid?'ترکیب ارتقا ناسازگار است':plan[i].targets.map(x=>`${esc(x.name)} تا ${fmt(x.target)}`).join('، ')||'—'}</td><td>${amount(row?.games)} / ${amount(row?.claimed??(level<=3?0:null))}</td><td>${amount(row?.totalCoins)}</td><td>${amount(row?.day)}</td><td>${amount(stressRow?.day)}</td><td>${amount(shortage?.coins)} / ${amount(stressShortage?.coins)}</td></tr>`;
 }).join('')}</table></div>
 ${base.blocked?'<p class="note">مسیر نمونه با تنظیمات فعلی تا سقف تکمیل نشد.</p>':''}
 ${base.minimumWallet<0 || stress?.minimumWallet<0?'<p class="note">کیف میانگین در دست‌کم یک سناریو منفی شد. زمان‌های آن سناریو برای مقایسهٔ فشار اقتصادی‌اند و انتخاب میز با موجودی واقعی باید بررسی شود.</p>':''}</section>`;
}

function applyAccountTableShares() {
 const values=[...$('view').querySelectorAll('[data-table-share]')].map(input=>Number(input.value));
 mutate(()=>d.progression.tableShares=values);
}
