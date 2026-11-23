function migrateAccountProgression(design) {
 if (design.itemCatalogVersion === defaults.itemCatalogVersion && design.progression) return design;
 if ([3,4,5].includes(design.itemCatalogVersion) && design.progression) {
  for (const id of [1,3,4,6,7,8]) {
   const item = design.items.find(candidate => candidate.id === id);
   const model = defaults.items.find(candidate => candidate.id === id);
   if (item) {
    if (design.itemCatalogVersion === 3) item.rarity = model.rarity;
    item.unlockRoomLevel = model.unlockRoomLevel;
    item.owned = model.owned;
    const start = design.rarities.find(rarity => rarity.id === item.rarity).startLevel;
    item.maxLevel = Math.max(start,item.maxLevel);
    item.level = Math.max(start,item.level);
   } else {
    const start = design.rarities.find(rarity => rarity.id === model.rarity).startLevel;
    design.items.push({...model, maxLevel:Math.min(model.maxLevel,design.meta.maxLevel), level:start});
   }
  }
  design.itemCatalogVersion = defaults.itemCatalogVersion;
  design.meta.notes = defaults.meta.notes;
  design.decisions[0] = structuredClone(defaults.decisions[0]);
  return design;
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
   level:Math.max(start, Math.min(cap, saved.level)), owned:item.unlockRoomLevel===1 || item.id===6?item.owned:saved.owned};
 });
 let nextId = Math.max(14, ...previous.map(item => item.id)) + 1;
 for (const item of previous) {
  if (!consumed.has(item) && !retired.has(item.name)) {
   design.items.push({...item, id:nextId++, unlockRoomLevel:1});
  }
 }
 design.itemCatalogVersion = defaults.itemCatalogVersion;
 design.progression = structuredClone(defaults.progression);
 design.meta.notes = defaults.meta.notes;
 design.decisions[0] = structuredClone(defaults.decisions[0]);
 for (const key of ['unlockPolicy','poolPolicy','rewardSnapshot']) design.rules[key] = defaults.rules[key];
 return design;
}

function validateAccountProgression(design) {
 const p=design.progression;
 const intBetween=(value,min,max)=>Number.isInteger(value)&&value>=min&&value<=max;
 if(p.matchXpPerHand!==1||design.economy.tables.some(table=>![1,3,5,7].includes(table.hands)||table.xp!==table.hands)){
  throw Error('میز باید ۱، ۳، ۵ یا ۷ دست داشته باشد. هر دست ۱ XP دارد.');
 }
 if(p.thresholds.length!==20||p.thresholds.some((xp,i)=>!intBetween(xp,1,1000000000)||(i>0&&xp<=p.thresholds[i-1]))){
  throw Error('آستانه‌های ۲۰ لول حساب باید صعودی و مثبت باشند.');
 }
 if(!intBetween(p.previewLevel,0,p.thresholds.length)||!intBetween(p.roomPreviewXp,0,1000000000)){
  throw Error('مقدار پیش‌نمایش پیشرفت معتبر نیست.');
 }
 if(p.roomLevels.join()!==defaults.progression.roomLevels.join()||
    p.roomItemThresholds.length!==p.roomLevels.length||p.roomItemThresholds[0]!==0||
    p.roomItemThresholds.some((value,i)=>!Number.isFinite(value)||value<0||value>100||(i>0&&value<=p.roomItemThresholds[i-1]))){
  throw Error('درصدهای پیشرفت اتاق باید از صفر شروع شوند، صعودی باشند و از ۱۰۰٪ بالاتر نروند.');
 }
 if(design.items.some(item=>!intBetween(item.unlockRoomLevel,1,p.roomLevels.length))){
  throw Error('مرحلهٔ آزادسازی آیتم باید بین ۱ تا ۶ اتاق باشد.');
 }
 if(!design.cycle.length||design.cycle.every(id=>!design.chests.find(c=>c.id===id)?.hours)){
  throw Error('چرخه به دست‌کم یک صندوق زمان‌دار نیاز دارد.');
 }
}

function accountChestContents(design, chest, level) {
 return Balance.contents(design, chest, level);
}

function accountMatchXp(p, hands) {
 return hands*p.matchXpPerHand;
}

function accountMatchXpPolicy(p) {
 return `مسابقهٔ کامل به ازای هر دست میز ${fmt(p.matchXpPerHand)} XP می‌دهد. میزهای یک‌دستی، سه‌دستی، پنج‌دستی و هفت‌دستی به‌ترتیب ۱، ۳، ۵ و ۷ XP دارند. برد و باخت XP یکسان دارند.`;
}

function accountLevelFromHands(p, hands) {
 return p.thresholds.findLastIndex(threshold=>accountMatchXp(p,hands)>=threshold)+1;
}

