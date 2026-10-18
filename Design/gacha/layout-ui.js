// Keep daily design tasks first; reference data remains in exported JSON.
const orderedTabs={items:'آیتم‌ها',rarityDesign:'کمیابی و ارتقا',chests:'صندوق‌های اصلی',shopChests:'صندوق‌های فروشگاه',road:'مسیر جام',levels:'جمع هزینه‌ها',economy:'اقتصاد',cycle:'چرخهٔ صندوق',rules:'تنظیمات عمومی'};
for(const key of Object.keys(names))delete names[key];
Object.assign(names,orderedTabs);
const mobileRewardRows={};
function selectMobileReward(id,index){mobileRewardRows[id]=index;render();}
function mobileRewardEditor(c,path){
 let index=mobileRewardRows[c.id];
 if(!Number.isInteger(index)||!c.rewardRows[index])index=c.rewardRows.indexOf(Balance.row(c,d.balance.previewTrophies));
 const row=c.rewardRows[index];
 return `<div class="mobile-curve-editor"><label for="stage-${esc(c.id)}">پلهٔ جام برای ویرایش</label><select id="stage-${esc(c.id)}" onchange='selectMobileReward(${esc(JSON.stringify(c.id))},Number(this.value))'>${c.rewardRows.map((r,i)=>`<option value="${i}" ${i===index?'selected':''}>از ${fmt(r.trophies)} جام${r===Balance.row(c,d.balance.previewTrophies)?' · پلهٔ پیش‌نمایش':''}</option>`).join('')}</select><p class="muted">مقدارهای همین پله را تغییر بده؛ برای دیدن پلهٔ دیگر از فهرست بالا انتخاب کن.</p><div class="mobile-reward-fields">${Object.entries(rewardColumns).filter(([key])=>key!=='trophies').map(([key,title])=>field(row[key],[...path,'rewardRows',index,key],title)).join('')}</div><details><summary>ویرایش آستانهٔ این ردیف</summary>${field(row.trophies,[...path,'rewardRows',index,'trophies'],'جام شروع؛ مضرب ۱۰۰۰')}</details></div>`;
}
function chestEditor(c,path,shop){return desktopChestEditor(c,path,shop).replace('<div class="curve-scroll">',mobileRewardEditor(c,path)+'<div class="curve-scroll desktop-reward-grid">');}
function decorateMobileTables(){
 $('view').querySelectorAll('table').forEach(table=>{
  if(table.closest('.desktop-reward-grid'))return;
  const header=table.querySelector('tr');if(!header)return;
  const headings=Array.from(header.querySelectorAll('th')).map(th=>th.textContent.trim());if(!headings.length)return;
  table.classList.add('responsive-table');header.classList.add('mobile-table-head');
  table.querySelectorAll('tr').forEach(row=>row.querySelectorAll('td').forEach((cell,i)=>cell.setAttribute('data-label',headings[i]||'')));
 });
}
function render(){
 if(!names[tab])tab='items';
 renderBase();decorateMobileTables();
 $('nav').setAttribute?.('aria-label','بخش‌های طراحی');
 $('nav').querySelectorAll('button').forEach(b=>{b.setAttribute('aria-current',b.dataset.tab===tab?'page':'false');b.title=navDescriptions[b.dataset.tab]||'';});
}
