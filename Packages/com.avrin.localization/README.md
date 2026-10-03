# Avrin Localization Studio

Reusable Unity 6 package built on Unity Localization. Open **Tools > Avrin > Localization Studio**.

## شروع سریع

1. در اولین کامپایل، تنظیمات فارسی، انگلیسی، عربی و جدول Game ایجاد می‌شوند. اگر راه‌اندازی کامل نشده بود، در Overview دکمه Set up localization را بزنید.
2. در Bulk setup محدوده را مشخص کنید. برای شروع Loaded scenes یا Selected scene objects مناسب است.
3. Scan texts را بزنید. متن‌های خالی، عددی، ورودی و موارد مستثنا به‌صورت خودکار انتخاب نمی‌شوند.
4. کلیدها و متن‌ها را بررسی کنید و Connect selected را بزنید. اتصال گروهی ظاهر متن را تغییر نمی‌دهد. Scene باز را خودتان ذخیره کنید.
5. در Translations ترجمه وارد کنید یا CSV بگیرید. فایل UTF-8 را با Excel یا Google Sheets ویرایش کنید و دوباره CSV خروجی بگیرید.
6. Preview CSV import تغییرات را قبل از اعمال نشان می‌دهد. برای فهرست کامل از Full review report استفاده کنید.
7. جهت متن تنها وقتی FollowLanguage انتخاب شود تغییر می‌کند. برای تغییر ترتیب عناصر، کامپوننت LocalizedLayout جداگانه وجود دارد.

The **SCENE LANGUAGE** bar is available above every Studio tab. Click **Persian / FA**, **English / EN** or **Arabic / AR** to preview all connected texts in loaded scenes and Prefab Mode without Play. Inactive objects are included. Missing translations fall back to the Persian source. Click the same language again to refresh after editing translations. Scene and Game views redraw using the font, digit and alignment settings of each label.

**Restore** returns the exact authored text and styles. Closing Studio, saving assets/scenes, entering Play Mode or compiling scripts ends the preview automatically. Preview uses Unity's temporary Animation Mode snapshot and does not change the saved player language. Stop an Animation-window preview before starting a language preview. Dynamic Smart templates without their runtime arguments keep their placeholders visible. Scene preview affects localized text; sibling reordering from LocalizedLayout still runs in Play Mode.

The Studio UI uses English labels because Unity IMGUI does not reliably shape Persian text. The dedicated **Preview on selected text** window remains available for an isolated single-label preview. Its language buttons change rendering style; edit its text area to inspect another translation.

## Runtime

### نوشتن متن با همان `.text` و `SetText`

متن‌های متصل‌شده به‌صورت پیش‌فرض **Auto translate written text** دارند. در Play Mode نوشتن متن فارسی با همان دستورهای معمول، ترجمه‌ی آن را از جدول پیدا می‌کند و با تغییر زبان دوباره نمایش می‌دهد:

```csharp
title.text = "شروع بازی";
score.SetText("امتیاز: {0}", 120);
```

متن فارسی باید در جدول ثبت شده باشد و ترجمه داشته باشد. برای مثال دوم، سطر فارسی `امتیاز: {0}` و انگلیسی `Score: {0}` را ثبت کنید. قالب‌های عددی شماره‌دار پشتیبانی می‌شوند؛ جمله‌های ساخته‌شده از نام بازیکن یا متن دلخواه به قالب و اتصال صریح نیاز دارند. متن ناشناخته، ورودی کاربر و متن مبهم بدون کلید مشخص تغییر نمی‌کنند. این قابلیت ترجمه‌ی آنلاین یا حدس‌زدن معنی متن نیست.

برای متن‌های داخل کد، در **Code audit > Find Persian source phrases in code** عبارت‌ها را بررسی کنید و **Add reviewed phrases to translation table** را بزنید؛ سپس ترجمه‌ها را در Translations یا CSV وارد کنید. اسکن، عبارت‌های ثابت و برخی شرط‌های ساده و SetText را پیدا می‌کند؛ همه‌ی ترکیب‌های ممکن C# را استخراج نمی‌کند.

برای UIهایی که فقط از کد پر می‌شوند، در **Bulk setup** پس از Scan متن‌های موردنظر، از جمله موارد خالی، را دستی انتخاب کنید و **Attach auto translation for script-written text** را بزنید. اتصال گروهی انجام می‌شود و نیازی به افزودن دستی کامپوننت روی تک‌تک متن‌ها نیست. Scene یا Prefab تغییرکرده را ذخیره کنید. اشیایی که کاملاً در زمان اجرا با کد ساخته می‌شوند باید این اتصال را در Prefab یا هنگام ساخت داشته باشند.

تشخیص تغییر در LateUpdate انجام می‌شود و مقدار getter بلافاصله پس از نوشتن می‌تواند هنوز فارسی باشد. هر متن فقط با تغییر مقدار جستجو می‌شود. برای شمار زیادی متن فعال، هزینه‌ی بررسی هر فریم را در Profiler پروژه بسنجید. برای یک UI خاص می‌توانید گزینه‌ی خودکار را خاموش کنید و API کلیدی زیر را به کار ببرید.

پل RTL این پروژه همراه یک تغییر سازگاری در `RTLTextMeshPro.cs` است تا SetText ارث‌بری‌شده نیز حفظ شود؛ هنگام انتقال به پروژه‌ای با RTLTMPro، این تغییر را نیز منتقل کنید.

