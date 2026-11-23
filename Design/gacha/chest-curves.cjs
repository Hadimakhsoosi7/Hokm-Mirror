module.exports=function addCurves(d){
 const endpoints=[{cards:[4,19],min:[21,99],max:[24,114]},{cards:[8,38],min:[84,399],max:[96,456]},{cards:[20,94],min:[240,1128],max:[240,1128]},{cards:[70,329],min:[472,2220],max:[472,2220]},
 {cards:[81,129],min:[615,975],max:[615,975]},{cards:[162,258],min:[1650,2700],max:[1650,2700]},{cards:[240,360],min:[4350,6450],max:[4350,6450]}];
 const shopFloors=[
  {rare:[13,21],epic:[1,2],legendary:0},
  {rare:[32,51],epic:[5,8],legendary:0},
  {rare:[48,72],epic:[16,24],legendary:1}
 ];
 const linear=([first,last],step)=>Math.round(first+(last-first)*step/10);
 const shopNotes=[
  'صندوق غول‌آسا؛ ۸۱ تا ۱۲۹ کارت، ۶۱۵ تا ۹۷۵ سکه؛ قیمت ۱۵ اسکناس.',
  'صندوق افسانه‌ای؛ ۱۶۲ تا ۲۵۸ کارت، ۱۶۵۰ تا ۲۷۰۰ سکه؛ قیمت ۴۰ اسکناس. کف تضمین لجندری صفر است.',
  'صندوق شاهانه؛ ۲۴۰ تا ۳۶۰ کارت، ۴۳۵۰ تا ۶۴۵۰ سکه؛ قیمت ۱۰۰ اسکناس. یک لجندری تضمینی دارد.'
 ];
 [...d.chests,...d.shopChests].forEach((c,i)=>{
  const {cards,min,max}=endpoints[i],shopIndex=i-d.chests.length,floors=shopFloors[shopIndex];
  c.rewardRows=Array.from({length:11},(_,step)=>{
   const accountLevel=step+3,totalCards=linear(cards,step);
   return {accountLevel,totalCards,minCoin:linear(min,step),maxCoin:linear(max,step),
    rareCards:floors?linear(floors.rare,step):accountLevel>=6?Math.floor(totalCards/c.rareFactor):0,
    epicCards:floors?linear(floors.epic,step):accountLevel>=10?Math.floor(totalCards/c.epicFactor):0,
    legendaryCards:floors?.legendary??0,newCharacters:0,minDiffCards:1,maxDiffCards:5};
  });
  if(floors){c.cashCost=[15,40,100][shopIndex];c.reference=shopNotes[shopIndex];}
 });
};
