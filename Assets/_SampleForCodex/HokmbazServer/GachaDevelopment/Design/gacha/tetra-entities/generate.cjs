const fs=require('fs'),path=require('path'),crypto=require('crypto'),assert=require('assert');
const input=process.argv[2];if(!input)throw Error('Input JSON required');
const raw=fs.readFileSync(input),d=JSON.parse(raw),out=__dirname,entities=[];
const hash=crypto.createHash('sha256').update(raw).digest('hex');
const title=s=>s[0].toUpperCase()+s.slice(1);
const itemNames={1:'Table',2:'Room',3:'Carpet',4:'Vase',5:'Lamp',6:'Sofa',7:'DecorativeChest',8:'Lion',9:'Santur',10:'Simorgh'};
const chestNames={silver:'Wooden',gold:'Silver',giant:'Golden',magical:'Magical',shop_giant:'ShopGiant',shop_legendary:'ShopLegendary',shop_royal:'ShopRoyal'};
const explanations=new Map();
function entity(group,name,description){const e={name,group,Private:false,SubEntity:false,properties:[]};entities.push(e);explanations.set(e,description);return e;}
function p(e,name,type,value){assert(!e.properties.some(p=>p.name===name));e.properties.push({name,type,data:value===null?'':typeof value==='string'?value:typeof value==='boolean'?String(value):String(value)});}
function curve(rows,x,y){return rows.flatMap(r=>[r[x],r[y]]).join(',')+',';}
function localized(e,s){p(e,'Title','LString',JSON.stringify({Fa:s}));}
assert.equal(d.items.length,10);assert.equal(d.rarityDesign.rarities.length,4);assert.equal(d.cycle.length,240);
for(const r of d.rarityDesign.rarities){
 assert.equal(r.curve.length,15);assert.deepEqual(r.curve.map(x=>x.index),Array.from({length:15},(_,i)=>i));
 assert(Math.abs(r.GemCost-r.CoinCost/d.rarityDesign.coinsPerCash)<1e-9);
 const e=entity('GachaRarity',title(r.id),'منبع مشترک ارتقا؛ محور منحنی اندیس لول مقصد است: لول نمایشی منهای یک. ردیف شروع هزینهٔ بازشدن با اولین کارت است، نه ارتقا.');
 p(e,'DesignId','String',r.id);p(e,'Start_level','Int',r.startLevel);p(e,'MaxLevel','Int',d.meta.maxLevel);
 for(const [key,col] of [['Count','count'],['Coin','coin'],['Xp','xp']])p(e,key,'Curve',curve(r.curve,'index',col));
 p(e,'CoinCost','Int',r.CoinCost);p(e,'GemCost','Float',r.GemCost);p(e,'DonationEnabled','Bool',false);
 for(const key of ['DonateRequestCount','MaxUserDonate'])p(e,key,'Curve',null);
 for(const key of ['DonateValue','DonateXp','DonateCoin'])p(e,key,'Int',null);
}
for(const i of d.items){
 assert(itemNames[i.id]);const e=entity('GachaItem',itemNames[i.id],'تعریف آیتم؛ level/cards/owned فایل طراحی وضعیت پیش‌نمایش‌اند و به موجودی بازیکن تبدیل نشده‌اند. آیتم‌های جام صفر در شروع حساب اهدا می‌شوند.');
 localized(e,i.name);p(e,'ItemId','Int',i.id);p(e,'Type','Entity','GachaRarity>'+title(i.rarity));p(e,'UnlockTrophies','Int',i.unlockTrophies);p(e,'MaxLevel','Int',i.maxLevel);p(e,'InitialOwned','Bool',i.unlockTrophies===0);
}
for(const c of [...d.chests,...d.shopChests]){
 assert(chestNames[c.id]);assert.deepEqual(c.rewardRows.map(r=>r.trophies),Array.from({length:11},(_,i)=>i*1000));
 const e=entity('GachaChest',chestNames[c.id],'محور منحنی جام است. مصرف‌کننده باید جام را به پلهٔ هزارجامی پایین گرد کند. Guaranteedها حداقل‌اند؛ فاکتورها جدا در الگوریتم اعمال می‌شوند.');
 localized(e,c.name);p(e,'DesignId','String',c.id);p(e,'UnlockTrophies','Int',c.unlockTrophies);p(e,'UnlockMinutes','Int',c.hours*60);p(e,'UsesSlot','Bool',!c.id.startsWith('shop_'));p(e,'PureLegendary','Bool',c.pureLegendary);
 for(const [key,col] of [['totalCards','totalCards'],['minCoin','minCoin'],['maxCoin','maxCoin'],['GuaranteedRareCards','rareCards'],['GuaranteedEpicCards','epicCards'],['GuaranteedLegendaryCards','legendaryCards'],['newCharacters','newCharacters'],['minDiffCards','minDiffCards'],['maxDiffCards','maxDiffCards']])p(e,key,'Curve',curve(c.rewardRows,'trophies',col));
 for(const k of ['rareFactor','epicFactor','legendaryFactor'])p(e,k,'Float',c[k]);
 for(const r of c.rewardRows){assert(r.minCoin<=r.maxCoin);assert(r.totalCards>0);assert(!('minGem'in r));}
 if(c.id.startsWith('shop_')){const s=entity('GachaShop',chestNames[c.id],'پیشنهاد خرید؛ بدون پیشروی چرخه و بدون اشغال جایگاه. قیمت فقط اینجا تعریف شده است.');localized(s,c.name);p(s,'Chest','Entity','GachaChest>'+chestNames[c.id]);p(s,'GemCost','Int',c.cashCost);p(s,'UnlockTrophies','Int',c.unlockTrophies);}
}
const cy=entity('GachaCycle','Main','یک چرخهٔ قطعی ۲۴۰تایی؛ ترتیب کامل فایل طراحی، با اندیس داخلی صفر. Cycle1/Cycle2 بازی مرجع وارد نشده‌اند.');
p(cy,'CycleCount','Int',d.cycle.length);p(cy,'IndexBase','Int',0);p(cy,'Sequence','ArrayEntity',d.cycle.map(id=>'GachaChest>'+chestNames[id]).join(','));
for(const c of d.chests)p(cy,'Count_'+chestNames[c.id],'Int',d.cycle.filter(id=>id===c.id).length);
for(let t=0;t<=10000;t+=1000){const e=entity('GachaRoad','T'+String(t).padStart(5,'0'),'پاداش یک‌بار برای حساب بر اساس بالاترین جام. کارت آغازین آیتم را باز می‌کند و کارت اضافهٔ ارتقا نیست. مراحل بدون آیتم صرفاً پلهٔ پاداش صندوق‌اند.');const items=d.items.filter(i=>i.unlockTrophies===t);p(e,'Trophies','Int',t);p(e,'UnlockItems','ArrayEntity',items.map(i=>'GachaItem>'+itemNames[i.id]).join(','));p(e,'FirstCardPerItem','Int',items.length?1:0);p(e,'Coin','Int',items.reduce((s,i)=>s+(d.balance.roadCoins.find(r=>r.itemId===i.id)?.coins??0),0));p(e,'IsTrophyFloor','Bool',items.length>0);p(e,'ClaimOnce','Bool',true);}
const mo=entity('GachaMonthly','LegendaryBonus','فقط جایزهٔ افزودهٔ مسیر ماهانه؛ پاداش‌ها و منطق فعلی GoldenPath تغییر نکرده‌اند. اتصال به فصل معتبر سرور لازم است.');
p(mo,'Item','Entity','GachaItem>Simorgh');p(mo,'UnlockTrophies','Int',d.balance.monthlyLegendaryUnlock);p(mo,'Copies','Int',d.balance.monthlyLegendaryCopies);p(mo,'RequiredStep','Int',30);p(mo,'SeasonDays','Int',30);p(mo,'OncePerSeason','Bool',true);
const cfg=entity('GachaConfig','Main','قرارداد تنظیمات نسخهٔ ۱؛ این Entityها خودشان RPC یا سیستم جایزه را اجرا نمی‌کنند.');
for(const [k,v] of Object.entries({SchemaVersion:1,MaxLevel:d.meta.maxLevel,ChestSlots:d.meta.chestSlots,TrophyMin:0,TrophyMax:10000,TrophyStep:1000,CoinsPerCash:d.rarityDesign.coinsPerCash,SpeedupMinutesPerCash:d.rules.cashPerMinutes,FirstChestTableCards:d.rules.firstChestTableCards}))p(cfg,k,'Int',v);
p(cfg,'Cycle','Entity','GachaCycle>Main');p(cfg,'MonthlyBonus','Entity','GachaMonthly>LegendaryBonus');p(cfg,'FirstChestInstant','Bool',d.rules.firstChestInstant);p(cfg,'DonationEnabled','Bool',false);p(cfg,'RuntimeImplemented','Bool',false);
for(const [k,v] of Object.entries({SourceSHA256:hash,RewardLookup:'FloorTrophyStep',UpgradeLookup:'TargetDisplayLevelMinusOne',CoinSampling:'UniformIntegerInclusive',RarityRoll:'FloorMeanPlusBernoulliFraction',Overflow:'KeepCards',RewardTrophySource:'CurrentAtEarn',PoolTrophySource:'HighestAtEarn',SnapshotPolicy:d.balance.snapshot,SelectionPolicy:d.balance.selection,RoadPolicy:d.balance.roadPolicy,MonthlyPolicy:d.balance.monthlyPolicy,PremiumQueue:d.rules.premiumQueue,FirstChestAllocation:'ReplaceWithinTotal: guarantee 2 Table copies within totalCards',DirectCardCashPurchase:'Pending: fractional prices require bundle policy'}))p(cfg,k,'String',v);
const addresses=new Set(entities.map(e=>e.group+'>'+e.name));assert.equal(addresses.size,entities.length);
for(const e of entities)for(const q of e.properties){if(['Entity','ArrayEntity'].includes(q.type)&&q.data)for(const ref of q.data.split(','))assert(addresses.has(ref),ref);if(q.type==='Curve'&&q.data){const a=q.data.split(',').filter(Boolean).map(Number);assert(a.every(Number.isFinite));assert.equal(a.length%2,0);for(let j=2;j<a.length;j+=2)assert(a[j]>a[j-2]);}}
// Validate worst-case rarity allocations for every eligible-pool stage, including trophy loss.
const B=require('../balance-core.js');let cases=0;for(const c of [...d.chests,...d.shopChests])for(let t=0;t<=10000;t+=1000)for(let h=t;h<=10000;h+=1000){const a=B.contents(d,c,t,h);if(!a.locked){assert(a.outcomes.every(o=>o.common>=0&&o.common+o.rare+o.epic+o.legendary===a.n));B.itemStats(a);cases++;}}
fs.writeFileSync(path.join(out,'entities.json'),JSON.stringify(entities,null,2));
fs.writeFileSync(path.join(out,'source-design.json'),raw);
const esc=s=>String(s).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
const intro='این بسته فقط تنظیمات گاچا را می‌سازد؛ کد اجرایی و اتصال اقتصاد هنوز نوشته نشده است. اعداد سکه عین rarityDesign هستند و دوباره در ۱٫۵ ضرب نشده‌اند. جدول قدیمی levels.gold استفاده نشده است. فیلدهای دونیت عمداً خالی و غیرفعال‌اند؛ خواندن مستقیم AsInt آن‌ها مجاز نیست. گروه‌های Gacha مستقل‌اند و موتور بازی مرجع آن‌ها را خودکار اجرا نمی‌کند.';
fs.writeFileSync(path.join(out,'Entity-guide.html'),`<!doctype html><html lang="fa" dir="rtl"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>راهنمای Entity گاچا</title><style>body{font:16px Tahoma;line-height:1.9;margin:auto;max-width:1100px;padding:20px;background:#f4f6fa;color:#182235}nav{display:flex;gap:8px;flex-wrap:wrap}a{color:#2453a8}section{background:white;padding:20px;margin:18px 0;border-radius:12px}table{width:100%;border-collapse:collapse;table-layout:fixed}td,th{border:1px solid #ccd4df;padding:8px;text-align:left;vertical-align:top;overflow-wrap:anywhere}td:last-child{white-space:pre-wrap}th:first-child{width:25%}th:nth-child(2){width:14%}h2{direction:ltr;text-align:right}button{padding:6px;cursor:pointer}@media(max-width:650px){table,tr,td,tbody{display:block}thead{display:none}td:before{content:attr(data-label);display:block;color:#68758a}section{padding:12px}}</style><h1>تنظیمات گاچای حکم‌باز — ${entities.length} Entity</h1><p>${intro}</p><p>هر مقدار را با دکمهٔ کپی بردار؛ نام و نوع فیلد باید دقیقاً مطابق جدول باشد. برای Curve از ارقام انگلیسی و نقطهٔ اعشار استفاده کن.</p><nav>${entities.map((e,i)=>`<a href="#e${i}">${esc(e.group+'>'+e.name)}</a>`).join(' | ')}</nav>${entities.map((e,i)=>`<section id="e${i}"><h2>${esc(e.group+' > '+e.name)}</h2><p>${esc(explanations.get(e))}</p><p>Private: false — SubEntity: false — Code: خالی</p><table dir="ltr"><thead><tr><th>Name</th><th>Type</th><th>Value</th></tr></thead><tbody>${e.properties.map(q=>`<tr><td data-label="Name">${esc(q.name)}</td><td data-label="Type">${esc(q.type)}</td><td data-label="Value"><span>${esc(q.data)}</span><button onclick="navigator.clipboard.writeText(this.previousElementSibling.textContent)">کپی</button>${q.data===''?' (خالی)':''}</td></tr>`).join('')}</tbody></table></section>`).join('')}</html>`);
fs.writeFileSync(path.join(out,'validation.json'),JSON.stringify({sourceSHA256:hash,entityCount:entities.length,probabilityCases:cases,groups:Object.fromEntries([...new Set(entities.map(e=>e.group))].map(g=>[g,entities.filter(e=>e.group===g).length])),referencesValid:true,curveAxesValid:true},null,2));
console.log(JSON.stringify({entities:entities.length,probabilityCases:cases,sourceSHA256:hash}));
