names.rarityDesign='تنظیمات کمیابی‌ها';
navDescriptions.rarityDesign='Count، Coin، XP، قیمت کارت و جای خالی دونیت';
function migrateRarityDesign(x){
 if(x.rarityDesign?.version===4){
  for(const rarity of x.rarityDesign.rarities){
   const {donation}=rarity;
   if(!donation.byTrophy)continue;
   donation.byAccountLevel=donation.byTrophy.map(({trophies,...row})=>({...row,accountLevel:3+trophies/1000}));
   delete donation.byTrophy;
  }
  return x;
 }
 if(x.rarityDesign?.version===3)return migrateLegendarySettings(x);
 if(x.rarityDesign?.version===2)return migrateEpicSettings(x);
 if(x.rarityDesign?.version===1){
  const index=x.rarityDesign.rarities.findIndex(r=>r.id==='rare');
  x.rareSettingsArchive=structuredClone(x.rarityDesign.rarities[index]);
  const rare=structuredClone(defaults.rarityDesign.rarities.find(r=>r.id==='rare'));
  rare.GemCost=rare.CoinCost/x.rarityDesign.coinsPerCash;
  x.rarityDesign.rarities[index]=rare;x.rarityDesign.version=2;syncRarityDesign(x);return migrateEpicSettings(x);
 }
 x.rarityDesignArchive={levels:structuredClone(x.levels),coinPacks:structuredClone(x.store.coinPacks)};
 x.rarityDesign=structuredClone(defaults.rarityDesign);
 for(const r of x.rarityDesign.rarities.filter(r=>r.configured))x.levels.forEach(l=>l[r.id]=r.curve[l.level-1]?.count??null);
 x.store.coinPacks.forEach(p=>p.coins=p.cashCost*x.rarityDesign.coinsPerCash);return x;
}
function migrateEpicSettings(x){
 const index=x.rarityDesign.rarities.findIndex(r=>r.id==='epic');
 x.epicSettingsArchive=structuredClone(x.rarityDesign.rarities[index]);
 const epic=structuredClone(defaults.rarityDesign.rarities.find(r=>r.id==='epic'));
 epic.GemCost=epic.CoinCost/x.rarityDesign.coinsPerCash;
 x.rarityDesign.rarities[index]=epic;x.rarityDesign.version=3;syncRarityDesign(x);return migrateLegendarySettings(x);
}
function migrateLegendarySettings(x){
 const index=x.rarityDesign.rarities.findIndex(r=>r.id==='legendary');
 x.legendarySettingsArchive=structuredClone(x.rarityDesign.rarities[index]);
 const legendary=structuredClone(defaults.rarityDesign.rarities.find(r=>r.id==='legendary'));
 legendary.GemCost=legendary.CoinCost/x.rarityDesign.coinsPerCash;
 x.rarityDesign.rarities[index]=legendary;x.rarityDesign.version=4;syncRarityDesign(x);return x;
}
function syncRarityDesign(x){
 if(!x.rarityDesign)return;
 for(const r of x.rarityDesign.rarities){r.GemCost=r.CoinCost===null?null:r.CoinCost/x.rarityDesign.coinsPerCash;if(r.configured)x.levels.forEach(l=>l[r.id]=r.curve[l.level-1]?.count??null);}
 x.store.coinPacks.forEach(p=>p.coins=p.cashCost*x.rarityDesign.coinsPerCash);
}
function validateRarityDesign(x){
 const a=x.rarityDesign;if(a?.version!==4||a.minIndex!==0||a.maxIndex!==14||!Number.isInteger(a.coinsPerCash)||a.coinsPerCash<=0)throw Error('تنظیمات کمیابی و نرخ اسکناس معتبر نیست.');
 if(a.rarities.map(r=>r.id).join(',')!=='common,rare,epic,legendary')throw Error('چهار تنظیم کمیابی باید موجود باشند.');
 for(const r of a.rarities){
  if(r.GemCost!==(r.CoinCost===null?null:r.CoinCost/a.coinsPerCash))throw Error('GemCost باید از CoinCost و نرخ اسکناس محاسبه شود.');
  if(typeof r.configured!=='boolean'||!Number.isInteger(r.startLevel)||r.startLevel<1||r.startLevel>15||r.CoinCost!==null&&(!Number.isInteger(r.CoinCost)||r.CoinCost<0))throw Error('لول شروع یا قیمت کارت نامعتبر است.');
  if(r.curve.length!==15||r.curve.some((p,i)=>p.index!==i))throw Error('منحنی کمیابی دقیقاً اندیس‌های ۰ تا ۱۴ دارد.');
  for(const p of r.curve)for(const k of ['count','coin','xp'])if(p[k]!==null&&(!Number.isInteger(p[k])||p[k]<0))throw Error('کارت، سکه و XP باید صحیح یا تعیین‌نشده باشند.');
  if(r.configured&&r.curve.some(p=>p.count===null||p.coin===null||p.xp===null))throw Error('منحنی کمیابی فعال باید کامل باشد.');
  for(const k of ['DonateValue','DonateXp','DonateCoin'])if(r.donation[k]!==null&&(!Number.isInteger(r.donation[k])||r.donation[k]<0))throw Error('دونیت باید صحیح یا خالی باشد.');
  if(r.donation.byAccountLevel.length!==11||r.donation.byAccountLevel.some((p,i)=>p.accountLevel!==i+3))throw Error('دونیت باید ۱۱ پله از لول حساب ۳ تا ۱۳ داشته باشد.');
  for(const p of r.donation.byAccountLevel)for(const k of ['DonateRequestCount','MaxUserDonate'])if(p[k]!==null&&(!Number.isInteger(p[k])||p[k]<0))throw Error('مقدار دونیت نامعتبر');
 }
}
function commonTotals(item){let gold=0,cards=0,xp=0,missing=0;const c=d.rarityDesign.rarities.find(r=>r.id===item.rarity);for(let level=c.startLevel+1;level<=item.maxLevel;level++){const row=c.curve[level-1];if(!row||row.count===null||row.coin===null||row.xp===null){missing++;continue;}gold+=row.coin;cards+=row.count;xp+=row.xp;}return {gold,cards,xp,missing};}
function totals(item){const r=d.rarityDesign?.rarities.find(r=>r.id===item.rarity);return r?.configured?commonTotals(item):legacyTotals(item);}
function rarityTotalsView(){const all=d.items.map(totals);return `<section><h2>سقف لول و جمع هزینهٔ آیتم‌ها</h2><label>سقف نمایشی؛ ۱۵ معادل اندیس ۱۴ است</label><input type="number" min="9" max="50" value="${d.meta.maxLevel}" onchange="setCap(Number(this.value))"><p>جمع از لول شروع کمیابی تا سقف هر آیتم؛ اولین کارت کشف جداست. داده‌های منحنی فقط اندیس ۰ تا ۱۴ را دارند؛ سقف بالاتر هزینهٔ نامشخص خواهد داشت.</p><div class="scroll"><table><tr><th>آیتم</th><th>کمیابی</th><th>کارت ارتقا</th><th>سکه</th><th>XP ارتقا</th><th>وضعیت</th></tr>${d.items.map((item,i)=>`<tr><td>${esc(item.name)}</td><td>${d.rarities.find(r=>r.id===item.rarity).name}</td><td>${fmt(all[i].cards)}</td><td>${fmt(all[i].gold)}</td><td>${fmt(all[i].xp)}</td><td>${all[i].missing?'ناقص؛ هزینهٔ خالی دارد':'کامل'}</td></tr>`).join('')}</table></div><p class="stat">${fmt(all.reduce((s,v)=>s+v.gold,0))} سکه برای ارتقای مجموعه${all.some(v=>v.missing)?'؛ جمع ناقص':''}</p></section>`;}
function rarityDesign(){const settings=d.rarityDesign;return `<h2>تنظیمات کمیابی‌ها؛ هر چهار کمیابی</h2><p>هر آیتم از تنظیمات کمیابی خودش استفاده می‌کند؛ اتاق، میز، فرش، گلدان و چراغ تابع معمولی‌اند.</p><div class="note">محور لول ۱۵ خانه دارد: اندیس ۰ تا ۱۴. در سند فعلی، نمایش بازیکن ۱ تا ۱۵ است؛ اندیس = لول نمایشی − ۱. اولین دریافت در اندیسِ Start_level − ۱ است؛ برای معمولی اندیس صفر، کمیاب اندیس ۲، حماسی اندیس ۵ و لجندری اندیس ۸. ردیف‌های بعد، هزینهٔ رسیدن به سطح متناظرند. Count تعداد نسخهٔ کارت در هر ردیف است؛ تعداد خانه‌های منحنی ۱۵ است.</div><section><h3>نرخ تبدیل</h3>${field(settings.coinsPerCash,['rarityDesign','coinsPerCash'],'سکه معادل یک اسکناس')}<p>CoinCost با ضریب ۱٫۵ از تصویر وارد شده؛ GemCost همواره CoinCost ÷ نرخ تبدیل است و مستقل ویرایش نمی‌شود. مقدار اسکناس اعشاری برای قیمت هر کارت حفظ می‌شود؛ سیاست گرد کردن مبلغ خرید نهایی هنوز تعریف نشده است. بسته‌های سکه نیز از همین نرخ محاسبه می‌شوند.</p></section>${settings.rarities.map((r,i)=>`<section><h2>${esc(d.rarities.find(v=>v.id===r.id).name)} · ${r.configured?'تنظیم‌شده':'در انتظار تنظیم'}</h2><div class="grid"><div><label>Start_level · لول شروع نمایشی</label><strong>${fmt(r.startLevel)}</strong></div>${field(r.CoinCost,['rarityDesign','rarities',i,'CoinCost'],'CoinCost · سکه برای هر کارت')}<div><label>GemCost · اسکناس برای هر کارت</label><strong>${r.CoinCost===null?'تعیین‌نشده':precise(r.CoinCost/settings.coinsPerCash)}</strong></div></div>${r.configured?`<p>Coin از تصویر ×۱٫۵؛ گرد به نزدیک‌ترین سکهٔ صحیح. Count و XP ضریب نمی‌خورند. اندیس‌های ۱۵ تا ۱۷ تصویر وارد نشده‌اند. اعداد زیر نهایی و قابل ویرایش‌اند؛ دوباره در ۱٫۵ ضرب نمی‌شوند.</p><div class="scroll"><table><tr><th>اندیس</th><th>لول نمایشی</th><th>Count · کارت</th><th>Coin · سکه</th><th>Xp</th></tr>${r.curve.map((p,j)=>`<tr><td>${fmt(p.index)}</td><td>${fmt(p.index+1)}${j===r.startLevel-1?' · دریافت اولیه':j<r.startLevel-1?' · قبل از شروع':''}</td>${['count','coin','xp'].map(k=>`<td>${field(p[k],['rarityDesign','rarities',i,'curve',j,k],k)}</td>`).join('')}</tr>`).join('')}</table></div>`:'<p>اعداد این کمیابی هنوز از تصاویر اعمال نشده‌اند؛ محاسبات فعلی آن از جدول قبلی استفاده می‌کند.</p>'}<details><summary>پارامترهای دونیت؛ فعلاً خالی</summary><div class="grid">${['DonateValue','DonateXp','DonateCoin'].map(k=>field(r.donation[k],['rarityDesign','rarities',i,'donation',k],k)).join('')}</div><div class="scroll"><table><tr><th>از لول حساب</th><th>DonateRequestCount</th><th>MaxUserDonate</th></tr>${r.donation.byAccountLevel.map((p,j)=>`<tr><td>${fmt(p.accountLevel)}</td>${['DonateRequestCount','MaxUserDonate'].map(k=>`<td>${field(p[k],['rarityDesign','rarities',i,'donation','byAccountLevel',j,k],k)}</td>`).join('')}</tr>`).join('')}</table></div><p>خالی یعنی تعیین‌نشده؛ صفر نیست و پاداش یا قابلیت دونیت را فعال نمی‌کند. DonateCoin هم تا تعیین مقدار خالی می‌ماند.</p></details></section>`).join('')}`;}
function levels(){return `<section><h2>جدول جدید هر چهار کمیابی</h2><p>هزینه و XP هر چهار کمیابی از تنظیمات کمیابی خوانده می‌شود و در جمع هزینه و گزارش اقتصاد اعمال شده است.</p><button onclick="tab='rarityDesign';render()">ویرایش Count، Coin و XP هر چهار کمیابی</button></section>`+(d.rarityDesign.rarities.every(r=>r.configured)?rarityTotalsView():legacyLevels());}
