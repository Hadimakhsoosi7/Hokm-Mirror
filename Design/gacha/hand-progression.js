const accountMilestones = {
  clan: 3,
  palace: 4,
  createClan: 5,
  donateCoins: 7
};

function applyHandProgression(design) {
  const p = design.progression;
  if (!p.matchXpPerHand) {
    p.thresholds = [3,8,15,24,38,54,74,98,128,164,209,264,333,416,519,644,798,986,1217,1500];
    p.roomLevels = [4,6,8,11,14,17];
    p.matchXpPerHand = 1;
    p.previewLevel = Math.max(accountMilestones.palace, p.previewLevel);
    p.roomPreviewXp = p.thresholds[accountMilestones.palace - 1];
    p.upgrades = [{}, ...p.upgrades];
    while (p.upgrades.length < p.thresholds.length) p.upgrades.push({});
    for (const key of ['matchXpPerGame','fullRateMatches','laterMatchesPerXp','matchXpCap','earlyBonuses']) delete p[key];
    design.meta.notes = 'حساب ۲۰ لول دارد. عضویت کلن در لول ۳، قصر در لول ۴، ساخت کلن در لول ۵ و اهدای سکه در لول ۷ باز می‌شود. ارتقای رایگان اتاق به لول حساب و ارتقای آیتم‌های قصر وابسته است.';
    design.rules.unlockPolicy = design.meta.notes;
    design.decisions[0] = {subject:'پیشرفت حساب و اتاق',status:'طرح',note:design.meta.notes};
    const findings = {
      'آزادسازی و مالکیت':'نسخهٔ پایهٔ آیتم هنگام آزادشدن لول حساب لازم اهدا می‌شود. قصر و استخر نخست از لول حساب ۴ در دسترس‌اند.',
      'نام صندوق‌های حکم':'هر سه صندوق فروشگاه از لول حساب ۴ هم‌زمان با قصر باز می‌شوند. شاهانه یک لجندری تضمینی دارد.'
    };
    for (const finding of design.research.findings) {
      if (findings[finding.topic]) finding.after = findings[finding.topic];
    }
  }
  if (!p.roomItemThresholds) {
    p.roomItemThresholds = [0,5,12,23,42,69];
    delete p.roomUpgradeThresholds;
    delete p.roomPreviewUpgrades;
  }
  for (const item of design.items) {
    if (item.unlockRoomLevel == null) {
      const previousStages = [4,5,7,9,11,13];
      item.unlockRoomLevel = Math.max(1,previousStages.findLastIndex(level=>level<=item.unlockAccountLevel)+1);
    }
    delete item.unlockAccountLevel;
  }
  design.rules.poolPolicy = 'لول حساب ردیف صندوق را تعیین می‌کند. استخر کارت از اتاق‌هایی می‌آید که بازیکن باز کرده است.';
  design.rules.rewardSnapshot = 'ردیف پاداش و استخر آیتم‌های اتاق‌های بازشده هنگام کسب یا خرید صندوق تثبیت می‌شوند.';
  const itemFinding = design.research.findings.find(finding=>finding.topic==='آزادسازی و مالکیت');
  if(itemFinding)itemFinding.after = 'نسخهٔ پایهٔ آیتم هنگام بازشدن اتاق مربوط به آن اهدا می‌شود.';
  const unlock = design.decisions.find(decision=>decision.subject==='لول حساب');
  if (unlock) unlock.note = 'لول حساب ردیف صندوق را تعیین می‌کند. آیتم‌ها با ارتقای اتاق باز می‌شوند و درصد پیشرفتشان در ارتقای اتاق بعدی سهم دارد.';
  for (const chest of [...design.chests,...design.shopChests]) {
    const first = chest.rewardRows[0]?.accountLevel;
    if (first === 3) for (const row of chest.rewardRows) row.accountLevel++;
    chest.unlockAccountLevel = accountMilestones.palace;
  }
  syncHandXp(design);
  return design;
}

function syncHandXp(design) {
  for (const table of design.economy.tables) table.xp = table.hands * design.progression.matchXpPerHand;
}

if (typeof module !== 'undefined') module.exports = applyHandProgression;
