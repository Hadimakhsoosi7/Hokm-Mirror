module.exports=function configureRarities(d){
 const count=[1,2,4,10,20,50,100,200,400,800,1000,2000,5000,8000,11000];
 const coin=[0,5,20,50,150,400,1000,2000,4000,8000,20000,50000,100000,160000,220000];
 const xp=[0,4,5,6,10,25,50,100,200,400,600,800,1600,2560,3520];
 d.rarityDesign={version:1,coinsPerCash:600,coinMultiplier:1.5,minIndex:0,maxIndex:14,rarities:d.rarities.map(r=>({id:r.id,configured:r.id==='common',startLevel:r.startLevel,CoinCost:r.id==='common'?15:null,
  curve:Array.from({length:15},(_,i)=>({index:i,count:r.id==='common'?count[i]:null,coin:r.id==='common'?Math.round(coin[i]*1.5):null,xp:r.id==='common'?xp[i]:null})),
  donation:{DonateValue:null,DonateXp:null,DonateCoin:null,byAccountLevel:Array.from({length:11},(_,i)=>({accountLevel:i+3,DonateRequestCount:null,MaxUserDonate:null}))}}))};
 d.rarityDesign.rarities.forEach(r=>r.GemCost=r.CoinCost===null?null:r.CoinCost/600);
 const rare=d.rarityDesign.rarities.find(r=>r.id==='rare');
 const rareCount=[0,0,1,2,4,10,20,50,100,200,400,800,1000,2000,5000];
 Object.assign(rare,{configured:true,CoinCost:150,GemCost:.25,curve:rareCount.map((n,i)=>({index:i,count:n,coin:i<3?0:Math.round(coin[i]*1.5),xp:i<3?0:xp[i]}))});
 const epic=d.rarityDesign.rarities.find(r=>r.id==='epic');
 const epicCount=[0,0,0,0,0,1,2,4,10,20,50,100,200,400,800];
 const epicCoin=[0,0,0,0,0,0,400,2000,4000,8000,20000,50000,100000,160000,220000];
 const epicXp=[0,0,0,0,0,0,25,100,200,400,600,800,1600,2560,3520];
 Object.assign(epic,{configured:true,CoinCost:1500,GemCost:2.5,curve:epicCount.map((n,i)=>({index:i,count:n,coin:Math.round(epicCoin[i]*1.5),xp:epicXp[i]}))});
 const legendary=d.rarityDesign.rarities.find(r=>r.id==='legendary');
 const legendaryCount=[0,0,0,0,0,0,0,0,1,2,4,10,20,50,100];
 const legendaryCoin=[0,0,0,0,0,0,0,0,0,5000,20000,50000,100000,160000,220000];
 const legendaryXp=[0,0,0,0,0,0,0,0,0,250,600,800,1600,2560,3520];
 Object.assign(legendary,{configured:true,CoinCost:60000,GemCost:100,curve:legendaryCount.map((n,i)=>({index:i,count:n,coin:Math.round(legendaryCoin[i]*1.5),xp:legendaryXp[i]}))});
 d.rarityDesign.version=4;
 d.levels.forEach(l=>l.common=count[l.level-1]??null);
 d.levels.forEach(l=>l.rare=rareCount[l.level-1]??null);
 d.levels.forEach(l=>l.epic=epicCount[l.level-1]??null);
 d.levels.forEach(l=>l.legendary=legendaryCount[l.level-1]??null);
 d.store.coinPacks.forEach(p=>p.coins=p.cashCost*600);
 d.decisions.push({subject:'تنظیمات معمولی و کمیاب از تصاویر سرور',status:'اعمال طبق درخواست کاربر',note:'اندیس ۰ تا ۱۴؛ Count و XP از تصویر، Coin با ضریب ۱٫۵ و گرد به نزدیک‌ترین صحیح. CoinCost معمولی ۱۵ و کمیاب ۱۵۰؛ GemCost به ترتیب ۰٫۰۲۵ و ۰٫۲۵. کمیاب از لول نمایشی ۳ شروع می‌شود؛ اندیس ۲ اولین دریافت است. دونیت خالی؛ حماسی و لجندری هنوز منتظر تنظیم‌اند.'});
 d.decisions.at(-1).note=d.decisions.at(-1).note.replace('حماسی و لجندری هنوز منتظر تنظیم‌اند.','چهار کمیابی اکنون تنظیم شده‌اند.');
 d.decisions.push({subject:'تنظیمات حماسی از تصاویر سرور',status:'اعمال طبق درخواست کاربر',note:'۱۵ ردیف اندیس ۰ تا ۱۴؛ شروع لول نمایشی ۶ و اندیس اولین دریافت ۵. Count و XP از تصویر؛ سکهٔ ارتقا ×۱٫۵. CoinCost=۱۵۰۰ و GemCost=۲٫۵ با نرخ ۶۰۰. تمام فیلدهای دونیت خالی و جدول آن ۱۱ پلهٔ لول حساب دارد.'});
 d.decisions.push({subject:'تنظیمات لجندری از تصاویر سرور',status:'اعمال طبق درخواست کاربر',note:'۱۵ ردیف اندیس ۰ تا ۱۴؛ شروع لول نمایشی ۹ و اندیس اولین دریافت ۸. Count و XP از تصویر؛ سکهٔ ارتقا ×۱٫۵. CoinCost=۶۰٬۰۰۰ و GemCost=۱۰۰ با نرخ ۶۰۰. تمام فیلدهای دونیت خالی و جدول آن ۱۱ پلهٔ لول حساب دارد.'});
 const finding=d.research.findings.find(f=>f.topic==='جدول ارتقا');if(finding)Object.assign(finding,{after:'جدول فعال چهار کمیابی از تصاویر ارسالی کاربر، با نگه‌داشتن اندیس صفر تا ۱۴؛ تعداد کارت و XP بدون ضریب، Coin و CoinCost با ضریب ۱٫۵. GemCost از نرخ ۶۰۰ سکه برای هر اسکناس محاسبه می‌شود. تنظیمات قبلی مبنای محاسبهٔ فعلی نیستند.',status:'اعمال طبق درخواست کاربر',source:null});
};
