const fs=require('fs'),vm=require('vm');
const path=require('path');const dir=__dirname;
const original=fs.readFileSync(path.join(dir,'GameDesign-original.html'),'utf8');
const block=original.slice(original.indexOf('const defaultData='),original.indexOf('let data=load()'));
const base=vm.runInNewContext(block+';({design:defaultData,economy:currentEconomy})',{}, {timeout:1000});
const cycle=JSON.parse(fs.readFileSync(path.join(dir,'cycle-reference.json')));
const wiki='https://clashroyale.fandom.com/zh/wiki/%E5%AE%9D%E7%AE%B1?variant=zh-hant';
const upgrade='https://supercell.com/en/games/clashroyale/blog/news/coming-in-the-next-update/';
const sources=[
['صندوق‌ها و چرخهٔ کلاسیک؛ نسخهٔ تاریخی ویکی',wiki],
['معمولی؛ لول شروع ۱','https://clashroyale.fandom.com/wiki/Category:Common_Cards'],
['کمیاب؛ لول شروع ۳','https://clashroyale.fandom.com/wiki/Category:Rare_Cards'],
['حماسی؛ لول شروع ۶','https://clashroyale.fandom.com/wiki/Category:Epic_Cards'],
['لجندری؛ لول شروع ۹','https://clashroyale.fandom.com/wiki/Category:Legendary_Cards'],
['چمپیون؛ پنجمین کمیابی، شروع ۱۱','https://clashroyale.fandom.com/wiki/Category:Champion_Cards'],
['آرنا و مسیر جام','https://clashroyale.fandom.com/wiki/Arenas'],
['جدول قدیم و جدید ارتقا؛ ۱۰ نوامبر ۲۰۲۵',upgrade],
['لول ۱۵ کلاسیک؛ ۱۲ ژوئن ۲۰۲۳','https://supercell.com/en/games/clashroyale/blog/news/how-to-get-elite-levels-level-15-2/'],
['حذف صف و تایمر؛ ۳۱ مارس ۲۰۲۵','https://supercell.com/en/games/clashroyale/blog/release-notes/april-update/']
];
const findings=[
['نسخهٔ مرجع','فایل، چرخهٔ قدیمی و جدول ارتقای جدید را کنار هم دارد.','با تأیید شما: صندوق کلاسیک + چهار کمیابی + سقف ۱۵ + کارت و سکه. این ترکیب اقتباس حکم است و در یک نسخهٔ واحد کلش وجود نداشته است.','تأییدشده',9],
['کمیابی و شروع','سه کمیابی، همگی از لول ۱.','چهار کمیابی با شروع ۱، ۳، ۶، ۹. چمپیونِ کلش از ۱۱ شروع می‌کند و از دامنهٔ حکم حذف شده است.','اصلاح‌شده',4],
['سقف و تعداد ظاهر','تغییر maxLevel جدول ارتقا را بلند یا کوتاه نمی‌کرد.','سقف عمومی و سقف مستقل هر آیتم داریم. با سقف ۱۵، تعداد ارتقاهای چهار کمیابی ۱۴، ۱۲، ۹ و ۶ است؛ تعداد حالت‌های ظاهری با احتساب شروع یک عدد بیشتر است.','اصلاح‌شده',4],
['جدول ارتقا','ریر در لول ۱۱ برابر ۳۰۰ و در ۱۲ برابر ۴۰۰؛ اعداد دورهٔ جدید، نه جدول کلاسیک.','پیش‌فرض کارت‌ها از جدول New Card Requirements نوامبر ۲۰۲۵ تا ۱۵ گرفته شده؛ سکه‌های قبلی حکم تا ۱۲ حفظ شده‌اند. سکهٔ ۱۳ تا ۱۵ از جدول جدید مرجع است و نیازمند بالانس حکم. لول ۱۵ Elite با انتخاب شما حذف شد.','اقتباس آگاهانه',7],
['چرخهٔ پایه','۱۸۰/۵۲/۴/۴ درست؛ جایگاه‌های صندوق خاص ساختگی بود.','۲۴۰ خانه از جدول تاریخی ویکی بازسازی شد. با هر ویرایش، وضعیت «سفارشی» نمایش داده می‌شود. چرخهٔ ثابت برای همهٔ حساب‌ها ساده‌سازی حکم است؛ کلش تاریخی در لول‌های بالاتر چرخه‌های دیگری داشت.','اصلاح‌شده',0],
['صندوق‌های خاص','چرخهٔ خاص در طرح وجود ندارد.','Epic با ۱۲ ساعت، Legendary و Mega Lightning با ۲۴ ساعت در فهرست طراحی اضافه شده‌اند؛ فعال‌سازی و تعداد جایگاه‌ها تا تصمیم بعدی معلق است. مرجع تاریخی، چرخهٔ خاص ۵۰۰تایی و جایگزینی صندوق پایه دارد؛ این ۵۰۰ برد روزانه یا تضمین لجندری در هر ۵۰۰ کارت نیست.','نیازمند تصمیم',0],
['تایمر و اسکناس','cashPerMinutes=24 و کف قیمت برحسب سکهٔ صندوق.','طبق درخواست شما: ceil(دقایق باقی‌مانده / ۱۸۰). صفر دقیقه رایگان؛ هر زمان مثبت زیر سه ساعت یک اسکناس. زمان‌های پایه ۳، ۸، ۱۲، ۱۲ ساعت حفظ شده‌اند.','اصلاح‌شده',0],
['آزادسازی و مالکیت','فقط آیتم‌های بازشده با لول میز در قرعه‌کشی بودند.','مسیر جام، آیتم را واجد دریافت می‌کند؛ نخستین کارت مالکیت را باز می‌کند. این دو وضعیت جدا هستند. آستانه‌های جام هنوز تعیین نشده‌اند؛ لول میز قدیمی صرفاً در نسخهٔ اصلی نگهداری شده است.','تأییدشده',6],
['محتوا و احتمال','کارت‌ها ×۳ و سکه‌ها حدود ×۳۰؛ احتمال‌های ۱٪، ۵٪ و ۲۵٪ طراحی محلی هستند.','اعداد قدیمی نگهداری و به‌عنوان طرح حکم علامت‌گذاری شدند. احتمال لجندری نامشخص است، نه صفرِ تأییدشده. مدل «قطعی + یک شانس افزوده» مدل سادهٔ حکم است، نه الگوریتم دقیق کلش.','نیازمند بالانس',0],
['آرنا و پاداش','همهٔ صندوق‌ها محتوای ثابت داشتند؛ همه‌چیز با لول میز گره خورده بود.','در کلش آرنا روی محتوا/استخر کارت اثر دارد. برای حکم پیشنهاد: ثبت مرحلهٔ مسیر جام هنگام دریافت صندوق؛ پاداش هر مرحله در نسخهٔ بعد بالانس شود. تا آن زمان محتوای ثابت، ساده‌سازی اعلام‌شده است.','پیشنهاد',6],
['کارت مازاد','آیتم‌های فول از استخر حذف می‌شدند؛ فقط وقتی هیچ آیتمی نبود سکه می‌داد.','این محافظت از تکرار، سرعت تکمیل مجموعهٔ ۸تایی را بالا می‌برد. انتخاب روش، نرخ تبدیل لجندری و رفتار استخر خالی باید مشخص شود. از گزارش زمان قطعی فول‌مکس حذف شد.','نیازمند تصمیم',8],
['اشتراک و آموزش','اشتراک: دریافت خودکار جایزه؛ آموزش: نقره‌ای فوری با دو کارت میز.','صف خودکار با دریافت خودکار پاداش یکی نیست. آموزش سفارشی حفظ شده، اما قانون قطعی کلش معرفی نمی‌شود. ویژگی اشتراک در قواعد قابل ویرایش است.','پیشنهاد',0],
['محاسبهٔ فول‌مکس','هزینهٔ هر آیتم یکسان، اعداد پرداخت نقدی ثابت، روزهای تکمیل فقط براساس سکه.','جمع هزینه اکنون از شروع کمیابی تا سقف هر آیتم محاسبه می‌شود. سکه و کارت جدا هستند؛ با هزینهٔ نامشخص، جمع «ناقص» می‌شود. برآورد روزانه فقط سناریوی سکه است، نه وعدهٔ فول‌مکس.','اصلاح‌شده',7],
['منبع اعداد اقتصاد','HTML اعداد پنج میز را قطعی معرفی می‌کند.','در یونیتی TablesConfigManager داده را از TablesData سرور می‌گیرد. اعداد فعلی سند حفظ شدند اما تأیید زنده نشده‌اند. ShopConfigSO نمایشی است.','بررسی کد',-1],
['اقتصاد و انگیزه','۸ آیتم تزئینی با تعداد زیاد کارت در هر صندوق.','کپی تعداد کارت از مجموعهٔ بزرگ کلش الزاماً زمان تکمیل مناسب نمی‌سازد. نسبت عرضه/تقاضا، تعداد آیتم هر کمیابی و ارزش بصری هر ارتقا باید آزمایش شود. تغییر ظاهر در حکم معادل افزایش قدرت کارت کلش نیست.','تحلیل طراحی',-1]
].map(([topic,before,after,status,source])=>({topic,before,after,status,source:source<0?null:source}));
const d=base.design;d.schemaVersion=1;d.economy=base.economy;d.meta.maxLevel=15;d.meta.notes='تأیید کاربر: صندوق کلاسیک، چهار کمیابی، سقف ۱۵، آزادسازی با جام، ارتقا فقط با کارت همان آیتم و سکه. اعداد بالانس و آیتم لجندری هنوز نهایی نیستند.';
d.rarities=[{id:'common',name:'معمولی',startLevel:1},{id:'rare',name:'کمیاب',startLevel:3},{id:'epic',name:'حماسی',startLevel:6},{id:'legendary',name:'لجندری',startLevel:9}];
d.items.forEach(x=>{x.level=d.rarities.find(r=>r.id===x.rarity).startLevel;x.maxLevel=15;x.unlockTrophies=x.unlockTableLevel===1?0:null;x.owned=x.unlockTableLevel===1;delete x.unlockTableLevel;});
const cards={common:[1,2,4,10,20,50,100,200,400,800,1000,1500,2500,3500,5500],rare:[null,null,1,2,4,10,20,50,100,200,300,400,550,750,1000],epic:[null,null,null,null,null,1,2,4,10,20,30,50,70,100,130],legendary:[null,null,null,null,null,null,null,null,1,2,4,6,9,12,14]};
d.levels=Array.from({length:14},(_,i)=>({level:i+2,gold:i<11?d.levels[i].gold:[40000,60000,90000][i-11],...Object.fromEntries(d.rarities.map(r=>[r.id,i+2<=r.startLevel?null:cards[r.id][i+1]]))}));
d.chests.forEach(x=>{x.legendary=0;x.legendaryChance=null;x.legendaryOnHit=1;x.reference='محتوای طرح قبلی حکم؛ ضریب‌ها و احتمال‌ها معادل کلش نیستند.';});
d.cycle=cycle;d.specialChests=[{id:'epic_special',name:'صندوق حماسی',hours:12,enabled:false,cards:null,slotsPer500:null},{id:'legendary_special',name:'صندوق لجندری',hours:24,enabled:false,cards:1,slotsPer500:null},{id:'mega_lightning',name:'مگا لایتنینگ',hours:24,enabled:false,cards:null,slotsPer500:null}];
d.rules.cashPerMinutes=180;d.rules.legendaryOverflowCoins=null;d.rules.unlockPolicy='مسیر جام؛ آستانه‌ها نیازمند تصمیم';d.rules.poolPolicy='پیشنهاد: شامل آیتم واجد دریافت ولی هنوز کشف‌نشده؛ رفتار مازاد نیازمند تصمیم';d.rules.premiumQueue='نیازمند تصمیم: شروع تایمر بعدی؛ دریافت خودکار جایزه جداگانه تعیین شود';d.rules.rewardSnapshot='پیشنهاد: مرحلهٔ جام هنگام دریافت صندوق ثابت شود';
d.research={date:'2026-10-16',scope:'بررسی فایل HTML و کد محلی یونیتی؛ بدون اجرای بازی یا خواندن سرور زنده',findings,sources:sources.map(([name,url])=>({name,url})),unity:[
{file:'Assets/_Scripts/Progress/ProgressManager.cs',detail:'XP و Trophy در ProfileFlexData/Progress؛ CurrentLevel از XP. XP لازم لول L = 50 × (L−1) × L. جام، XP و لول آیتم باید جدا بمانند.'},
{file:'Assets/_Scripts/Core/GameModeConfig.cs',detail:'entryCost, rewardAmount, entryType, rewardType, handsPerRound, xpReward, winTrophy, loseTrophyPenalty و تعداد بات‌های easy/medium/hard موجودند؛ فیلد سطح میز تزئینی اینجا نیست.'},
{file:'Assets/_Scripts/TablesConfig/TableConfigManager.cs',detail:'دادهٔ میز از Entity: TablesConfig / Manager و TablesData خوانده می‌شود؛ پیش‌فرض‌های کلاس اعداد زنده نیستند.'},
{file:'Assets/_Scripts/HokmGameSession/HokmGameSession.Rounds.cs',detail:'RequestMatchReward → Economy/Manager → ClaimMatchReward با ModeName، IsWinner، MyPoints. نقطهٔ اتصال پیشنهادی صندوق: تأیید برد سمت سرور با شناسهٔ یکتای مسابقه؛ ارسال چندباره نباید دو صندوق بدهد.'},
{file:'Assets/_Scripts/GoldenPath/GoldenPathManager.cs',detail:'MAX_LEVEL=30، WINS_PER_LEVEL=2، پیشروی با HandsWon؛ این تعداد دست برنده است و با تعداد بازی یکی نیست.'},
{file:'Assets/_Scripts/Client/DailyRewardManager.cs',detail:'آرایهٔ پاداش ۷روزهٔ پیش‌فرض با HTML یکسان است؛ پیکربندی می‌تواند از سرور به‌روز شود.'},
{file:'Assets/_Scripts/Shop/ShopConfigSO.cs',detail:'productId و دادهٔ نمایشی محصول؛ اثباتی برای قیمت واقعی فروشگاه نیست.'},
{file:'Assets/_Scripts/Chest/UIDotParticles.cs',detail:'در جستجوی Chest/Gacha/Rarity در اسکریپت‌های اصلی سیستم کامل اقتصاد گاچا پیدا نشد؛ افکت و انیمیشن صندوق به‌تنهایی سیستم پاداش نیست.'}
]};
d.decisions=[{subject:'کدام آیتم لجندری شود؟',status:'باز',note:'ترکیب فعلی ۴ معمولی، ۳ کمیاب، ۱ حماسی است. افزودن یا تغییر کمیابی در تب آیتم‌ها؛ بدون انتخاب شما آیتم جدید اختراع نشده است.'},{subject:'آستانه‌های مسیر جام',status:'باز',note:'برای آیتم‌های دیرتر مقدار خالی است؛ مقدار خالی یعنی تعیین‌نشده، نه رایگان.'},{subject:'پاداش صندوق و احتمال لجندری',status:'باز',note:'ضرایب قبلی نگهداری شدند؛ برای ۸ آیتم نیازمند آزمایش نرخ تکمیل‌اند.'},{subject:'صندوق خاص و مازاد',status:'باز',note:'فعال‌سازی چرخهٔ خاص، شرط شروع، جایگاه و تضمین‌ها، نرخ مازاد و استخر خالی تعیین شود.'}];
d.uiVersion=2;
d.itemCatalogVersion=2;
const catalog=[
 [2,'اتاق','common','⌂'],[1,'میز','common','♠'],[3,'فرش','common','▦'],
 [4,'گلدان','common','♧'],[9,'سنتور','rare','♫'],[8,'مجسمه شیر','epic','♞'],
 [10,'مجسمه سیمرغ','legendary','✦'],[7,'صندوقچه','rare','▣'],[5,'چراغ','common','☼'],[6,'مبل','rare','▰']
];
d.items=catalog.map(([id,name,rarity,icon])=>{const old=d.items.find(x=>x.id===id),start=d.rarities.find(r=>r.id===rarity).startLevel;return {...old,id,name,rarity,icon,level:Math.max(start,old?.level??start),maxLevel:15,cards:old?.cards??0,unlockTrophies:old?.unlockTrophies??null,owned:old?.owned??false};});
d.meta.notes='تأیید کاربر: ۱۰ آیتم، چهار کمیابی، سقف ۱۵، آزادسازی با جام، صندوق کلاسیک و ارتقا با کارت و سکه. اتاق، میز، فرش، گلدان و چراغ معمولی؛ سنتور، صندوقچه و مبل کمیاب؛ مجسمه شیر حماسی؛ مجسمه سیمرغ لجندری. آستانه‌های جام و بالانس پاداش هنوز نهایی نیستند.';
d.decisions[0]={subject:'دسته‌بندی ده آیتم',status:'اعمال‌شده',note:'۵ معمولی، ۳ کمیاب، ۱ حماسی، ۱ لجندری. مجسمه سیمرغ لجندری است؛ شروع لول ۹. دسته‌بندی از صفحهٔ آیتم‌ها قابل تغییر است.'};
d.decisions[2].note='احتمال و تعداد کارت صندوق‌ها باید برای مجموعهٔ ده‌تایی، از جمله مجسمه سیمرغ، بالانس شود.';
['چوبی','نقره‌ای','طلایی','جادویی'].forEach((name,i)=>d.chests[i].name='صندوق '+name);
d.shopChests=['غول‌آسا','افسانه‌ای','شاهانه'].map((name,i)=>({id:['shop_giant','shop_legendary','shop_royal'][i],name:'صندوق '+name,cashCost:null,hours:null,gold:null,common:null,rare:null,epic:null,legendary:null,rareChance:null,rareOnHit:null,epicChance:null,epicOnHit:null,legendaryChance:null,legendaryOnHit:null,reference:'صندوق فروشگاهی تأییدشده توسط طراح؛ محتوا، قیمت و زمان هنوز تعیین نشده‌اند.'}));
d.research.findings.push({topic:'نام صندوق‌های حکم',before:'نام‌های مرجع کلش در رابط نمایش داده می‌شد.',after:'چهار ردهٔ چرخه به ترتیب چوبی، نقره‌ای، طلایی، جادویی نام‌گذاری شدند؛ جایگاه، محتوا و زمان قبلی حفظ شده‌اند. سه صندوق فروشگاهی مستقل غول‌آسا، افسانه‌ای و شاهانه اضافه شدند؛ با صندوق‌های خاص مرجع یکی نیستند.',status:'تأیید کاربر',source:null});
require('./balance-config.cjs')(d);
require('./rarity-config.cjs')(d);
require('./progression-config.cjs')(d);
// This workshop revision is preview-only. The server setup still consumes the previous design-default.json.
require('./hand-progression.js')(d);
let html=fs.readFileSync(path.join(dir,'editor.template.html'),'utf8');
html=html.replace('__UI_CSS__',['ui.css','layout.css'].map(f=>fs.readFileSync(path.join(dir,f),'utf8')).join('\n')).replace('__UI_JS__',['hand-progression.js','ui.js','balance-core.js','balance-ui.js','curves-ui.js','rarity-ui.js','account-progression.js','progression-simulator.js','layout-ui.js'].map(f=>fs.readFileSync(path.join(dir,f),'utf8')).join('\n')).replace('__FONT__',fs.readFileSync(path.join(dir,'Vazir.ttf')).toString('base64')).replace('__DATA__',JSON.stringify(d).replace(/</g,'\\u003c')).replace('__REFERENCE__',JSON.stringify(cycle));
fs.writeFileSync(path.join(dir,'GameDesign-gacha.html'),html);
console.log('Built standalone HTML');

