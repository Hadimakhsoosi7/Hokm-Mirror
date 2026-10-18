module.exports=function configure(d){
 d.balanceVersion=5;
 d.balance={previewTrophies:10000,monthlyLegendaryUnlock:10000,monthlyLegendaryCopies:2,
  model:'ضرایب تاریخی v1.5.0 (۲۰۱۶)، تعداد کارت و استخر حکم؛ نه درصد ثابت همهٔ نسخه‌های کلش',
  stages:Array.from({length:11},(_,i)=>({trophies:i*1000,cardScale:.5+i*.05,goldScale:.5+i*.05})),
  selection:'در هر صندوق یک بسته برای هر کمیابی؛ آیتم بسته یکنواخت از واجدان دریافت انتخاب می‌شود. رول کسری کمیابی‌ها مستقل است. این دو قاعده، تصمیم حکم‌اند؛ جزئیات سرور کلش تأیید نشده‌اند.',
  roadPolicy:'بالاترین جام ثبت‌شده شرط پاداش و استخر است؛ هر آستانهٔ آیتم یک دروازهٔ دائمی دارد. باخت از آخرین دروازه پایین‌تر نمی‌رود. بازنشانی فصلی نداریم. هر جایزهٔ مسیر یک‌بار برای حساب؛ اولین کارت در آستانه اهدا می‌شود.',
  monthlyPolicy:'پس از ۵۰۰۰ جام، تکمیل پلهٔ ۳۰ مسیر رایگان ماهانه دو کارت سیمرغ افزوده می‌دهد؛ یک بار در هر فصل ۳۰روزه. شرط جام در زمان دریافت بررسی شود؛ تا پایان فصل قابل مطالبه، بدون ذخیره برای فصل بعد. کارت آغازینِ مسیر جام جداست.',
  overflowPolicy:'کارت اضافه پس از سقف ذخیره می‌شود؛ تبدیل خودکار به سکه یا ارز دیگر و حذف آیتم مکس‌شده از استخر نداریم.',
  snapshot:'تعداد کارت، سکه و استخر واجد دریافت هنگام کسب صندوق تثبیت می‌شوند؛ برای فروشگاه هنگام خرید. ارتقای جام بعدی، صندوق قبلی را تقویت نمی‌کند.',
  roadCoins:[{itemId:4,coins:200},{itemId:5,coins:300},{itemId:6,coins:500},{itemId:7,coins:750},{itemId:9,coins:1000},{itemId:8,coins:1500},{itemId:10,coins:2000}]
 };
 const gates={2:0,1:0,3:0,4:1000,5:2000,6:3000,7:4000,9:5000,8:7000,10:10000};
 d.items.forEach(i=>{i.unlockTrophies=gates[i.id];i.level=d.rarities.find(r=>r.id===i.rarity).startLevel;});
 const amounts=[27,87,696,261],gold=[400,1200,2000,1600],factors=[[12,500,10000],[10,285,5700],[10,500,10000],[5,30,600]];
 d.chests.forEach((c,i)=>Object.assign(c,{totalCards:amounts[i],gold:gold[i],rareFactor:factors[i][0],epicFactor:factors[i][1],legendaryFactor:factors[i][2],pureLegendary:false,unlockTrophies:0,reference:['Silver','Gold','Giant','Magical'][i]+'؛ ضرایب v1.5.0. تعداد کارت و سکه و مقیاس جام مخصوص حکم.'}));
 d.shopChests.forEach((c,i)=>Object.assign(c,{hours:0,cashCost:[30,80,120][i],gold:[2000,0,4000][i],totalCards:[696,1,1566][i],rareFactor:[10,1,5][i],epicFactor:[500,1,30][i],legendaryFactor:[10000,1,600][i],pureLegendary:i===1,unlockTrophies:[1000,5000,5000][i],reference:['معادل Giant؛ محتوای هم‌ردهٔ طلایی، بدون انتظار. قیمت مخصوص حکم.','معادل Legendary Chest: دقیقاً یک کارت لجندری، بدون سکه. قیمت و دروازه مخصوص حکم.','معادل Super Magical تاریخی؛ شش برابر کارت جادویی. شاهانه تضمین لجندری ندارد و King’s Chest انتخابی نیست. قیمت مخصوص حکم.'][i]}));
 d.shopChests.forEach((c,i)=>c.unlockTrophies=i===0?3000:10000);
 // Remove obsolete independent additive probabilities from the canonical schema.
 for(const c of [...d.chests,...d.shopChests])for(const k of ['common','rare','epic','legendary','rareChance','rareOnHit','epicChance','epicOnHit','legendaryChance','legendaryOnHit'])delete c[k];
 const costs=[100,200,400,800,1200,2000,3000,5000,8000,12000,18000,26000,36000,50000];
 d.levels.forEach((r,i)=>r.gold=costs[i]??null);
 for(const k of ['common','rare','epic','legendary'])d.rules[k+'OverflowCoins']=0;
 d.rules.unlockPolicy='مسیر جام؛ نخستین کارت هدیه در آستانه. لول میز تزئینی، XP و جام مستقل‌اند.';
 d.rules.poolPolicy='همهٔ واجدان دریافت، حتی کشف‌نشده‌ها و مکس‌شده‌ها؛ تعداد آیتم هر کمیابی از مسیر جام محاسبه می‌شود.';
 d.rules.rewardSnapshot=d.balance.snapshot;
 d.meta.notes='طرح قابل آزمایش حکم: ۵ معمولی، ۳ کمیاب، ۱ حماسی و ۱ لجندری؛ صندوق کلاسیک با ضرایب تاریخی ۲۰۱۶؛ تعداد کارت، سکه، مسیر جام و پاداش تضمینی مخصوص حکم. جدول کارت ارتقا نوامبر ۲۰۲۵ و سقف ۱۵ انتخاب شده است. این ترکیب، یک نسخهٔ عیناً موجود کلش نیست.';
 d.decisions=[{subject:'دسته‌بندی ده آیتم',status:'تأیید کاربر',note:'۵/۳/۱/۱؛ سیمرغ لجندری؛ اتاق، میز و فرش معمولی.'},{subject:'احتمال صندوق',status:'اعمال در سند',note:'مدل تعداد ثابت؛ ضرایب v1.5.0؛ احتمال لجندری تابع تعداد کارت و نسبت لجندری به معمولی. مدل انتخاب بسته مخصوص حکم.'},{subject:'مسیر جام',status:'تصمیم طراحی؛ قابل ویرایش',note:'آیتم‌های تازه از ۳۰۰ تا ۵۰۰۰ جام؛ اولین نسخه تضمینی. آستانه‌ها در تب آیتم‌ها و پاداش سکه در تب مسیر جام قابل ویرایش‌اند.'},{subject:'اقتصاد',status:'نسخهٔ اول بالانس؛ نیازمند دادهٔ بازی',note:'سکهٔ صندوق کاهش یافت؛ منحنی ارتقا یکدست شد؛ مازاد ذخیره می‌شود. دو لجندری در تکمیل مسیر رایگان ماهانه بعد از ۵۰۰۰ جام.'},{subject:'چرخهٔ خاص',status:'غیرفعال در نسخهٔ اول',note:'چرخهٔ خاص ۵۰۰تایی به این نسخه اضافه نمی‌شود؛ چهار صندوق پایه و سه صندوق خرید کافی‌اند.'}];
 const updates={
 'جدول ارتقا':'تعداد کارت‌ها از جدول نوامبر ۲۰۲۵؛ سکهٔ هدف ۲ تا ۱۵ با منحنی مستقل حکم بازتنظیم شده است. این سیستم، Elite کلاسیک نیست.',
 'آزادسازی و مالکیت':'آستانه‌های ۰ تا ۵۰۰۰ جام تعیین شد؛ اولین نسخه در آستانه اهدا می‌شود؛ افت جام دسترسی را پس نمی‌گیرد.',
 'محتوا و احتمال':'تعداد کل ثابت؛ رول کسری به جای معمولی. ضرایب تاریخی ۲۰۱۶ و استخر واجد دریافت حکم. همهٔ درصدها محاسبه می‌شوند.',
 'صندوق‌های خاص':'در نسخهٔ اول غیرفعال؛ فروشگاه و جایزهٔ ماهانه جدا هستند.',
  'نام صندوق‌های حکم':'چهار نام تأییدشده؛ غول‌آسا=Giant، افسانه‌ای=Legendary، شاهانه=Super Magical؛ سکه، تعداد کارت و قیمت مخصوص حکم.',
  'آرنا و پاداش':'برای هر صندوق جدول مستقل برحسب جام فعلی زمان کسب داریم؛ بازهٔ سکه و اسکناس، کل کارت، تضمین کمیابی و تنوع قابل ویرایش‌اند. استخر آیتم از بالاترین جام بازشده می‌آید.',
  'کارت مازاد':'آیتم مکس‌شده در استخر می‌ماند؛ کارت اضافه ذخیره می‌شود و تبدیل خودکار به سکه ندارد.'};
 d.research.findings.forEach(f=>{if(updates[f.topic]){f.after=updates[f.topic];f.status='اعمال در سند';}});
 d.research.sources.push(
 {name:'ضرایب تاریخی و فرمول لجندری؛ تحلیل دست‌اول دادهٔ v1.5.0 (۲۰۱۶)',url:'https://www.reddit.com/r/ClashRoyale/comments/559h6c/strategy_the_math_of_clash_royale_v150/'},
 {name:'ویکی؛ فرمول احتمال لجندری و ضرایب تاریخی (وبلاگ کاربری)',url:'https://clashroyale.fandom.com/wiki/User_blog:Alpha654/Legendary_Cards:_What_are_the_Odds%3F'},
 {name:'Pixel Crux؛ کارت قطعی + شانس کسری، جایگزین معمولی',url:'https://pixelcrux.com/Clash_Royale/Card_Chance/Calculator'},
 {name:'سوپرسل؛ مسیر جام و دروازهٔ آرنا، آوریل ۲۰۱۹',url:'https://supercell.com/en/games/clashroyale/blog/release-notes/new-update-feature-enter-the-trophy-road/'});
 require('./chest-curves.cjs')(d);
};
