module.exports = function configureProgression(design) {
 const catalog = [
  [1, 'میز', 'common', 3], [3, 'فرش', 'common', 3, 12],
  [7, 'صندوقچه', 'rare', 3], [8, 'شیر', 'epic', 3], [6, 'تخت پادشاهی', 'legendary', 3],
  [4, 'گیاه', 'common', 5], [5, 'گلدان', 'common', 5],
  [11, 'کتابخانه', 'common', 7], [13, 'صندلی‌های میز', 'common', 7],
  [9, 'گرامافون', 'rare', 9], [10, 'ساعت', 'rare', 9],
  [12, 'آتشدان', 'epic', 11], [14, 'چرخ چایی', 'rare', 13]
 ];
 design.items = catalog.map(([id, name, rarity, unlockAccountLevel, maxLevel = 15]) => ({
  id, name, rarity, icon: '◆', unlockAccountLevel, maxLevel,
  level: design.rarities.find(r => r.id === rarity).startLevel,
  owned: false,
  cards: 0,
  unlockTrophies: 0
 }));
 design.itemCatalogVersion = 6;
 design.meta.notes = '۱۳ آیتم کارتی و یک اتاق ۶ مرحله‌ای. کلن در لول ۲ باز می‌شود. در لول ۳، قصر و اتاق ۱ همراه میز و فرش معمولی، صندوقچهٔ کمیاب، شیر حماسی و تخت پادشاهی لجندری باز می‌شوند.';
 design.decisions[0] = {subject:'کاتالوگ قصر',status:'طرح',note:design.meta.notes};
 design.rules.unlockPolicy = 'کلن در لول حساب ۲ و قصر در ۳ باز می‌شود. اتاق کارت، هزینه و XP مستقل ندارد.';
 design.rules.poolPolicy = 'لول حساب هنگام کسب صندوق، ردیف پاداش و استخر کارت را تعیین می‌کند.';
 design.rules.rewardSnapshot = 'ردیف و استخر هنگام کسب صندوق تثبیت می‌شوند.';
 design.progression = {
  roomLevels: [3, 5, 7, 9, 11, 13],
  thresholds: [0,20,70,100,125,240,400,620,970,1490,2700,3510,5120,6970,11560],
  rewardLevels: [3,4,5,6,7,8,9,10,11,12,13],
  earlyBonuses: [19,48],
  matchXpPerGame: 1, fullRateMatches: 1000, laterMatchesPerXp: 10, matchXpCap: 3000,
  starterCards: 72, sleepHours: 8, matchMinutes: 5, usableCardPercent: 50, previewLevel: 3,
  tableShares: [50,35,10,5,0],
  includeDaily: true, includePass: false,
  upgrades: [
   {},{},{},{1:4,3:4},{1:5,3:5},{1:6,4:5,5:5},{1:7,3:6,7:6},
   {3:7,11:6,13:6},{1:8,3:8,7:7},{1:9,9:7,10:7},{1:10,3:9,7:9},
   {4:9,8:8,12:8},{5:9,8:9,11:9,12:9,13:9},{1:11,3:10,9:9,10:9,14:8},
   {1:12,7:11,8:11,12:11,14:10}
  ]
 };
 for (const table of design.economy.tables) table.xp = design.progression.matchXpPerGame;
};
