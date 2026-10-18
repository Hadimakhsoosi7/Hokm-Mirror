const rewardColumns={trophies:'از جام',totalCards:'کل کارت',minCoin:'سکهٔ حداقل',maxCoin:'سکهٔ حداکثر',rareCards:'کمیاب تضمینی',epicCards:'حماسی تضمینی',legendaryCards:'لجندری تضمینی',newCharacters:'آیتم جدید',minDiffCards:'حداقل آیتم متفاوت',maxDiffCards:'حداکثر آیتم متفاوت'};
function atPreview(c){return Balance.contents(d,c,d.balance.previewTrophies,Math.max(d.balance.previewTrophies,d.balance.previewHighestTrophies));}
function range(min,max){return min===max?fmt(min):fmt(min)+' تا '+fmt(max);}
function migrateBalance(x){
 if(x.balanceVersion===5)return x;
 if(x.balanceVersion===4)return migrateCoinRanges(x);
 if(x.balanceVersion===3)return migrateChestEconomy(x);
 if(x.balanceVersion===2)return migrateChestEconomy(migrateTrophyGrid(x));
 const old=x.balanceVersion===1;
 if(!old){
  x.balanceArchive={note:'نسخهٔ قبل از بالانس؛ برای بازیابی ویرایش‌ها',chests:structuredClone(x.chests),shopChests:structuredClone(x.shopChests??[]),levels:structuredClone(x.levels),items:structuredClone(x.items),rules:structuredClone(x.rules)};
  for(const k of ['balance','chests','shopChests','rules','decisions','research'])x[k]=structuredClone(defaults[k]);
  x.levels.forEach(r=>r.gold=defaults.levels.find(v=>v.level===r.level)?.gold??null);
  x.items.forEach(i=>{const model=defaults.items.find(j=>j.name===i.name);if(model)i.unlockTrophies=model.unlockTrophies;});
  x.meta.notes=defaults.meta.notes;
 }else{
  x.balance.previewHighestTrophies=x.balance.previewTrophies;
  for(const k of ['rewardPolicy','selection','snapshot'])x.balance[k]=defaults.balance[k];
  x.rules.rewardSnapshot=x.balance.snapshot;
  for(const c of [...x.chests,...x.shopChests]){
   c.rewardRows=x.balance.stages.map(s=>{const a=Balance.contents(x,c,s.trophies);return {trophies:s.trophies,totalCards:a.n,minCoin:Math.floor(a.gold*.875),maxCoin:Math.ceil(a.gold*1.125),minGem:0,maxGem:0,rareCards:a.fixed.rare,epicCards:a.fixed.epic,legendaryCards:a.fixed.legendary,newCharacters:0,minDiffCards:1,maxDiffCards:c.pureLegendary?1:5};});
   delete c.gold;delete c.totalCards;
  }
 }
 x.balanceVersion=2;return migrateChestEconomy(migrateTrophyGrid(x));
}
function migrateChestEconomy(x){
 x.chestEconomyArchive={note:'پیش از حذف پاداش اسکناس و اعمال اعداد جدید کاربر',chests:structuredClone(x.chests),shopChests:structuredClone(x.shopChests)};
 for(const c of [...x.chests,...x.shopChests]){
  const model=[...defaults.chests,...defaults.shopChests].find(v=>v.id===c.id),shop=x.shopChests.includes(c);
  c.rewardRows.forEach(r=>{
   const m=model.rewardRows.find(v=>v.trophies===r.trophies);r.minCoin=m.minCoin;r.maxCoin=m.maxCoin;
   if(shop)r.totalCards=m.totalCards;
   delete r.minGem;delete r.maxGem;
   r.rareCards=m.rareCards;r.epicCards=m.epicCards;r.legendaryCards=m.legendaryCards;
  });
  if(shop){c.cashCost=model.cashCost;c.pureLegendary=false;c.rareFactor=model.rareFactor;c.epicFactor=model.epicFactor;c.legendaryFactor=model.legendaryFactor;c.reference=model.reference;if(c.id==='shop_legendary')c.rewardRows.forEach(r=>r.maxDiffCards=Math.max(5,r.maxDiffCards));}
 }
 x.balance.rewardPolicy=defaults.balance.rewardPolicy;x.decisions=structuredClone(defaults.decisions);x.balanceVersion=4;return migrateCoinRanges(x);
}
function migrateCoinRanges(x){
 x.coinRangeArchive=structuredClone(x.chests);
 for(const c of x.chests){const model=defaults.chests.find(v=>v.id===c.id);if(!model)continue;for(const r of c.rewardRows){const m=model.rewardRows.find(v=>v.trophies===r.trophies);if(m){r.minCoin=m.minCoin;r.maxCoin=m.maxCoin;}}}
 x.balance.rewardPolicy=defaults.balance.rewardPolicy;x.balanceVersion=5;return x;
}
function migrateTrophyGrid(x){
 x.trophyGridArchive={chests:structuredClone(x.chests),shopChests:structuredClone(x.shopChests),items:structuredClone(x.items),balance:structuredClone(x.balance)};
 for(const [index,c] of x.chests.entries()){
  const model=defaults.chests.find(v=>v.id===c.id)||defaults.chests[index],oldRows=c.rewardRows;
  c.rewardRows=model.rewardRows.map(r=>{const previous=oldRows.filter(v=>v.trophies<=Math.min(r.trophies,5000)).at(-1)||oldRows[0];return {...previous,...Object.fromEntries(['trophies','totalCards','minCoin','maxCoin','rareCards','epicCards','legendaryCards'].map(k=>[k,r[k]]))};});
 }
 for(const c of x.shopChests){
  const rows=c.rewardRows.map(r=>({...r,trophies:r.trophies*2}));
  c.rewardRows=defaults.balance.stages.map(s=>{const lo=rows.filter(r=>r.trophies<=s.trophies).at(-1)||rows[0],hi=rows.find(r=>r.trophies>=s.trophies)||rows.at(-1),f=hi.trophies===lo.trophies?0:(s.trophies-lo.trophies)/(hi.trophies-lo.trophies);return Object.fromEntries(Object.keys(rewardColumns).map(k=>[k,k==='trophies'?s.trophies:Math.round(lo[k]+(hi[k]-lo[k])*f)]));});
  c.unlockTrophies=defaults.shopChests.find(v=>v.id===c.id)?.unlockTrophies??Math.min(10000,Math.round(c.unlockTrophies/1000)*1000);
 }
 x.items.forEach(i=>i.unlockTrophies=defaults.items.find(v=>v.name===i.name)?.unlockTrophies??(i.unlockTrophies===null?null:Math.min(10000,Math.round(i.unlockTrophies/1000)*1000)));
 for(const k of ['stages','monthlyLegendaryUnlock','monthlyPolicy','trophyGridVersion','trophyMin','trophyMax','trophyStep'])x.balance[k]=structuredClone(defaults.balance[k]);
 x.balance.previewTrophies=Math.min(10000,x.balance.previewTrophies);x.balance.previewHighestTrophies=Math.min(10000,x.balance.previewHighestTrophies);
 x.decisions=structuredClone(defaults.decisions);x.balanceVersion=3;return x;
}
function validateBalance(x){
 if(x.balanceVersion!==5||!x.balance)throw Error('مدل جدول صندوق مفقود است.');
 const b=x.balance;
 if(!Array.isArray(b.roadCoins)||!Array.isArray(b.stages)||!b.stages.length)throw Error('تنظیمات مسیر جام ناقص است.');
 if(!x.items.some(i=>i.rarity==='common'&&i.unlockTrophies===0))throw Error('حداقل یک آیتم معمولی باید از صفر جام در دسترس باشد.');
 for(const k of ['previewTrophies','previewHighestTrophies','monthlyLegendaryCopies','monthlyLegendaryUnlock'])if(!Number.isInteger(b[k])||b[k]<0)throw Error('جام و تعداد جایزه باید صحیح و نامنفی باشند.');
 for(const k of ['previewTrophies','previewHighestTrophies','monthlyLegendaryUnlock'])if(b[k]>10000)throw Error('بازهٔ جام صفر تا ۱۰٬۰۰۰ است.');
 for(const i of x.items)if(i.unlockTrophies!==null&&(i.unlockTrophies>10000||i.unlockTrophies%1000!==0))throw Error('آستانهٔ آیتم باید از صفر تا ۱۰٬۰۰۰ با گام ۱۰۰۰ باشد.');
 for(const c of [...x.chests,...x.shopChests]){
  if(!c.name?.trim()||typeof c.reference!=='string'||typeof c.pureLegendary!=='boolean')throw Error('مشخصات صندوق معتبر نیست.');
  if(!Number.isInteger(c.unlockTrophies)||c.unlockTrophies<0||!Number.isFinite(c.hours)||c.hours<0)throw Error('زمان یا جام صندوق معتبر نیست.');
  if(x.shopChests.includes(c)&&(!Number.isInteger(c.cashCost)||c.cashCost<=0))throw Error('قیمت خرید باید صحیح و مثبت باشد.');
  for(const k of ['rareFactor','epicFactor','legendaryFactor'])if(!Number.isFinite(c[k])||c[k]<=0)throw Error('ضریب کمیابی باید مثبت باشد.');
  if(!Array.isArray(c.rewardRows)||!c.rewardRows.length||c.rewardRows.length>60||c.rewardRows[0].trophies!==0)throw Error('جدول هر صندوق باید از صفر شروع شود و حداکثر ۶۰ ردیف داشته باشد.');
  c.rewardRows.forEach((r,i)=>{
   if('minGem' in r||'maxGem' in r)throw Error('صندوق پاداش اسکناس ندارد؛ ستون‌های اسکناس مجاز نیستند.');
   for(const k of Object.keys(rewardColumns))if(!Number.isInteger(r[k])||r[k]<0)throw Error('عدد صحیح و نامنفی برای '+rewardColumns[k]+' لازم است.');
   if(r.trophies>10000||r.trophies%1000!==0||i&&r.trophies<=c.rewardRows[i-1].trophies)throw Error('آستانه‌های جام باید صعودی، صفر تا ۱۰٬۰۰۰ و مضرب ۱۰۰۰ باشند.');
   if(r.totalCards<1||r.minCoin>r.maxCoin||r.minDiffCards<1||r.minDiffCards>r.maxDiffCards||r.maxDiffCards>50)throw Error('حداقل/حداکثر یا کل کارت ناسازگار است؛ سقف تنوع ۵۰ است.');
   if(r.rareCards+r.epicCards+r.legendaryCards>r.totalCards||r.newCharacters>r.maxDiffCards)throw Error('تضمین‌ها بیشتر از ظرفیت کارت یا تنوع صندوق‌اند.');
   if(c.pureLegendary&&(r.totalCards!==1||r.legendaryCards!==1||r.rareCards||r.epicCards))throw Error('افسانه‌ای خالص دقیقاً یک کارت لجندری دارد.');
  });
  const points=new Set([b.previewTrophies,...c.rewardRows.map(r=>r.trophies),...x.items.map(i=>i.unlockTrophies).filter(t=>t!==null)]);
  for(const t of points){Balance.contents(x,c,t);Balance.contents(x,c,t,Math.max(t,b.previewHighestTrophies));}
 }
 for(const r of b.roadCoins)if(!Number.isInteger(r.coins)||r.coins<0)throw Error('سکهٔ مسیر باید صحیح باشد.');
}
function previewControls(){const t=d.balance.previewTrophies,high=Math.max(t,d.balance.previewHighestTrophies);return `<section><h3>پیش‌نمایش بازیکن</h3><div class="grid">${field(t,['balance','previewTrophies'],'جام فعلی هنگام کسب صندوق؛ معیار پاداش')}${field(d.balance.previewHighestTrophies,['balance','previewHighestTrophies'],'بالاترین جام بازشده؛ معیار استخر آیتم‌ها')}</div><p>جام مؤثر استخر: ${fmt(high)} · ${d.rarities.map(r=>r.name+': '+fmt(Balance.pool(d,high,r.id).length)+' آیتم').join(' · ')}</p><p>هر صندوق جدول مستقل دارد. ردیفی با بزرگ‌ترین «از جام» که از جام فعلی بیشتر نیست، انتخاب می‌شود؛ بین ردیف‌ها مقدار ثابت است.</p></section>`;}
function rewardPreview(c){const a=atPreview(c),stats=a.locked?null:Balance.itemStats(a);return `${a.locked?'<div class="note">خرید این صندوق در دسترس نیست؛ اعداد، پیش‌نمایش تنظیمات‌اند.</div>':''}<div class="reward-totals"><div><small>بازهٔ سکه</small><strong>${range(a.minCoin,a.maxCoin)}</strong><small>میانگین ${fmt(a.gold)}</small></div><div><small>کل کارت</small><strong>${fmt(a.n)}</strong></div></div><p>ردیف فعال: از ${fmt(a.row.trophies)} جام · تنوع در تنظیمات ${range(a.row.minDiffCards,a.row.maxDiffCards)} آیتم · تضمین آیتم جدید ${fmt(a.row.newCharacters)}</p>${stats?`<p class="muted">تنوع ممکن برای این بازیکن: ${range(stats.minDistinct,stats.maxDistinct)} · تضمین جدید قابل اجرا: ${fmt(stats.newGuaranteed)}</p>${stats.relaxed?'<div class="note">استخر یا تعداد کارت برای تمام قیود تنوع/آیتم جدید کافی نیست؛ مقدار قابل اجرا در بالا آمده است. هر کمیابیِ دارای کارت، حداقل یک آیتم متفاوت لازم دارد.</div>':''}`:''}<div class="scroll"><table><tr><th>کمیابی</th><th>کارت؛ حداقل تا حداکثر</th><th>شانس یک کارت بیشتر</th><th>شانس حضور کمیابی</th><th>میانگین نسخه</th></tr>${d.rarities.map(r=>{const k=r.id;return `<tr><td>${r.name}</td><td>${k==='common'?range(a.commonMin,a.commonMax):range(a.fixed[k],a.fixed[k]+(a.extra[k]>1e-10?1:0))}</td><td>${k==='common'?'باقی‌ماندهٔ کل':pc(a.extra[k])}</td><td>${pc(a.present[k])}</td><td>${precise(a.mean[k])}</td></tr>`;}).join('')}</table></div><p class="muted">کارتِ کمیاب‌تر جای معمولی را می‌گیرد؛ مجموع کارت ثابت است. تضمین‌های جدول، کف محتوا هستند؛ ضرایب تاریخی ممکن است کف بالاتری بسازند.</p><details><summary>احتمال تک‌تک آیتم‌ها</summary><p>محاسبه با تنظیمات تنوع و تضمین آیتم جدید، نسبت به مالکیت ثبت‌شده در تب آیتم‌ها.</p>${stats?`<div class="scroll"><table><tr><th>آیتم</th><th>احتمال حضور</th><th>میانگین نسخه</th></tr>${d.items.map(i=>{const v=stats.items[i.id];return `<tr><td>${esc(i.name)}${v?'':' · قفل'}</td><td>${pc(v?.present??0)}</td><td>${precise(v?.copies??0)}</td></tr>`;}).join('')}</table></div>`:'پس از دسترسی به صندوق قابل محاسبه است.'}</details><details><summary>همهٔ حالت‌های تعداد کارت (${a.outcomes.length})</summary><div class="scroll"><table><tr>${d.rarities.map(r=>`<th>${r.name}</th>`).join('')}<th>احتمال</th></tr>${a.outcomes.map(o=>`<tr>${Balance.keys.map(k=>`<td>${fmt(o[k])}</td>`).join('')}<td>${pc(o.probability)}</td></tr>`).join('')}</table></div><p>در هر حالت، سکه به‌طور یکنواخت از بازهٔ صحیح انتخاب می‌شود. احتمال هر عدد سکه ۱ تقسیم بر ${fmt(a.maxCoin-a.minCoin+1)} است.</p></details>`;}
function addRewardRow(path){mutate(()=>{const rows=at(d,path),t=Array.from({length:11},(_,i)=>i*1000).find(v=>!rows.some(r=>r.trophies===v));if(t===undefined)throw Error('هر ۱۱ پلهٔ جام موجود است.');const source=rows.filter(r=>r.trophies<t).at(-1)||rows[0];rows.push({...structuredClone(source),trophies:t});rows.sort((a,b)=>a.trophies-b.trophies);});}
function removeRewardRow(path,index){mutate(()=>{if(index===0)throw Error('ردیف صفر جام باید باقی بماند.');at(d,path).splice(index,1);});}
function desktopChestEditor(c,path,shop){const active=Balance.row(c,d.balance.previewTrophies);return `<details class="edit-panel" open><summary>جدول قابل‌ویرایش صندوق برحسب جام</summary><div class="grid">${field(c.name,[...path,'name'])}${field(c.hours,[...path,'hours'],'زمان بازشدن؛ ساعت')}${field(c.unlockTrophies,[...path,'unlockTrophies'],'جام لازم برای دسترسی')}${shop?field(c.cashCost,[...path,'cashCost'],'GemCost · قیمت خرید؛ اسکناس'):''}</div><p>هر ردیف از جام مشخص‌شده تا ردیف بعد معتبر است. برای خوانایی، جدول را افقی جابه‌جا کن؛ نام ردیف و ستون‌ها ثابت می‌مانند.</p><div class="curve-scroll"><table class="curve-table"><thead><tr>${Object.entries(rewardColumns).map(([k,v])=>`<th>${v}<small dir="ltr">${k}</small></th>`).join('')}<th>حذف</th></tr></thead><tbody>${c.rewardRows.map((r,i)=>`<tr class="${r===active?'current-row':''}">${Object.keys(rewardColumns).map(k=>`<td>${field(r[k],[...path,'rewardRows',i,k],rewardColumns[k])}</td>`).join('')}<td>${i?`<button onclick='removeRewardRow(${JSON.stringify([...path,'rewardRows'])},${i})'>حذف</button>`:'پایه'}</td></tr>`).join('')}</tbody></table></div><button onclick='addRewardRow(${JSON.stringify([...path,'rewardRows'])})'>＋ ردیف جام</button><details><summary>معنی پارامترها و قواعد اجرا</summary><p>totalCards: تعداد نسخهٔ کارت؛ rareCards / epicCards / legendaryCards: حداقل نسخهٔ تضمینی. کمیابی قفل‌شده به معمولی تبدیل می‌شود. GemCost قیمت خرید صندوق فروشگاهی است؛ هیچ صندوقی اسکناس پاداش نمی‌دهد. newCharacters: حداقل آیتم واجد دریافت که بازیکن هنوز مالک آن نیست. minDiffCards / maxDiffCards: تعداد شناسهٔ متفاوت، نه تعداد نسخه.</p><p>اگر آیتم جدید کافی نباشد، تضمین به تعداد ممکن محدود می‌شود؛ تعداد آیتم متفاوت هم با تعداد کارت، استخر و کمیابی‌های حاضر محدود می‌شود. حداقل یک آیتم برای هر کمیابی حاضر حفظ می‌شود؛ پیش‌نمایش کاهش/افزایش لازم را اعلام می‌کند.</p><p>این معانی، قرارداد اجرایی حکم‌اند؛ از تصویر نمی‌توان الگوریتم بازی مبدأ را استخراج کرد. اعداد تصویر کپی نشده‌اند.</p></details><details><summary>ضرایب تاریخی احتمال؛ پیشرفته</summary><div class="grid">${['rare','epic','legendary'].map(k=>field(c[k+'Factor'],[...path,k+'Factor'],'مخرج '+d.rarities.find(r=>r.id===k).name)).join('')}</div><p>ضریب کمتر، سهم بیشتر؛ تغییر این ضرایب یا بالا بردن تضمین‌ها، تطابق با مدل مرجع را تغییر می‌دهد.</p></details>${field(c.reference,[...path,'reference'],'یادداشت طراح')}</details>`;}
function chestCard(c,i,shop=false){return `<article class="chest-design" style="--chest-tone:${['#ba9275','#b4c9dd','#eac476','#b99ae8'][i%4]}"><div class="chest-head"><div class="chest-symbol">${shop?'♛':'▣'}</div><div><small>${shop?'فروشگاه':'چرخهٔ برد'}</small><h3>${esc(c.name)}</h3></div></div><div class="chest-body"><div class="legend"><span>زمان: ${c.hours===0?'فوری':fmt(c.hours)+' ساعت'}</span><span>${shop?'خرید: '+fmt(c.cashCost):'بازکردن از ابتدا: '+fmt(instant(c.hours*60))} اسکناس</span></div>${rewardPreview(c)}${chestEditor(c,[shop?'shopChests':'chests',i],shop)}</div></article>`;}
function chestComparison(list,shop){return `<section><h2>مقایسه در ${fmt(d.balance.previewTrophies)} جام</h2><div class="scroll"><table><tr><th>صندوق</th><th>کل کارت</th><th>حداقل سکه</th><th>حداکثر سکه</th><th>احتمال لجندری</th><th>زمان</th>${shop?'<th>قیمت خرید</th>':''}</tr>${list.map(c=>{const a=atPreview(c);return `<tr><td>${esc(c.name)}${a.locked?' · قفل':''}</td><td>${fmt(a.n)}</td><td>${fmt(a.minCoin)}</td><td>${fmt(a.maxCoin)}</td><td>${pc(a.present.legendary)}</td><td>${fmt(c.hours)} ساعت</td>${shop?`<td>${fmt(c.cashCost)} اسکناس</td>`:''}</tr>`;}).join('')}</table></div></section>`;}
function economy(){const s=Balance.scenario(d,d.balance.previewTrophies,Math.max(d.balance.previewTrophies,d.balance.previewHighestTrophies)),cost=d.items.reduce((v,i)=>v+totals(i).gold,0),pack=Math.max(...d.store.coinPacks.map(p=>p.coins/p.cashCost));return `<h2>اقتصاد سکه با بازهٔ پاداش</h2>${previewControls()}<section><h3>سناریوی روزانه</h3><div class="grid">${['freeMatchesPerDay','freeMatchWinRate','freeChestOpenPerDay','freeTableId'].map(k=>field(d.rules[k],['rules',k])).join('')}</div><p>محاسبات بر میانگین توزیع یکنواخت سکه است: (حداقل + حداکثر) ÷ ۲. فرض دریافت همهٔ پاداش‌های ۷روزه و تکمیل مسیر رایگان در ۳۰ روز؛ بدون خرید و بوستر و جوایز یک‌باره.</p><div class="summary-grid"><div class="summary-box"><small>صندوق مؤثر / روز</small><strong>${precise(s.opens)}</strong></div><div class="summary-box"><small>میانگین سکهٔ صندوق / روز</small><strong>${fmt(s.opens*s.avgGold)}</strong></div><div class="summary-box"><small>سکهٔ خالص / روز</small><strong>${fmt(s.net)}</strong></div></div><p>بازهٔ سکهٔ صندوق‌ها / روز با فرض همین تعداد و ترکیب میانگین چرخه: ${range(s.opens*s.minGold,s.opens*s.maxGold)}؛ بازی ${fmt(s.match)}، پاداش روزانه ${fmt(s.daily)} و مسیر رایگان ${fmt(s.pass)} اضافه می‌شوند. این بازهٔ چرخهٔ میانگین است؛ تضمین درآمد یک روز واقعی نیست.</p><p>کل هزینهٔ ارتقا ${fmt(cost)} سکه؛ تقسیم صرف بر درآمد فعلی ${s.net>0?fmt(cost/s.net)+' روز':'قابل محاسبه نیست'}؛ زمان فول‌مکس نیست، چون کارت و شروع تدریجی جدا هستند.</p><p>در ۳۰ روز: ${precise(s.opens*s.mean.legendary*30)} لجندری شانسی + ${fmt(s.monthlyLegendary)} تضمینیِ تکمیل مسیر رایگان؛ نسبت به فرض جام و استخر بالا.</p></section><section><h3>کنترل ارزش اسکناس</h3><p>بهترین بستهٔ سکهٔ فعلی ${fmt(pack)} سکه / اسکناس. مقایسه فقط پاداش سکه است؛ ارزش کارت‌ها در آن لحاظ نشده. بازکردن فوری با زمان کامل محاسبه شده است.</p><div class="scroll"><table><tr><th>صندوق</th><th>بازهٔ سکهٔ فعلی</th><th>سکهٔ میانگین / اسکناس</th><th>سکهٔ حداکثر / اسکناس</th></tr>${[...d.chests,...d.shopChests].map(c=>{const a=atPreview(c),price=c.cashCost??instant(c.hours*60);return `<tr><td>${esc(c.name)}</td><td>${range(a.minCoin,a.maxCoin)}</td><td>${price?precise(a.gold/price):'رایگان'}</td><td>${price?precise(a.maxCoin/price):'رایگان'}</td></tr>`;}).join('')}</table></div><p>${esc(d.balance.overflowPolicy)}</p></section><section><h3>میزها و مصرف سکه</h3><div class="scroll"><table><tr><th>میز</th><th>ورودی</th><th>پاداش برد</th><th>برد سربه‌سر</th><th>خالص هر بازی با نرخ فعلی</th></tr>${d.economy.tables.map(v=>`<tr><td>${esc(v.name)}</td><td>${fmt(v.entry)}</td><td>${fmt(v.reward)}</td><td>${v.reward?pc(v.entry/v.reward):'بدون پاداش'}</td><td>${fmt(d.rules.freeMatchWinRate/100*v.reward-v.entry)}</td></tr>`).join('')}</table></div><p>میزهای گران در برد ۵۰٪ سکه مصرف می‌کنند؛ اعداد سند به سرور زنده متصل نیستند. بوستر سکه فقط روی مسابقه اعمال شود، نه پاداش صندوق یا خرید.</p></section><details><summary>ویرایش اقتصاد</summary>${tree(d.economy,['economy'])}</details><details><summary>ویرایش بسته‌های فروشگاه</summary>${tree(d.store,['store'])}</details>`;}
