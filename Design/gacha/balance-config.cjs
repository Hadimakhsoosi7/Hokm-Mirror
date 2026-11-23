module.exports=function configure(d){
 d.balanceVersion=6;
 d.balance={
  model:'ضرایب تاریخی v1.5.0 (۲۰۱۶)، تعداد کارت و استخر حکم',
  selection:'تعداد آیتم متفاوت و سپس آیتم‌های واجد شرایط هر کمیابی انتخاب می‌شوند. رول کسری کمیابی‌ها مستقل است.',
  overflowPolicy:'کارت اضافه پس از سقف ذخیره می‌شود و آیتم مکس‌شده در استخر می‌ماند.',
  rewardPolicy:'ردیف پاداش و استخر کارت بر اساس لول حساب هنگام دریافت یا خرید تعیین می‌شوند. صندوق اسکناس پاداش نمی‌دهد.'
 };
 const factors=[[12,500,10000],[10,285,5700],[10,500,10000],[5,30,600]];
 d.chests.forEach((c,i)=>Object.assign(c,{rareFactor:factors[i][0],epicFactor:factors[i][1],legendaryFactor:factors[i][2],pureLegendary:false,unlockAccountLevel:3,reference:['Silver','Gold','Giant','Magical'][i]+'؛ ضرایب v1.5.0. تعداد کارت و سکه مخصوص حکم.'}));
 d.shopChests.forEach((c,i)=>Object.assign(c,{hours:0,rareFactor:[10,5,5][i],epicFactor:[500,30,30][i],legendaryFactor:[10000,600,600][i],pureLegendary:false,unlockAccountLevel:3}));
 // Remove obsolete independent additive probabilities from the canonical schema.
 for(const c of [...d.chests,...d.shopChests])for(const k of ['gold','common','rare','epic','legendary','rareChance','rareOnHit','epicChance','epicOnHit','legendaryChance','legendaryOnHit'])delete c[k];
 const costs=[100,200,400,800,1200,2000,3000,5000,8000,12000,18000,26000,36000,50000];
 d.levels.forEach((r,i)=>r.gold=costs[i]??null);
 for(const k of ['common','rare','epic','legendary'])d.rules[k+'OverflowCoins']=0;
 d.decisions=[{subject:'دسته‌بندی ده آیتم',status:'تأیید کاربر',note:'۵/۳/۱/۱؛ سیمرغ لجندری؛ اتاق، میز و فرش معمولی.'},{subject:'احتمال صندوق',status:'اعمال در سند',note:'مدل تعداد ثابت؛ ضرایب v1.5.0؛ احتمال لجندری تابع تعداد کارت و نسبت لجندری به معمولی. مدل انتخاب بسته مخصوص حکم.'},{subject:'لول حساب',status:'اعمال در سند',note:'لول حساب، اتاق، استخر و ردیف پاداش صندوق را تعیین می‌کند. هر سه صندوق فروشگاه از لول ۳ باز می‌شوند.'},{subject:'اقتصاد',status:'نسخهٔ اول بالانس؛ نیازمند دادهٔ بازی',note:'سکهٔ صندوق کاهش یافت؛ منحنی ارتقا یکدست شد؛ مازاد ذخیره می‌شود.'},{subject:'چرخهٔ خاص',status:'غیرفعال در نسخهٔ اول',note:'چرخهٔ خاص ۵۰۰تایی به این نسخه اضافه نمی‌شود؛ چهار صندوق پایه و سه صندوق خرید کافی‌اند.'}];
 const updates={
 'جدول ارتقا':'تعداد کارت‌ها از جدول نوامبر ۲۰۲۵؛ سکهٔ هدف ۲ تا ۱۵ با منحنی مستقل حکم بازتنظیم شده است. این سیستم، Elite کلاسیک نیست.',
 'آزادسازی و مالکیت':'نسخهٔ پایهٔ هر آیتم در لول حساب لازم اهدا می‌شود. هر چهار کمیابی از لول ۳ در استخر حاضرند.',
 'محتوا و احتمال':'تعداد کل ثابت؛ رول کسری به جای معمولی. ضرایب تاریخی ۲۰۱۶ و استخر واجد دریافت حکم. همهٔ درصدها محاسبه می‌شوند.',
 'صندوق‌های خاص':'در نسخهٔ اول غیرفعال.',
  'نام صندوق‌های حکم':'خرید هر سه صندوق از لول حساب ۳ ممکن است. شاهانه یک لجندری تضمینی دارد.',
  'آرنا و پاداش':'ردیف پاداش و استخر کارت با لول حساب هنگام کسب یا خرید تثبیت می‌شوند.',
  'کارت مازاد':'آیتم مکس‌شده در استخر می‌ماند؛ کارت اضافه ذخیره می‌شود و تبدیل خودکار به سکه ندارد.'};
 d.research.findings.forEach(f=>{if(updates[f.topic]){f.after=updates[f.topic];f.status='اعمال در سند';}});
 d.research.sources.push(
 {name:'ضرایب تاریخی و فرمول لجندری؛ تحلیل دست‌اول دادهٔ v1.5.0 (۲۰۱۶)',url:'https://www.reddit.com/r/ClashRoyale/comments/559h6c/strategy_the_math_of_clash_royale_v150/'},
 {name:'ویکی؛ فرمول احتمال لجندری و ضرایب تاریخی (وبلاگ کاربری)',url:'https://clashroyale.fandom.com/wiki/User_blog:Alpha654/Legendary_Cards:_What_are_the_Odds%3F'},
 {name:'Pixel Crux؛ کارت قطعی + شانس کسری، جایگزین معمولی',url:'https://pixelcrux.com/Clash_Royale/Card_Chance/Calculator'},
 {name:'سوپرسل؛ مسیر جام و دروازهٔ آرنا، آوریل ۲۰۱۹',url:'https://supercell.com/en/games/clashroyale/blog/release-notes/new-update-feature-enter-the-trophy-road/'});
 require('./chest-curves.cjs')(d);
};
