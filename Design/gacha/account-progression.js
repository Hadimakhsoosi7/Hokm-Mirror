function syncAccountTableXp(design) {
 design.progression.matchXpPerGame = defaults.progression.matchXpPerGame;
 const thresholds = design.progression.thresholds;
 if (thresholds?.[1] === 20 && thresholds[2] === 70) {
  thresholds[1] = defaults.progression.thresholds[1];
  thresholds[2] = defaults.progression.thresholds[2];
 }
 delete design.progression.earlyBonuses;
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
 if (p.thresholds.length!==15 || p.thresholds.slice(0,3).join()!==defaults.progression.thresholds.slice(0,3).join() ||
     p.thresholds.some((xp,i)=>!intBetween(xp,0,1000000000) || (i>0 && xp<=p.thresholds[i-1]))) {
  throw Error('آستانه‌های XP باید صعودی باشند. سه آستانهٔ اول ۰، ۱ و ۳ هستند.');
 }
 if (!intBetween(p.previewLevel,3,15)) throw Error('لول پیش‌نمایش باید بین ۳ و ۱۵ باشد.');
 if (design.items.some(item=>!intBetween(item.unlockAccountLevel,3,15))) {
  throw Error('آزادسازی آیتم‌های قصر از لول ۳ حساب شروع می‌شود.');
 }
 if (!design.cycle.length || design.cycle.every(id=>!design.chests.find(c=>c.id===id)?.hours)) {
  throw Error('چرخه به دست‌کم یک صندوق زمان‌دار نیاز دارد.');
 }
}

function accountChestContents(design, chest, level) {
 return Balance.contents(design, chest, level);
}

function accountMatchXp(p, games) {
 return Math.min(p.matchXpCap, Math.min(p.fullRateMatches,games)*p.matchXpPerGame+
  Math.floor(Math.max(0,games-p.fullRateMatches)/p.laterMatchesPerXp));
}

function accountMatchXpPolicy(p) {
 return `همهٔ میزها تا ${fmt(p.fullRateMatches)} مسابقهٔ کامل، برای هر برد یا باخت ${fmt(p.matchXpPerGame)} XP می‌دهند. بعد از آن هر ${fmt(p.laterMatchesPerXp)} مسابقه ۱ XP می‌دهد. سقف مجموع XP مسابقه ${fmt(p.matchXpCap)} است.`;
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

function accountProgression() {
 const p=d.progression,plan=accountUpgradePlan(d);
 const openItems=level=>d.items.filter(item=>item.unlockAccountLevel===level).map(item=>esc(item.name)).join('، ');
 let totalCoins=0;
 let hasInvalidStep=false;
 return `<section><h2>پیشرفت حساب و اتاق</h2><p>کلن در لول ۲ باز می‌شود. در لول ۳ قصر، اتاق اول و هر سه صندوق فروشگاه باز می‌شوند. نسخهٔ پایهٔ هر آیتم در لول حساب لازم اهدا می‌شود.</p>
 <p>اتاق با لول حساب پیش می‌رود و هزینه یا XP جداگانه ندارد. ${accountMatchXpPolicy(p)}</p>
 <div class="scroll"><table><tr><th>مرحلهٔ اتاق</th><th>لول حساب</th><th>آیتم‌هایی که باز می‌شوند</th></tr>${p.roomLevels.map((level,i)=>`<tr><td>${fmt(i+1)}</td><td>${fmt(level)}</td><td>${openItems(level)||'—'}</td></tr>`).join('')}</table></div></section>
 <section><h2>مسیر نمونهٔ لول ۱ تا ۱۵</h2>
 <p>این جدول یک ترکیب پیشنهادی از ارتقای آیتم‌هاست. XP مسابقه هم به XP حساب اضافه می‌شود. می‌توان با ترکیب دیگری از ارتقاها به همان آستانه رسید.</p>
 <details open><summary>معنی ستون‌ها</summary><ul>
 <li><b>لول حساب مقصد</b> لولی که می‌خواهی حساب به آن برسد.</li>
 <li><b>XP کل لازم</b> مجموع XP حساب برای رسیدن به این لول. برای نمونه، ۱۰۰ یعنی مجموع XP باید به ۱۰۰ برسد.</li>
 <li><b>ارتقای پیشنهادی در این پله</b> نام آیتم و لول فعلی تا لول هدف آن در مسیر نمونه.</li>
 <li><b>کارت لازم در این پله</b> مجموع نسخه‌های همان آیتم‌های ستون ارتقا. هر آیتم کارت خودش را مصرف می‌کند.</li>
 <li><b>سکهٔ این پله</b> هزینهٔ ارتقاهای همین ردیف.</li>
 <li><b>سکهٔ تجمعی تا این لول</b> جمع هزینهٔ ارتقاهای مسیر نمونه از ابتدا تا این ردیف.</li>
 <li><b>XP ارتقا در این پله</b> XP حاصل از ارتقاهای همین ردیف که به XP حساب اضافه می‌شود.</li>
 </ul><p>مثال با اعداد پیش‌فرض در لول حساب ۴، میز و فرش هرکدام از لول آیتم ۱ به ۴ می‌رسند. جمع هزینه ۳۲ کارت و ۲۲۶ سکه است و این ارتقاها ۳۰ XP می‌دهند.</p></details>
 <div class="scroll"><table><tr><th>لول حساب مقصد</th><th>XP کل لازم</th><th>ارتقای پیشنهادی در این پله</th><th>کارت لازم در این پله</th><th>سکهٔ این پله</th><th>سکهٔ تجمعی تا این لول</th><th>XP ارتقا در این پله</th></tr>${p.thresholds.map((xp,i)=>{
  const level=i+1,step=plan[i];
  hasInvalidStep ||= step.invalid;
  if(!hasInvalidStep)totalCoins+=step.coins;
  const targets=step.targets.map(x=>`${esc(x.name)} از ${fmt(x.from)} به ${fmt(x.target)}`).join('، ');
  return `<tr><td>${fmt(level)}</td><td>${i<3?fmt(xp):field(xp,['progression','thresholds',i],'XP کل لازم برای لول '+fmt(level))}</td><td>${step.invalid?'ترکیب ارتقا ناسازگار است':targets||'—'}</td><td>${step.invalid?'—':fmt(step.cards)}</td><td>${step.invalid?'—':fmt(step.coins)}</td><td>${hasInvalidStep?'—':fmt(totalCoins)}</td><td>${step.invalid?'—':fmt(step.xp)}</td></tr>`;
 }).join('')}</table></div></section>`;
}