```csharp
using Avrin.Localization;

Localization.SetLanguage("en"); // fa / en / ar; persisted locally
label.SetKey("menu.play");
label.SetKey("game.score", new { score = 120 });
label.SetArguments(new { score = 150 });
```

Enable **Smart parameters** for parameterized entries. Supply complete sentences instead of concatenating localized fragments. Unity Smart Strings supports locale-aware plural forms. `LocalizedLabel` keeps the key and arguments and refreshes on locale changes, including labels enabled later. UI buttons can invoke `LanguageButton.SelectLanguage` through OnClick.

Tables are preloaded by Unity Localization/Addressables and shipped locally by default. No server, translator account or internet connection is needed by the player. Include the generated `Assets/AddressableAssetsData` and `Assets/Localization` in version control. Build Addressables content when making a player build according to the project's Addressables build settings.

## Fonts, RTL, digits and layout

Assign per-language fonts in Overview when needed; an unassigned font keeps the label's original font. Fonts must include the glyphs required by RTL shaping. Configure TMP fallback fonts on the font asset itself. Mixed-script strings, punctuation, multiline wrapping and Arabic diacritics need visual review using the actual game fonts.

`Assets/AvrinLocalizationRTL` is the optional bridge for the project's existing RTLTMPro package. Bulk setup adds the bridge when that assembly is available. It handles both ordinary TMP labels and existing RTLTextMeshPro components. English labels that fall back to Persian are still shaped. Projects without the bridge retain standard TMP rendering.

Digit conversion is explicitly enabled per label. IDs, phone numbers, URLs and user content should normally retain their digits. Rich-text tag attributes are not converted.

`LocalizedLayout.children` should contain siblings **in their original ascending hierarchy order**. `originalIsRightToLeft` describes the authored layout. Only those siblings and the optional directional icon change. Never point the icon field at a Canvas or a text hierarchy.

## Bulk migration and recovery

- Scan prefab folders before scene folders so instances inherit their bindings.
- Keys are based on the asset identity and hierarchy, and stored once in the component. Renaming/moving a connected object does not regenerate its key.
- Identical source strings share keys only when you explicitly choose **Share identical text keys**. Do not merge homonyms with different meanings.
- Existing labels and Ignore Localization markers are skipped. Add `LocalizationIgnore` with `includeChildren` to exclude a whole user-content subtree.
- Input fields are flagged for review. Localize their placeholders separately; do not bind their editable text.
- Script-generated text cannot be migrated safely through component attachment alone. Use Code audit to find `.text =` and `.SetText(...)`; adapt game-state messages to `SetKey`/`SetArguments`. The audit is a textual search, not complete C# data-flow analysis.
- Binding changes in loaded scenes support Unity Undo. Save those scenes yourself.
- Saved prefab and closed-scene changes are saved immediately. Before modification, exact originals are copied to `Library/AvrinLocalizationBackups/<timestamp>/Assets/...`. These disk writes are **not** fully undoable through Unity Undo. To restore, close the affected scene/Prefab Mode, copy the chosen original file back to its matching Assets path, and refresh Unity. New translation keys can remain unused after restoration; remove them intentionally if necessary.
- Bulk scans do not change assets. If a source changes after a scan, that row is skipped: rescan rather than applying stale content.
- Nested prefab/variant overrides are not automatically merged into source prefabs when their authored text differs. Review these separately to preserve intended overrides.

## CSV contract

Columns: `Key,Id,fa,en,ar,Smart,SourceHash`. Translator-editable columns are `en` and `ar` only. Keys, IDs, source fingerprints and Smart flags are checked before import. Persian changes happen in Studio or Unity String Tables, then a fresh CSV is exported. Empty cells preserve existing translations. Intentionally clear translations in Studio.

Quoted commas, multiline cells, quotes and UTF-8 BOM are supported. Unknown IDs, duplicate keys, malformed quoting, stale source text and differing Smart placeholder names block import. Import preview itself is read-only. Apply rechecks that translations and source text have not changed since preview. Keep spreadsheet ID columns as text; numeric rounding will be rejected as an ID mismatch.

The editor-only review ledger marks a translated entry as needing review if its Persian source changes. Imported translations are marked reviewed against their source fingerprint. Manually edited translations can be marked reviewed with the corresponding button. Unity String Tables remain the only runtime translation database.

## Reuse

Copy `Packages/com.avrin.localization` to another Unity 6 project's Packages directory (embedded UPM package), or install it as a local/git package. Unity resolves Localization and UGUI dependencies. Copy the optional `Assets/AvrinLocalizationRTL` bridge only if RTLTMPro is installed there too. Project-specific data lives in `Assets/Localization`; do not copy game data when starting a different project. First-run setup creates a fresh workspace. This Studio targets fa/en/ar; extending its language list also requires updating the editor's CSV columns.

## Verification

**Tools > Avrin > Validate Localization** runs integration checks and writes `Logs/localization-validation.txt`. It uses temporary objects in a preview scene and removes its temporary table keys. This checks CSV round trips, malformed input, digit conversion, workspace/fallback/preload, idempotent binding and import behavior. It does not replace visual testing of all scenes or an Android player build.

Recommended acceptance pass: switch fa → en → ar → fa; open an inactive popup; verify saved language after restart; inspect mixed names/numbers, Arabic diacritics and missing-translation fallback; check selected layout elements and a real player build.