function accountUpgradePlan(design) {
 const p=design.progression, items=new Map(design.items.map(item=>[item.id,item]));
 const starts=new Map(design.rarityDesign.rarities.map(r=>[r.id,r]));
 const levels=new Map();
 const pending=new Map();
 const weightedItems=Balance.roomItemWeights(design);
 const weights=new Map(weightedItems.map(entry=>[entry.item.id,entry.weight]));
 return p.upgrades.map((changes,index)=>{
  const result={cards:0,coins:0,upgrades:0,roomPercent:0,targets:[],waiting:[],invalid:false};
  for(const [key,target] of Object.entries(changes))pending.set(Number(key),target);
  for (const [id,target] of pending) {
   const item=items.get(id), rarity=starts.get(item?.rarity);
   const from=levels.get(id)??rarity?.startLevel;
   if (!item || !rarity || target>item.maxLevel || target<from) {
    result.invalid=true;
    pending.delete(id);
    continue;
   }
   const plannedItems=weightedItems.map(entry=>({...entry,item:{...entry.item,level:levels.get(entry.item.id)??entry.rarity.startLevel}}));
   const {stage}=Balance.roomProgress(p,plannedItems,index+1);
   if (item.unlockRoomLevel>stage) {
    result.waiting.push(item.name);
    continue;
   }
   pending.delete(id);
   result.targets.push({name:item.name,from,target});
   for (let next=from; next<target; next++) {
    const upgrade=rarity.curve[next];
    if (!upgrade || [upgrade.count,upgrade.coin].some(n=>!Number.isFinite(n))) {
     result.invalid=true;
     break;
    }
    result.cards+=upgrade.count;
    result.coins+=upgrade.coin;
    result.upgrades++;
    result.roomPercent+=weights.get(id);
   }
   levels.set(id,target);
  }
  return result;
 });
}

const roomPercentFormat=new Intl.NumberFormat('fa-IR',{maximumFractionDigits:3});
function percent(value) {
 return roomPercentFormat.format(value)+'٪';
}

function progressionBar(label, value, target, start, description) {
 const maximum=target-start;
 const completed=Math.max(0,Math.min(value-start,maximum));
 return `<div class="room-bar"><b>${label}</b><progress aria-label="${label}" value="${maximum===0?1:completed}" max="${maximum||1}"></progress><span>${description(completed,maximum)}${completed+1e-9>=maximum&&maximum>0?' · تکمیل':''}</span></div>`;
}

function roomProgressBars(p, stage, hands, itemPercent) {
 const nextLevel=p.roomLevels[stage];
 if(nextLevel===undefined)return '<p>همهٔ مرحله‌های اتاق باز شده‌اند.</p>';
 const previousHands=p.thresholds[(p.roomLevels[stage-1]??0)-1]??0;
 return `<h3>شرط‌های اتاق ${fmt(stage+1)} · لول حساب ${fmt(nextLevel)}</h3><div class="grid">${progressionBar('نوار بازی و لول حساب',hands,p.thresholds[nextLevel-1],previousHands,(done,total)=>`${fmt(done)} از ${fmt(total)} دست`)}${progressionBar('نوار ارتقای آیتم‌ها',itemPercent,p.roomItemThresholds[stage],0,(_,target)=>target===0?'اتاق اول شرط ارتقای آیتم ندارد.':`${percent(itemPercent)} از ${percent(target)} پیشرفت کل مجموعه`)}</div>`;
}

function accountFeatures() {
 return [
  [accountMilestones.clan,'🇪🇺 ورود و عضویت در کلن'],
  [accountMilestones.palace,'قصر و فروشگاه صندوق'],
  [accountMilestones.createClan,'🏗🇪🇺 امکان ساخت کلن'],
  [accountMilestones.donateCoins,'🫴🪙 امکان اهدای سکه']
 ];
}

