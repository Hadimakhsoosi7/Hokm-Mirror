const rewardColumns={accountLevel:'از لول حساب',totalCards:'کل کارت',minCoin:'سکهٔ حداقل',maxCoin:'سکهٔ حداکثر',rareCards:'کمیاب تضمینی',epicCards:'حماسی تضمینی',legendaryCards:'لجندری تضمینی',newCharacters:'آیتم جدید',minDiffCards:'حداقل آیتم متفاوت',maxDiffCards:'حداکثر آیتم متفاوت'};
function atPreview(c){return accountChestContents(d,c,d.progression.previewLevel);}
function range(min,max){return min===max?fmt(min):fmt(min)+' تا '+fmt(max);}
// Old exports stored row indices as multiples of 1,000.
function migrateBalance(x){
 for(const key of ['monthlyLegendaryAccountLevel','monthlyLegendaryCopies','monthlyLegendaryUnlock','monthlyPolicy'])delete x.balance?.[key];
 const economyDecision=x.decisions?.find(item=>item.subject==='اقتصاد');
 if(economyDecision)economyDecision.note=economyDecision.note.replace(/ دو لجندری در تکمیل مسیر رایگان ماهانه[^.]*\./,'');
 const specialChests=x.research?.findings?.find(item=>item.topic==='صندوق‌های خاص');
 if(specialChests)specialChests.after=specialChests.after.replace('؛ فروشگاه و جایزهٔ ماهانه جدا هستند','');
 if(x.balanceVersion===defaults.balanceVersion)return x;
 const old=x.balance??{}, levels=x.progression?.rewardLevels;
 const oldLevel=key=>levels?.[Math.floor(key/1000)]??Math.min(13,3+Math.floor(key/1000));
 const version=x.balanceVersion;
 if(version<4&&x.chests?.length){
  x.balanceArchive??={chests:structuredClone(x.chests),shopChests:structuredClone(x.shopChests??[])};
 }
 x.balance=structuredClone(defaults.balance);
 if(old.overflowPolicy!=null)x.balance.overflowPolicy=old.overflowPolicy;
 const migrateChests=(chests,models,shop)=>models.map(model=>{
  const saved=chests?.find(c=>c.id===model.id);
  if(!saved)return structuredClone(model);
  const chest={...model,...saved,unlockAccountLevel:3};
  delete chest.unlockTrophies;
  delete chest.gold;
  delete chest.totalCards;
  const oldRows=saved.rewardRows;
  if(version>=4&&oldRows?.length){
   chest.rewardRows=oldRows.map(({trophies,minGem,maxGem,...r})=>{
    const accountLevel=r.accountLevel??oldLevel(trophies);
    const row={...r,accountLevel};
    if(version===4&&!shop){
     const base=Balance.row(model,trophies!==undefined||oldRows[0].accountLevel===3?accountLevel+1:accountLevel);
     row.minCoin=base.minCoin;
     row.maxCoin=base.maxCoin;
    }
    if(shop&&trophies!==undefined){
     const base=Balance.row(model,trophies!==undefined||oldRows[0].accountLevel===3?accountLevel+1:accountLevel);
     const oldRare=trophies>=3000?Math.floor(base.totalCards/model.rareFactor):0;
     const oldEpic=trophies>=7000?Math.floor(base.totalCards/model.epicFactor):0;
     const oldLegendary=model.id==='shop_legendary'?1:0;
     if(row.rareCards===oldRare&&row.epicCards===oldEpic&&row.legendaryCards===oldLegendary){
      row.rareCards=base.rareCards;
      row.epicCards=base.epicCards;
      row.legendaryCards=base.legendaryCards;
     }
    }
    return row;
   });
  }else{
   chest.rewardRows=model.rewardRows.map(row=>{
    const key=(row.accountLevel-accountMilestones.palace)*1000;
    const previous=oldRows?.findLast(candidate=>(candidate.trophies??(candidate.accountLevel-3)*1000)<=
     (version===2?(shop?key/2:Math.min(key,5000)):key));
    if(!previous)return {...row};
    const {newCharacters,minDiffCards,maxDiffCards}=previous;
    return {...row,newCharacters:newCharacters??row.newCharacters,
     minDiffCards:minDiffCards??row.minDiffCards,
     maxDiffCards:shop&&saved.pureLegendary?row.maxDiffCards:maxDiffCards??row.maxDiffCards};
   });
   if(shop)for(const key of ['cashCost','pureLegendary','rareFactor','epicFactor','legendaryFactor'])chest[key]=model[key];
  }
  if((shop&&/تضمین یک لجندری پس از دسترسی|تضمین لجندری ندارد/.test(chest.reference))||
     (!shop&&chest.reference?.includes('مقیاس جام')))chest.reference=model.reference;
  return chest;
 });
 x.chests=migrateChests(x.chests,defaults.chests,false);
 x.shopChests=migrateChests(x.shopChests,defaults.shopChests,true);
 for(const item of x.items)delete item.unlockTrophies;
 for(const key of ['rewardLevels','starterCards','sleepHours','matchMinutes','usableCardPercent','tableShares','includeDaily','includePass'])delete x.progression?.[key];
 for(const key of ['freeChestOpenPerDay','freeMatchesPerDay','freeMatchWinRate','freeTableId'])delete x.rules[key];
 for(const key of ['unlockPolicy','poolPolicy','rewardSnapshot'])x.rules[key]=defaults.rules[key];
 for(const entry of defaults.research.findings){
  const legacy=x.research.findings.find(item=>item.topic===entry.topic);
  if(legacy&&/جام|سیمرغ/.test(legacy.after))Object.assign(legacy,entry);
 }
 const previousDecisions=x.decisions??[];
 x.decisions=defaults.decisions.map(decision=>{
  const previous=previousDecisions.find(item=>item.subject===decision.subject);
  return previous&&!/جام|سیمرغ/.test(previous.note)?previous:structuredClone(decision);
 });
 x.decisions.push(...previousDecisions.filter(item=>
  !defaults.decisions.some(decision=>decision.subject===item.subject)&&!/جام|سیمرغ/.test(item.subject+' '+item.note)));
 x.balanceVersion=defaults.balanceVersion;
 return x;
}
function validateBalance(x){
 if(x.balanceVersion!==6||!x.balance)throw Error('مدل جدول صندوق مفقود است.');
 if(!x.items.some(i=>i.rarity==='common'&&i.unlockRoomLevel===1))throw Error('حداقل یک آیتم معمولی باید در اتاق اول در دسترس باشد.');
 for(const c of [...x.chests,...x.shopChests]){
  if(!c.name?.trim()||typeof c.reference!=='string'||typeof c.pureLegendary!=='boolean')throw Error('مشخصات صندوق معتبر نیست.');
  if(c.unlockAccountLevel!==accountMilestones.palace||!Number.isFinite(c.hours)||c.hours<0)throw Error('زمان صندوق باید معتبر باشد؛ صندوق‌ها از لول حساب ۴ در دسترس‌اند.');
  if(x.shopChests.includes(c)&&(!Number.isInteger(c.cashCost)||c.cashCost<=0))throw Error('قیمت خرید باید صحیح و مثبت باشد.');
  for(const k of ['rareFactor','epicFactor','legendaryFactor'])if(!Number.isFinite(c[k])||c[k]<=0)throw Error('ضریب کمیابی باید مثبت باشد.');
  if(!Array.isArray(c.rewardRows)||!c.rewardRows.length||c.rewardRows.length>x.progression.thresholds.length-accountMilestones.palace+1||c.rewardRows[0].accountLevel!==accountMilestones.palace)throw Error('جدول هر صندوق باید از لول حساب ۴ شروع شود.');
  c.rewardRows.forEach((r,i)=>{
   if('minGem' in r||'maxGem' in r)throw Error('صندوق اسکناس پاداش نمی‌دهد.');
   for(const k of Object.keys(rewardColumns))if(!Number.isInteger(r[k])||r[k]<0)throw Error('عدد صحیح و نامنفی برای '+rewardColumns[k]+' لازم است.');
   if(r.accountLevel>x.progression.thresholds.length||(i&&r.accountLevel<=c.rewardRows[i-1].accountLevel))throw Error('لول حساب ردیف‌ها باید صعودی و بین ۴ تا ۲۰ باشد.');
   if(r.totalCards<1||r.minCoin>r.maxCoin||r.minDiffCards<1||r.minDiffCards>r.maxDiffCards||r.maxDiffCards>50)throw Error('حداقل/حداکثر یا کل کارت ناسازگار است؛ سقف تنوع ۵۰ است.');
   if(r.rareCards+r.epicCards+r.legendaryCards>r.totalCards||r.newCharacters>r.maxDiffCards)throw Error('تضمین‌ها بیشتر از ظرفیت کارت یا تنوع صندوق‌اند.');
   if(c.pureLegendary&&(r.totalCards!==1||r.legendaryCards!==1||r.rareCards||r.epicCards))throw Error('افسانه‌ای خالص دقیقاً یک کارت لجندری دارد.');
  });
  for(let level=accountMilestones.palace;level<=x.progression.thresholds.length;level++)Balance.contents(x,c,level);
 }
}
function previewControls(){const level=d.progression.previewLevel,room=Balance.roomProgress(d.progression,Balance.roomItemWeights(d),level).stage;return `<section><h3>پیش‌نمایش بازیکن</h3><div class="grid">${field(level,['progression','previewLevel'],'لول حساب پیش‌نمایش صندوق؛ صفر تا ۲۰')}</div><p>لول حساب ردیف پاداش را مشخص می‌کند. استخر آیتم از اتاق‌های بازشده می‌آید. اتاق پیش‌نمایش ${fmt(room)}. ${d.rarities.map(r=>r.name+': '+fmt(Balance.pool(d,room,r.id).length)+' آیتم').join(' · ')}</p></section>`;}
function rewardPreview(c){const a=atPreview(c),stats=a.locked?null:Balance.itemStats(a);return `${a.locked?'<div class="note">خرید این صندوق در دسترس نیست؛ اعداد، پیش‌نمایش تنظیمات‌اند.</div>':''}<div class="reward-totals"><div><small>بازهٔ سکه</small><strong>${range(a.minCoin,a.maxCoin)}</strong><small>میانگین ${fmt(a.gold)}</small></div><div><small>کل کارت</small><strong>${fmt(a.n)}</strong></div></div><p>ردیف فعال: از لول حساب ${fmt(a.row.accountLevel)} · تنوع در تنظیمات ${range(a.row.minDiffCards,a.row.maxDiffCards)} آیتم · تضمین آیتم جدید ${fmt(a.row.newCharacters)}</p>${stats?`<p class="muted">تنوع ممکن برای این بازیکن: ${range(stats.minDistinct,stats.maxDistinct)} · تضمین جدید قابل اجرا: ${fmt(stats.newGuaranteed)}</p>${stats.relaxed?'<div class="note">استخر یا تعداد کارت برای تمام قیود تنوع/آیتم جدید کافی نیست؛ مقدار قابل اجرا در بالا آمده است. هر کمیابیِ دارای کارت، حداقل یک آیتم متفاوت لازم دارد.</div>':''}`:''}<div class="scroll"><table><tr><th>کمیابی</th><th>کارت؛ حداقل تا حداکثر</th><th>شانس یک کارت بیشتر</th><th>شانس حضور کمیابی</th><th>میانگین نسخه</th></tr>${d.rarities.map(r=>{const k=r.id;return `<tr><td>${r.name}</td><td>${k==='common'?range(a.commonMin,a.commonMax):range(a.fixed[k],a.fixed[k]+(a.extra[k]>1e-10?1:0))}</td><td>${k==='common'?'باقی‌ماندهٔ کل':pc(a.extra[k])}</td><td>${pc(a.present[k])}</td><td>${precise(a.mean[k])}</td></tr>`;}).join('')}</table></div><p class="muted">کارتِ کمیاب‌تر جای معمولی را می‌گیرد؛ مجموع کارت ثابت است. تضمین‌های جدول، کف محتوا هستند؛ ضرایب تاریخی ممکن است کف بالاتری بسازند.</p><details><summary>احتمال تک‌تک آیتم‌ها</summary><p>آیتم‌های بازشدهٔ این لول نسخهٔ پایه را دارند و صندوق نسخه‌های ارتقا را می‌دهد.</p>${stats?`<div class="scroll"><table><tr><th>آیتم</th><th>احتمال حضور</th><th>میانگین نسخه</th></tr>${d.items.map(i=>{const v=stats.items[i.id];return `<tr><td>${esc(i.name)}${v?'':' · قفل'}</td><td>${pc(v?.present??0)}</td><td>${precise(v?.copies??0)}</td></tr>`;}).join('')}</table></div>`:'پس از دسترسی به صندوق قابل محاسبه است.'}</details><details><summary>همهٔ حالت‌های تعداد کارت (${a.outcomes.length})</summary><div class="scroll"><table><tr>${d.rarities.map(r=>`<th>${r.name}</th>`).join('')}<th>احتمال</th></tr>${a.outcomes.map(o=>`<tr>${Balance.keys.map(k=>`<td>${fmt(o[k])}</td>`).join('')}<td>${pc(o.probability)}</td></tr>`).join('')}</table></div><p>در هر حالت، سکه به‌طور یکنواخت از بازهٔ صحیح انتخاب می‌شود. احتمال هر عدد سکه ۱ تقسیم بر ${fmt(a.maxCoin-a.minCoin+1)} است.</p></details>`;}
function addRewardRow(path){mutate(()=>{const rows=at(d,path),level=Array.from({length:d.progression.thresholds.length-accountMilestones.palace+1},(_,i)=>i+accountMilestones.palace).find(value=>!rows.some(row=>row.accountLevel===value));if(level===undefined)throw Error('برای همهٔ لول‌های حساب ردیف موجود است.');const source=rows.findLast(row=>row.accountLevel<level);rows.push({...structuredClone(source),accountLevel:level});rows.sort((a,b)=>a.accountLevel-b.accountLevel);});}
function removeRewardRow(path,index){mutate(()=>{if(index===0)throw Error('ردیف آغاز قصر باید باقی بماند.');at(d,path).splice(index,1);});}
function desktopChestEditor(c,path,shop){const active=Balance.row(c,d.progression.previewLevel);return `<details class="edit-panel" open><summary>جدول قابل‌ویرایش پاداش بر اساس لول حساب</summary><div class="grid">${field(c.name,[...path,'name'])}${field(c.hours,[...path,'hours'],'زمان بازشدن؛ ساعت')}${shop?'دروازهٔ فروشگاه از لول حساب '+fmt(c.unlockAccountLevel):''}${shop?field(c.cashCost,[...path,'cashCost'],'GemCost · قیمت خرید؛ اسکناس'):''}</div><p>هر ردیف از لول حساب مشخص‌شده تا ردیف بعد معتبر است. برای خوانایی، جدول را افقی جابه‌جا کن؛ نام ردیف و ستون‌ها ثابت می‌مانند.</p><div class="curve-scroll"><table class="curve-table"><thead><tr>${Object.entries(rewardColumns).map(([k,v])=>`<th>${v}<small dir="ltr">${k}</small></th>`).join('')}<th>حذف</th></tr></thead><tbody>${c.rewardRows.map((r,i)=>`<tr class="${r===active?'current-row':''}">${Object.keys(rewardColumns).map(k=>`<td>${k==='accountLevel'?fmt(r.accountLevel):field(r[k],[...path,'rewardRows',i,k],rewardColumns[k])}</td>`).join('')}<td>${i?`<button onclick='removeRewardRow(${JSON.stringify([...path,'rewardRows'])},${i})'>حذف</button>`:'پایه'}</td></tr>`).join('')}</tbody></table></div><button onclick='addRewardRow(${JSON.stringify([...path,'rewardRows'])})'>＋ ردیف پاداش</button><details><summary>معنی پارامترها و قواعد اجرا</summary><p>totalCards: تعداد نسخهٔ کارت؛ rareCards / epicCards / legendaryCards: حداقل نسخهٔ تضمینی. کمیابی قفل‌شده به معمولی تبدیل می‌شود. GemCost قیمت خرید صندوق فروشگاهی است؛ هیچ صندوقی اسکناس پاداش نمی‌دهد. newCharacters: حداقل آیتم واجد دریافت که بازیکن هنوز مالک آن نیست. minDiffCards / maxDiffCards: تعداد شناسهٔ متفاوت، نه تعداد نسخه.</p><p>اگر آیتم جدید کافی نباشد، تضمین به تعداد ممکن محدود می‌شود؛ تعداد آیتم متفاوت هم با تعداد کارت، استخر و کمیابی‌های حاضر محدود می‌شود. حداقل یک آیتم برای هر کمیابی حاضر حفظ می‌شود؛ پیش‌نمایش کاهش/افزایش لازم را اعلام می‌کند.</p><p>این معانی، قرارداد اجرایی حکم‌اند؛ از تصویر نمی‌توان الگوریتم بازی مبدأ را استخراج کرد. اعداد تصویر کپی نشده‌اند.</p></details><details><summary>ضرایب تاریخی احتمال؛ پیشرفته</summary><div class="grid">${['rare','epic','legendary'].map(k=>field(c[k+'Factor'],[...path,k+'Factor'],'مخرج '+d.rarities.find(r=>r.id===k).name)).join('')}</div><p>ضریب کمتر، سهم بیشتر؛ تغییر این ضرایب یا بالا بردن تضمین‌ها، تطابق با مدل مرجع را تغییر می‌دهد.</p></details>${field(c.reference,[...path,'reference'],'یادداشت طراح')}</details>`;}
function chestCard(c,i,shop=false){return `<article class="chest-design" style="--chest-tone:${['#ba9275','#b4c9dd','#eac476','#b99ae8'][i%4]}"><div class="chest-head"><div class="chest-symbol">${shop?'♛':'▣'}</div><div><small>${shop?'فروشگاه':'چرخهٔ برد'}</small><h3>${esc(c.name)}</h3></div></div><div class="chest-body"><div class="legend"><span>زمان: ${c.hours===0?'فوری':fmt(c.hours)+' ساعت'}</span><span>${shop?'خرید: '+fmt(c.cashCost):'بازکردن از ابتدا: '+fmt(instant(c.hours*60))} اسکناس</span></div>${rewardPreview(c)}${chestEditor(c,[shop?'shopChests':'chests',i],shop)}</div></article>`;}
function chestComparison(list,shop){return `<section><h2>مقایسه در لول حساب ${fmt(d.progression.previewLevel)}</h2><div class="scroll"><table><tr><th>صندوق</th><th>کل کارت</th><th>حداقل سکه</th><th>حداکثر سکه</th><th>احتمال لجندری</th><th>زمان</th>${shop?'<th>قیمت خرید</th>':''}</tr>${list.map(c=>{const a=atPreview(c);return `<tr><td>${esc(c.name)}${a.locked?' · قفل':''}</td><td>${fmt(a.n)}</td><td>${fmt(a.minCoin)}</td><td>${fmt(a.maxCoin)}</td><td>${pc(a.present.legendary)}</td><td>${fmt(c.hours)} ساعت</td>${shop?`<td>${fmt(c.cashCost)} اسکناس</td>`:''}</tr>`;}).join('')}</table></div></section>`;}
function economy(){const pack=Math.max(...d.store.coinPacks.map(p=>p.coins/p.cashCost));return `<h2>اقتصاد سکه و فروشگاه</h2>${previewControls()}<section><h3>کنترل ارزش اسکناس</h3><p>بهترین بستهٔ سکهٔ فعلی ${fmt(pack)} سکه / اسکناس. مقایسه فقط پاداش سکه است؛ ارزش کارت‌ها در آن لحاظ نشده. بازکردن فوری با زمان کامل محاسبه شده است.</p><div class="scroll"><table><tr><th>صندوق</th><th>بازهٔ سکهٔ فعلی</th><th>سکهٔ میانگین / اسکناس</th><th>سکهٔ حداکثر / اسکناس</th></tr>${[...d.chests,...d.shopChests].map(c=>{const a=atPreview(c),price=c.cashCost??instant(c.hours*60);return `<tr><td>${esc(c.name)}</td><td>${range(a.minCoin,a.maxCoin)}</td><td>${price?precise(a.gold/price):'رایگان'}</td><td>${price?precise(a.maxCoin/price):'رایگان'}</td></tr>`;}).join('')}</table></div><p>${esc(d.balance.overflowPolicy)}</p></section><section><h3>میزها، XP و مصرف سکه</h3><p>${accountMatchXpPolicy(d.progression)}</p><div class="scroll"><table><tr><th>میز</th><th>ورودی</th><th>پاداش برد</th><th>تعداد دست / XP مسابقه</th><th>برد سربه‌سر</th><th>جام برد</th><th>جام کسرشده در باخت</th></tr>${d.economy.tables.map(v=>`<tr><td>${esc(v.name)}</td><td>${fmt(v.entry)}</td><td>${fmt(v.reward)}</td><td>${fmt(v.hands)} دست · ${fmt(v.xp)} XP</td><td>${v.reward?pc(v.entry/v.reward):'بدون پاداش'}</td><td>${fmt(v.winTrophy)}</td><td>${fmt(v.loseTrophy)}</td></tr>`).join('')}</table></div><p>جام برد و باخت، آمار رقابتی میز است. پیشرفت حساب و پاداش‌ها بر اساس لول حساب‌اند. بوستر سکه فقط روی مسابقه اعمال شود، نه پاداش صندوق یا خرید.</p></section><details><summary>ویرایش اقتصاد</summary>${tree(d.economy,['economy'])}</details><details><summary>ویرایش بسته‌های فروشگاه</summary>${tree(d.store,['store'])}</details>`;}
