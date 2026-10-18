// Screenshot column names describe the schema, not verified source-game semantics.
module.exports=function addCurves(d){
 const Balance=require('./balance-core.js');
 Object.assign(d.shopChests[1],{pureLegendary:false,totalCards:258,gold:2700,rareFactor:5,epicFactor:30,legendaryFactor:600});
 d.balance.previewHighestTrophies=d.balance.previewTrophies;
 for(const c of [...d.chests,...d.shopChests]){
  c.rewardRows=d.balance.stages.map(s=>{
   const a=Balance.contents(d,c,s.trophies),mid=a.gold;
    return {trophies:s.trophies,totalCards:a.n,minCoin:Math.floor(mid*.875),maxCoin:Math.ceil(mid*1.125),
    rareCards:a.fixed.rare,epicCards:a.fixed.epic,legendaryCards:a.fixed.legendary,newCharacters:0,minDiffCards:1,maxDiffCards:c.pureLegendary?1:5};
  });
  delete c.gold;delete c.totalCards;
 }
 const endpoints=[{cards:[4,19],min:[21,99],max:[24,114]},{cards:[8,38],min:[84,399],max:[96,456]},{cards:[20,94],min:[240,1128],max:[240,1128]},{cards:[70,329],min:[472,2220],max:[472,2220]},
 {cards:[81,129],min:[615,975],max:[615,975]},{cards:[162,258],min:[1650,2700],max:[1650,2700]},{cards:[240,360],min:[4350,6450],max:[4350,6450]}];
 const linear=(pair,t)=>Math.round(pair[0]+(pair[1]-pair[0])*t/10000);
 [...d.chests,...d.shopChests].forEach((c,i)=>{
  const e=endpoints[i];
  c.rewardRows.forEach(r=>{r.totalCards=linear(e.cards,r.trophies);r.minCoin=linear(e.min,r.trophies);r.maxCoin=linear(e.max,r.trophies);r.rareCards=0;r.epicCards=0;r.legendaryCards=0;});
  c.rewardRows.forEach(r=>{if(c.id==='shop_legendary')r.legendaryCards=1;const a=Balance.contents(d,c,r.trophies);r.rareCards=a.fixed.rare;r.epicCards=a.fixed.epic;r.legendaryCards=c.id==='shop_legendary'?1:a.fixed.legendary;});
 });
 d.shopChests.forEach((c,i)=>c.cashCost=[15,40,100][i]);
 d.shopChests[0].reference='صندوق غول‌آسا؛ ۸۱ تا ۱۲۹ کارت، ۶۱۵ تا ۹۷۵ سکه؛ قیمت ۱۵ اسکناس. اعداد تأییدشدهٔ کاربر.';
 d.shopChests[1].reference='صندوق افسانه‌ای چندکارتی؛ ۱۶۲ تا ۲۵۸ کارت، ۱۶۵۰ تا ۲۷۰۰ سکه؛ قیمت ۴۰ اسکناس. تضمین یک لجندری پس از دسترسی حفظ شده؛ سایر کمیابی‌ها با ضرایب جادویی محاسبه می‌شوند. این محتوا طراحی حکم است.';
 d.shopChests[2].reference='صندوق شاهانه؛ ۲۴۰ تا ۳۶۰ کارت، ۴۳۵۰ تا ۶۴۵۰ سکه؛ قیمت ۱۰۰ اسکناس. اعداد تأییدشدهٔ کاربر؛ تضمین لجندری ندارد.';
 d.balance.trophyGridVersion=1;
 d.balance.trophyMin=0;d.balance.trophyMax=10000;d.balance.trophyStep=1000;
 d.balance.monthlyPolicy='پس از آزادسازی سیمرغ در ۱۰٬۰۰۰ جام، تکمیل پلهٔ ۳۰ مسیر رایگان ماهانه دو کارت لجندری افزوده می‌دهد؛ یک بار در هر فصل ۳۰روزه. کارت آغازینِ مسیر جام جداست.';
 d.decisions.forEach(v=>{v.note=v.note.replaceAll('۵۰۰۰','۱۰٬۰۰۰').replace('۳۰۰ تا','۱۰۰۰ تا');});
 d.decisions.push({subject:'شبکهٔ جام و اعداد صندوق‌ها',status:'تأیید کاربر',note:'تمام جدول‌ها: صفر تا ۱۰٬۰۰۰ با گام ۱۰۰۰. مقدارهای چهار صندوق با فرمول خطی بین دو سر تعیین‌شدهٔ کاربر ساخته و به نزدیک‌ترین عدد صحیح گرد شدند. آستانهٔ آیتم‌ها هم روی همین شبکه تنظیم شد.'});
 d.research.findings.forEach(f=>f.after=f.after.replaceAll('۵۰۰۰','۱۰٬۰۰۰'));
 const naming=d.research.findings.find(f=>f.topic==='نام صندوق‌های حکم');if(naming)naming.after='چهار صندوق چرخه و سه صندوق فروشگاهی با نام‌های انتخابی کاربر. تعداد کارت، سکه و قیمت فروشگاهی طبق اعداد جدید کاربر است؛ افسانه‌ای یک صندوق چندکارتیِ حکم با تضمین یک لجندری است.';
 d.balance.rewardPolicy='صندوق‌ها اسکناس پاداش نمی‌دهند. سکه عدد صحیح یکنواخت بین حداقل و حداکثر است؛ چوبی و نقره‌ای بازهٔ تصادفی دارند، طلایی و جادویی و فروشگاهی‌ها در پیش‌فرض دو کران برابر دارند. جدول پاداش از جام فعلی هنگام کسب انتخاب می‌شود؛ پله‌ها هر ۱۰۰۰ جام از صفر تا ۱۰٬۰۰۰ و مقادیر میانی خطی و گرد‌شده‌اند.';
 d.balance.selection='تعداد آیتم متفاوت به‌صورت یکنواخت از بازهٔ ممکن انتخاب می‌شود؛ سپس از زیرمجموعه‌های معتبر به‌صورت یکنواخت انتخاب می‌کنیم. هر کمیابی با کارت مثبت حداقل یک آیتم دارد؛ نسخه‌ها بین آیتم‌های منتخب همان کمیابی تقسیم می‌شوند. تضمین آیتم جدید با تعداد واجدان دریافتِ کشف‌نشده محدود می‌شود. این قواعد طراحی حکم‌اند و از تصویر سرور قابل اثبات نیستند.';
 d.balance.snapshot='جام فعلی، بالاترین جامِ بازشده، ردیف پاداش و استخر واجد دریافت هنگام کسب صندوق تثبیت می‌شوند؛ در فروشگاه هنگام خرید. حداقل/حداکثر پاداش صندوق قدیمی با ویرایش تنظیمات یا افزایش جام عوض نمی‌شود. آیتم جدید نسبت به مالکیت هنگام بازکردن سنجیده شود؛ خروجی یک بار روی سرور ثبت شود.';
 d.rules.rewardSnapshot=d.balance.snapshot;
 d.decisions.push({subject:'پارامترهای هر صندوق مطابق تصویر',status:'اعمال در سند',note:'جدول مستقل برحسب جام برای totalCards، minCoin/maxCoin، rareCards/epicCards/legendaryCards، newCharacters، minDiffCards/maxDiffCards؛ ستون پاداش اسکناس حذف شد. زمان و قیمت خرید مستقل و قابل ویرایش‌اند.'});
};