function accountProgression() {
 const p=d.progression;
 const level=accountLevelFromHands(p,p.roomPreviewXp);
 const weightedItems=Balance.roomItemWeights(d);
 const {stage,itemPercent}=Balance.roomProgress(p,weightedItems,level);
 const badges=level=>{
  const events=[];
  if(p.roomLevels.includes(level))events.push('⭐ تکمیل نوار لول برای اتاق '+fmt(p.roomLevels.indexOf(level)+1));
  events.push(...accountFeatures().filter(([gate])=>gate===level).map(([,feature])=>feature));
  return events.join('<br>');
 };
 const plan=accountUpgradePlan(d);
 let totalCoins=0;
 let hasInvalidStep=false;
 return `<section><h2>پیش‌نمایش ارتقای رایگان اتاق</h2><p>لول ۴ حساب، قصر و اتاق ۱ را باز می‌کند. از اتاق ۲ به بعد، لول حساب و درصد پیشرفت آیتم‌های اتاق‌های بازشده هر دو باید به آستانه برسند. آیتم‌های تازه هم‌زمان با اتاقشان باز می‌شوند.</p>
 <div class="grid">${field(p.roomPreviewXp,['progression','roomPreviewXp'],'مجموع دست‌های بازی‌شده')}</div>
 <p>لول حساب <b>${level?fmt(level):'پیش از لول ۱'}</b> · وضعیت اتاق <b>${stage?'اتاق '+fmt(stage):'قفل'}</b></p>
 ${roomProgressBars(p,stage,p.roomPreviewXp,itemPercent)}
 <h3>آستانه‌های مرحلهٔ اتاق</h3>
 <div class="scroll"><table><tr><th>اتاق</th><th>لول حساب لازم</th><th>درصد پیشرفت آیتم‌ها</th></tr>${p.roomLevels.map((required,i)=>`<tr><td>${fmt(i+1)}</td><td>${fmt(required)}</td><td>${i===0?percent(0):field(p.roomItemThresholds[i],['progression','roomItemThresholds',i],'درصد لازم')}</td></tr>`).join('')}</table></div>
 <details><summary>وزن هر ارتقا و ویرایش لول آیتم‌ها</summary>
 <p>پیشرفت فعلی آیتم‌ها <b>${percent(itemPercent)}</b> است. سهم تکمیل هر آیتم از تقسیم ۱۰۰٪ بر تعداد آیتم‌های قابل ارتقا به دست می‌آید. وزن هر ارتقا همین سهم تقسیم بر تعداد لول‌های ارتقای آن آیتم است. آیتم‌های قفل در اندازهٔ کل مجموعه حساب می‌شوند و تا زمان آزادشدن پیشرفت اضافه نمی‌کنند.</p>
 <div class="scroll"><table><tr><th>آیتم</th><th>کمیابی</th><th>لول شروع تا سقف</th><th>تعداد ارتقا</th><th>سهم هر ارتقا</th><th>اتاق لازم</th><th>لول فعلی آیتم</th></tr>${weightedItems.map(({item,index,rarity,steps,weight})=>`<tr><td>${esc(item.name)}${stage<item.unlockRoomLevel?' · قفل':''}</td><td>${esc(rarity.name)}</td><td>${fmt(rarity.startLevel)} تا ${fmt(item.maxLevel)}</td><td>${fmt(steps)}</td><td>${percent(weight)}</td><td>${fmt(item.unlockRoomLevel)}</td><td>${field(item.level,['items',index,'level'],'لول آیتم')}</td></tr>`).join('')}</table></div></details></section>
 <section><h2>پیشرفت حساب تا لول ۲۰</h2><p>${accountMatchXpPolicy(p)} پیش از ثبت اولین ۳ دست، بازیکن هنوز به لول ۱ نرسیده است. ارتقای آیتم به نوار اتاق اضافه می‌شود.</p>
 <div class="scroll"><table><tr><th>لول حساب</th><th>دست لازم از لول قبل</th><th>مجموع دست لازم</th><th>آزادسازی</th></tr>${p.thresholds.map((hands,i)=>`<tr><td>${fmt(i+1)}</td><td>${fmt(hands-(p.thresholds[i-1]??0))}</td><td>${fmt(hands)}</td><td>${badges(i+1)||'—'}</td></tr>`).join('')}</table></div></section>
 <section><h2>نمونهٔ ارتقای آیتم‌های قصر</h2><p>هزینه و پیشرفت هر ردیف برای ارتقاهای قابل‌انجام است. ارتقای آیتم قفل‌شده تا بازشدن اتاقش در انتظار می‌ماند.</p>
 <div class="scroll"><table><tr><th>لول حساب</th><th>ارتقای آیتم</th><th>کارت لازم</th><th>سکهٔ این پله</th><th>سکهٔ تجمعی</th><th>پیشرفت آیتم‌ها در این پله</th></tr>${plan.map((step,i)=>{
  hasInvalidStep ||= step.invalid;
  if(!hasInvalidStep)totalCoins+=step.coins;
  const targets=step.targets.map(x=>`${esc(x.name)} از ${fmt(x.from)} به ${fmt(x.target)}`).join('، ');
  const waiting=step.waiting.length?`<br><small>در انتظار اتاق: ${step.waiting.map(esc).join('، ')}</small>`:'';
  return `<tr><td>${fmt(i+1)}</td><td>${step.invalid?'ترکیب ارتقا ناسازگار است':targets||'—'}${waiting}</td><td>${step.invalid?'—':fmt(step.cards)}</td><td>${step.invalid?'—':fmt(step.coins)}</td><td>${hasInvalidStep?'—':fmt(totalCoins)}</td><td>${step.invalid?'—':percent(step.roomPercent)}</td></tr>`;
 }).join('')}</table></div></section>`;
}
