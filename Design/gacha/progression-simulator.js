const simulatorHandLimit=1000000000;
const simulatorMatchSizes=[1,3,5,7];
let simulatorHands=0;
const simulatorUpgrades=new Map();

function simulatorSnapshot() {
 const p=d.progression;
 const level=accountLevelFromHands(p,simulatorHands);
 const items=Balance.roomItemWeights(d).map(entry=>{
  const upgrades=Math.min(entry.steps,simulatorUpgrades.get(entry.item.id)??0);
  return {...entry,item:{...entry.item,level:entry.rarity.startLevel+upgrades}};
 });
 const {stage:room,itemPercent}=Balance.roomProgress(p,items,level);
 return {level,items,itemPercent,room};
}

function addSimulatorHands(value) {
 const hands=Number(value);
 if(!Number.isInteger(hands)||hands<1||hands>simulatorHandLimit-simulatorHands){
  message('تعداد دست اضافه باید یک عدد صحیح و مثبت باشد.');
  return;
 }
 simulatorHands+=hands;
 message('');
 render();
}

function upgradeSimulatorItem(id) {
 const {room,items}=simulatorSnapshot();
 const entry=items.find(entry=>entry.item.id===id);
 if(!entry||entry.item.unlockRoomLevel>room||entry.item.level>=entry.item.maxLevel)return;
 simulatorUpgrades.set(id,entry.item.level-entry.rarity.startLevel+1);
 render();
 $('sim-upgrade-'+id)?.focus?.({preventScroll:true});
}

function resetProgressionSimulator() {
 simulatorHands=0;
 simulatorUpgrades.clear();
 message('');
 render();
}

function progressionSimulator() {
 const p=d.progression;
 const {level,items,itemPercent,room}=simulatorSnapshot();
 const nextXp=p.thresholds[level];
 const previousXp=p.thresholds[level-1]??0;
 const rarityCosts=new Map(d.rarityDesign.rarities.map(rarity=>[rarity.id,rarity.curve]));
 return `<section>
 <div class="page-heading"><div><h2>شبیه‌ساز پیشرفت</h2><p>از یک حساب تازه شروع کن. بازی و ارتقا در این تب مقدارهای طرح را تغییر نمی‌دهند.</p></div><button type="button" onclick="resetProgressionSimulator()">شروع دوباره از صفر</button></div>
 <div class="summary-grid"><div class="summary-box"><small>دست بازی‌شده / XP</small><strong>${fmt(simulatorHands)}</strong></div><div class="summary-box"><small>لول حساب</small><strong>${level?fmt(level):'پیش از لول ۱'}</strong></div><div class="summary-box"><small>مرحلهٔ اتاق</small><strong>${room?fmt(room):'قفل'}</strong></div><div class="summary-box"><small>پیشرفت آیتم‌ها</small><strong>${percent(itemPercent)}</strong></div></div>
 ${nextXp===undefined?'<p>به لول ۲۰ حساب رسیده‌ای.</p>':progressionBar('پیشرفت تا لول حساب '+fmt(level+1),simulatorHands,nextXp,previousXp,(done,total)=>`${fmt(done)} از ${fmt(total)} دست`)}
 <div class="toolbar">${simulatorMatchSizes.map(hands=>`<button type="button" onclick="addSimulatorHands(${hands})">بازی ${fmt(hands)} دستی</button>`).join('')}</div>
 <form class="toolbar" onsubmit="event.preventDefault();addSimulatorHands(this.elements.extraHands.value)">
 <label for="sim-extra-hands">افزودن چند دست با هم</label><input id="sim-extra-hands" name="extraHands" type="number" min="1" step="1" required><button type="submit">افزودن دست</button>
 </form></section>
 <section><h2>اتاق و آزادسازی</h2>${roomProgressBars(p,room,simulatorHands,itemPercent)}
 <ul>${accountFeatures().map(([gate,feature])=>`<li>${feature} · ${level>=gate?'باز شده':'باز شدن در لول '+fmt(gate)}</li>`).join('')}</ul></section>
 <section><h2>آیتم‌های قصر</h2><p>هر کلیک یک لول به آیتم آزادشده اضافه می‌کند. هزینهٔ طراحی برای اطلاع نمایش داده می‌شود.</p>
 <div class="scroll"><table><tr><th>آیتم</th><th>کمیابی</th><th>لول فعلی / سقف</th><th>اثر ارتقای بعدی</th><th>هزینهٔ ارتقای بعدی</th><th>وضعیت</th></tr>
 ${items.map(({item,rarity,weight})=>{
  const unlocked=room>=item.unlockRoomLevel;
  const canUpgrade=unlocked&&item.level<item.maxLevel;
  const cost=canUpgrade?rarityCosts.get(item.rarity)?.[item.level]:null;
  const costLabel=Number.isFinite(cost?.count)&&Number.isFinite(cost?.coin)?`${fmt(cost.count)} کارت · ${fmt(cost.coin)} سکه`:'—';
  const action=!unlocked?'قفل تا اتاق '+fmt(item.unlockRoomLevel):canUpgrade?`<button id="sim-upgrade-${item.id}" type="button" onclick="upgradeSimulatorItem(${item.id})">ارتقا به ${fmt(item.level+1)}</button>`:'به سقف رسیده';
  return `<tr><td>${esc(item.name)}</td><td>${esc(rarity.name)}</td><td>${unlocked?fmt(item.level)+' از '+fmt(item.maxLevel):'—'}</td><td>${canUpgrade?'+'+percent(weight):'—'}</td><td>${costLabel}</td><td>${action}</td></tr>`;
 }).join('')}</table></div></section>`;
}
