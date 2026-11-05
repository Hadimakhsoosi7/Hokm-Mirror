using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the mode tutorial UI in FreeCompetitionPanel: larger table items, an info button on each,
/// the slide tutorial popup and one tutorial asset per mode. Safe to run again: existing objects
/// and assets are kept, only sizes and references are refreshed.
/// </summary>
public static class ModeTutorialUIBuilder
{
    private const string TablePanelPrefabPath = "Assets/_Assets/Prefabs/FreeCompetitionPanel.prefab";
    private const string TutorialFolder = "Assets/_Assets/ModeTutorials";

    private const string CloseSpritePath = "Assets/UI Kit Pro - Casual Glossy/Images/Buttons/button_Close1.png";

    private const float ItemWidth = 880f;
    // The original 729 wide item at aspect 3.1139; only the width grows.
    private const float ItemHeight = 729.0648f / 3.1139195f;
    private const float ItemSpacing = 50f;
    private const float InfoButtonSize = 100f;
    private const float CloseButtonSize = 110f;
    private static readonly Vector2 InfoButtonAnchor = new Vector2(0.5f, 0.55f);
    private static readonly Color InfoButtonColor = new Color(0.16f, 0.45f, 0.86f);
    private static readonly Color GreenButtonColor = new Color(0.35f, 0.85f, 0.35f);

    private const string PanelName = "ModeTutorialPanel";
    private const string InfoButtonName = "InfoButton";

    // Button name in FreeCompetitionPanel -> session mode name.
    private static readonly Dictionary<string, string> ButtonModes = new Dictionary<string, string>
    {
        { "TarneebButton", "Tarneeb" },
        { "ShelemButton", "Shelem" },
        { "CoupButton", "Coup" },
        { "UpsideButton", "Upside" },
        { "TreasureButton", "Treasure" },
        { "ThunderButton", "Thunder" },
    };

    [MenuItem("Tools/Mode Tutorial/Build UI")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Mode Tutorial", "Exit Play mode first.", "OK");
            return;
        }

        var report = new List<string>();
        Dictionary<string, ModeTutorialData> tutorials = CreateTutorialAssets(report);

        GameObject root = PrefabUtility.LoadPrefabContents(TablePanelPrefabPath);
        try
        {
            ModeTutorialPanel panel = FindOrCreatePanel(root, report);
            RemoveOldGame(root, report);
            ResizeItems(root, report);
            AddInfoButtons(root, panel, tutorials, report);

            var freePanel = root.GetComponent<FreeCompetitionPanel>();
            if (freePanel != null) freePanel.tutorialPanel = panel;

            PrefabUtility.SaveAsPrefabAsset(root, TablePanelPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        Debug.Log("[ModeTutorialUIBuilder] Done.\n" + string.Join("\n", report));
    }

    // ---------- Items ----------

    private static void ResizeItems(GameObject root, List<string> report)
    {
        foreach (TableUIItem item in root.GetComponentsInChildren<TableUIItem>(true))
        {
            var rect = (RectTransform)item.transform;
            rect.sizeDelta = new Vector2(ItemWidth, rect.sizeDelta.y);

            var fitter = item.GetComponent<AspectRatioFitter>();
            if (fitter != null) fitter.aspectRatio = ItemWidth / ItemHeight;

            var layout = item.transform.parent.GetComponent<VerticalLayoutGroup>();
            if (layout != null) layout.spacing = ItemSpacing;
        }

        report.Add($"Table items are {ItemWidth} wide with {ItemSpacing} spacing.");
    }

    private static void AddInfoButtons(GameObject root, ModeTutorialPanel panel,
        Dictionary<string, ModeTutorialData> tutorials, List<string> report)
    {
        TMP_Text labelTemplate = FindDeep(root.transform, "CloseButton").GetComponentInChildren<TMP_Text>(true);

        foreach (TableUIItem item in root.GetComponentsInChildren<TableUIItem>(true))
        {
            if (!ButtonModes.TryGetValue(item.name, out string mode))
            {
                report.Add($"Skipped {item.name}: no mode is mapped to it.");
                continue;
            }

            Transform info = item.transform.Find(InfoButtonName);
            if (info == null)
            {
                info = CreateInfoButton(item.transform, labelTemplate).transform;
                report.Add($"Added info button to {item.name}.");
            }

            ((RectTransform)info).sizeDelta = Vector2.one * InfoButtonSize;
            TMP_Text infoLabel = info.GetComponentInChildren<TMP_Text>(true);
            if (infoLabel != null) infoLabel.fontSize = InfoButtonSize * 0.64f;

            var serialized = new SerializedObject(item);
            serialized.FindProperty("infoButton").objectReferenceValue = info.GetComponent<Button>();
            serialized.FindProperty("tutorialPanel").objectReferenceValue = panel;
            serialized.FindProperty("tutorialData").objectReferenceValue = tutorials[mode];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static GameObject CreateInfoButton(Transform parent, TMP_Text labelTemplate)
    {
        GameObject button = NewUI(InfoButtonName, parent);
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = InfoButtonAnchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.one * InfoButtonSize;

        var image = button.AddComponent<Image>();
        image.sprite = KnobSprite();
        image.color = InfoButtonColor;
        button.AddComponent<Button>().targetGraphic = image;
        button.AddComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.8f);

        TMP_Text label = CloneText(labelTemplate, button.transform, "Label");
        Stretch((RectTransform)label.transform, Vector2.zero, Vector2.one, 0, 0, 0, 0);
        label.text = "i";
        label.fontSize = 46;
        label.enableAutoSizing = false;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        return button;
    }

    // ---------- Popup ----------

    private static ModeTutorialPanel FindOrCreatePanel(GameObject root, List<string> report)
    {
        // The popup holds no hand-made changes, so it is rebuilt on every run.
        Transform existing = root.transform.Find(PanelName);
        if (existing != null) Object.DestroyImmediate(existing.gameObject);

        Transform sheet = FindDeep(root.transform, "Sheet");
        Transform header = FindDeep(sheet, "Header");
        Transform closeTemplate = FindDeep(root.transform, "CloseButton");
        TMP_Text titleTemplate = FindDeep(header, "Title").GetComponent<TMP_Text>();

        GameObject panelObject = NewUI(PanelName, root.transform);
        panelObject.transform.SetAsLastSibling();
        Stretch((RectTransform)panelObject.transform, Vector2.zero, Vector2.one, 0, 0, 0, 0);
        var panel = panelObject.AddComponent<ModeTutorialPanel>();
        panel.canvasGroup = panelObject.AddComponent<CanvasGroup>();

        // Dim background: a tap outside the window closes the popup.
        GameObject dim = NewUI("Dim", panelObject.transform);
        Stretch((RectTransform)dim.transform, Vector2.zero, Vector2.one, 0, 0, 0, 0);
        var dimImage = dim.AddComponent<Image>();
        dimImage.color = new Color(0f, 0f, 0f, 0.75f);
        var dimButton = dim.AddComponent<Button>();
        dimButton.transition = Selectable.Transition.None;

        // Window with the sheet's look.
        GameObject window = NewUI("Window", panelObject.transform);
        var windowRect = (RectTransform)window.transform;
        windowRect.anchorMin = windowRect.anchorMax = new Vector2(0.5f, 0.5f);
        windowRect.sizeDelta = new Vector2(940f, 1450f);
        CopyImage(sheet.GetComponent<Image>(), window.AddComponent<Image>());
        panel.window = windowRect;

        GameObject headerCopy = Object.Instantiate(header.gameObject, window.transform);
        headerCopy.name = "Header";
        panel.titleText = FindDeep(headerCopy.transform, "Title").GetComponent<TMP_Text>();

        // X button on the top right corner of the window.
        GameObject close = NewUI("CloseButton", window.transform);
        var closeRect = (RectTransform)close.transform;
        closeRect.anchorMin = closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.pivot = new Vector2(0.5f, 0.5f);
        closeRect.anchoredPosition = new Vector2(-30f, -30f);
        closeRect.sizeDelta = Vector2.one * CloseButtonSize;
        var closeImage = close.AddComponent<Image>();
        closeImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CloseSpritePath);
        closeImage.preserveAspect = true;
        var closeButton = close.AddComponent<Button>();
        closeButton.targetGraphic = closeImage;

        panel.closeButtons = new[] { closeButton, dimButton };

        // Slide: picture on top, text below. A slide without a picture gives its space to the text.
        GameObject slide = NewUI("Slide", window.transform);
        Stretch((RectTransform)slide.transform, Vector2.zero, Vector2.one, 50, 50, 190, 400);
        panel.slideGroup = slide.AddComponent<CanvasGroup>();
        var slideLayout = slide.AddComponent<VerticalLayoutGroup>();
        slideLayout.spacing = 30;
        slideLayout.childControlWidth = true;
        slideLayout.childControlHeight = true;
        slideLayout.childForceExpandWidth = true;
        slideLayout.childForceExpandHeight = false;

        GameObject picture = NewUI("Image", slide.transform);
        panel.slideImage = picture.AddComponent<Image>();
        panel.slideImage.preserveAspect = true;
        panel.slideImage.raycastTarget = false;
        var pictureLayout = picture.AddComponent<LayoutElement>();
        pictureLayout.preferredHeight = 520;
        pictureLayout.flexibleHeight = 0;

        TMP_Text slideText = CloneText(titleTemplate, slide.transform, "Text");
        slideText.enableAutoSizing = true;
        slideText.fontSizeMin = 30;
        slideText.fontSizeMax = 46;
        slideText.textWrappingMode = TextWrappingModes.Normal;
        slideText.alignment = TextAlignmentOptions.Top;
        slideText.raycastTarget = false;
        slideText.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
        panel.slideText = slideText;

        // Dots, laid out right to left.
        GameObject dots = NewUI("Dots", window.transform);
        var dotsRect = (RectTransform)dots.transform;
        dotsRect.anchorMin = dotsRect.anchorMax = new Vector2(0.5f, 0f);
        dotsRect.anchoredPosition = new Vector2(0f, 345f);
        dotsRect.sizeDelta = new Vector2(600f, 40f);
        var dotsLayout = dots.AddComponent<HorizontalLayoutGroup>();
        dotsLayout.spacing = 22;
        dotsLayout.childAlignment = TextAnchor.MiddleCenter;
        dotsLayout.childControlWidth = false;
        dotsLayout.childControlHeight = false;
        dotsLayout.childForceExpandWidth = false;
        dotsLayout.childForceExpandHeight = false;
        dotsLayout.reverseArrangement = true;
        panel.dotsParent = dotsRect;

        GameObject dot = NewUI("Dot", dots.transform);
        ((RectTransform)dot.transform).sizeDelta = new Vector2(24f, 24f);
        var dotImage = dot.AddComponent<Image>();
        dotImage.sprite = KnobSprite();
        var dotButton = dot.AddComponent<Button>();
        dotButton.transition = Selectable.Transition.None;
        panel.dotTemplate = dotImage;

        // Next is on the left, previous on the right (Persian order).
        panel.nextButton = CreateTextButton(closeTemplate, window.transform, "NextButton", "بعدی",
            new Vector2(0f, 0f), new Vector2(60f, 210f), new Vector2(0f, 0f), new Vector2(260f, 100f));
        panel.previousButton = CreateTextButton(closeTemplate, window.transform, "PreviousButton", "قبلی",
            new Vector2(1f, 0f), new Vector2(-60f, 210f), new Vector2(1f, 0f), new Vector2(260f, 100f));

        Button game = CreateTextButton(closeTemplate, window.transform, "TutorialGameButton", "بازی آموزشی",
            new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(0.5f, 0f), new Vector2(600f, 130f));
        game.GetComponent<Image>().color = GreenButtonColor;
        panel.tutorialGameButton = game;
        panel.tutorialGameLabel = game.GetComponentInChildren<TMP_Text>(true);

        panelObject.SetActive(false);
        report.Add("Created ModeTutorialPanel. Swap the green button sprite and add slide pictures when ready.");
        return panel;
    }

    // ---------- Old menu tutorial game ----------

    // The tutorial game now runs in the game scene; remove the earlier menu version.
    private static void RemoveOldGame(GameObject root, List<string> report)
    {
        Transform old = root.transform.Find("ModeTutorialGame");
        if (old == null) return;

        Object.DestroyImmediate(old.gameObject);
        report.Add("Removed the old ModeTutorialGame object.");
    }

    private static Button CreateTextButton(Transform template, Transform parent, string name, string text,
        Vector2 anchor, Vector2 position, Vector2 pivot, Vector2 size)
    {
        GameObject button = Object.Instantiate(template.gameObject, parent);
        button.name = name;
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        button.GetComponentInChildren<TMP_Text>(true).text = text;

        var result = button.GetComponent<Button>();
        result.onClick.RemoveAllListeners();
        return result;
    }

    // ---------- Tutorial assets ----------

    private static Dictionary<string, ModeTutorialData> CreateTutorialAssets(List<string> report)
    {
        if (!Directory.Exists(TutorialFolder))
        {
            Directory.CreateDirectory(TutorialFolder);
            AssetDatabase.Refresh();
        }

        var result = new Dictionary<string, ModeTutorialData>();
        foreach (KeyValuePair<string, string[]> entry in DefaultSlides())
        {
            string mode = entry.Key;
            string path = $"{TutorialFolder}/{mode}Tutorial.asset";
            var data = AssetDatabase.LoadAssetAtPath<ModeTutorialData>(path);

            if (data == null)
            {
                data = ScriptableObject.CreateInstance<ModeTutorialData>();
                data.modeName = mode;
                data.titleFa = DefaultTitles[mode];
                data.slides = new ModeTutorialData.Slide[entry.Value.Length];
                for (int i = 0; i < entry.Value.Length; i++)
                {
                    data.slides[i] = new ModeTutorialData.Slide { text = entry.Value[i] };
                }

                AssetDatabase.CreateAsset(data, path);
                report.Add($"Created {path}.");
            }

            result[mode] = data;
        }

        AssetDatabase.SaveAssets();
        return result;
    }

    private static readonly Dictionary<string, string> DefaultTitles = new Dictionary<string, string>
    {
        { "Tarneeb", "آموزش ترنیب" },
        { "Shelem", "آموزش شلم" },
        { "Coup", "آموزش کودتا" },
        { "Upside", "آموزش دنیای وارونه" },
        { "Treasure", "آموزش گنج و بمب" },
        { "Thunder", "آموزش رعد و برق" },
    };

    private static Dictionary<string, string[]> DefaultSlides()
    {
        return new Dictionary<string, string[]>
        {
            {
                "Tarneeb", new[]
                {
                    "ترنیب مثل حکم است: چهار نفر در دو تیم و ۱۳ دست در هر راند. فرق اصلی این است که حاکم با مزایده انتخاب می‌شود.",
                    "در مزایده هر بازیکن عددی از ۷ تا ۱۳ می‌گوید؛ یعنی قول می‌دهد تیمش دست‌کم همین تعداد دست را ببرد. هر کس پاس بدهد از مزایده بیرون می‌رود.",
                    "اگر همه پاس بدهند، پخش‌کننده باید پیشنهاد بدهد. برنده‌ی مزایده خال حکم را انتخاب می‌کند و اولین کارت را بازی می‌کند.",
                    "بازی کارت‌ها مثل حکم است: باید از خال زمین پیروی کنی و اگر آن خال را نداشتی می‌توانی با حکم ببری.",
                    "اگر تیم برنده‌ی مزایده به قولش برسد، به تعداد دست‌هایی که برده امتیاز می‌گیرد؛ وگرنه به اندازه‌ی عددی که گفته امتیاز از دست می‌دهد. تیم مقابل همیشه امتیاز دست‌هایش را می‌گیرد.",
                }
            },
            {
                "Shelem", new[]
                {
                    "در شلم به هر بازیکن ۱۲ کارت می‌رسد و ۴ کارت وسط می‌ماند. هدف جمع کردن امتیاز است، نه فقط بردن دست.",
                    "امتیازها: هر آس و هر ۱۰، ده امتیاز؛ هر ۵، پنج امتیاز؛ و هر دستی که ببری پنج امتیاز. جمع امتیاز یک راند ۱۶۵ است.",
                    "مزایده از ۱۰۰ تا ۱۶۵ با گام ۵ است. هر کس بیشتر بخواند، قول داده تیمش دست‌کم همین امتیاز را جمع کند.",
                    "برنده‌ی مزایده ۴ کارت وسط را برمی‌دارد، ۴ کارت را کنار می‌گذارد، حکم را انتخاب می‌کند و بازی را شروع می‌کند. کارت‌های کنار گذاشته هم برای تیمش حساب می‌شوند.",
                    "اگر تیم خواننده به عددش برسد همه‌ی امتیازش را می‌گیرد؛ وگرنه به اندازه‌ی عددی که خوانده منفی می‌شود. تیم مقابل امتیازی را که جمع کرده می‌گیرد.",
                }
            },
            {
                "Coup", new[]
                {
                    "کودتا همان حکم است با یک فرق بزرگ: حکم وسط راند می‌تواند عوض شود!",
                    "قانون بریدن: اگر کسی دستی را با بریدن (با کارت حکم) ببرد، خالی که زمین آمده بود حکم جدید می‌شود.",
                    "قانون سرباز: اگر دستی با سرباز (J) برده شود، خال همان سرباز حکم جدید می‌شود. اگر هر دو قانون در یک دست پیش بیاید، قانون سرباز مهم‌تر است.",
                    "همیشه حکم فعلی روی میز را نگاه کن و قبل از بریدن فکر کن؛ شاید حکم را به نفع حریف عوض کنی!",
                }
            },
            {
                "Upside", new[]
                {
                    "دنیای وارونه همان حکم است با سه قانون ویژه.",
                    "انقلاب: ترتیب کارت‌ها برعکس می‌شود؛ ۲ قوی‌ترین و آس ضعیف‌ترین کارت است، حتی در حکم.",
                    "حاکم کور: حاکم بدون دیدن کارت‌هایش حکم را انتخاب می‌کند.",
                    "شعله: اگر تیمی ۳ دست عقب بیفتد، یک بار در هر راند به هر بازیکن آن تیم یک کارت شعله‌ور می‌رسد که قوی‌ترین کارت خال خودش می‌شود.",
                }
            },
            {
                "Treasure", new[]
                {
                    "در گنج و بمب راند با امتیاز تمام می‌شود، نه با تعداد دست: اولین تیمی که ۷ امتیاز جمع کند راند را می‌برد.",
                    "هر دست ۱ امتیاز دارد. اول هر راند ۲ کارت ستاره اعلام می‌شود؛ هر ستاره در دستی که ببری ۱ امتیاز اضافه دارد.",
                    "یک کارت هم بمب است: دستی که بمب در آن باشد ۲ امتیاز کم می‌کند. گاهی بهتر است آن دست را به حریف بدهی!",
                    "دست طلایی: یکی از دست‌های سوم تا هفتم طلایی اعلام می‌شود و برنده‌اش ۲ امتیاز اضافه می‌گیرد.",
                }
            },
            {
                "Thunder", new[]
                {
                    "رعد و برق یک حکم سریع است که راندهایش با امتیاز تمام می‌شود.",
                    "ده‌کارتی: کارت‌های ۲، ۳ و ۴ حذف می‌شوند، هر بازیکن ۱۰ کارت دارد و اولین تیمی که به ۶ امتیاز برسد راند را می‌برد.",
                    "سرعت: برای بازی هر کارت فقط ۶ ثانیه وقت داری! هر دستی که یک کارت ۱۰ در آن باشد ۱ امتیاز اضافه دارد.",
                }
            },
        };
    }

    // ---------- Helpers ----------

    private static GameObject NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return go;
    }

    private static TMP_Text CloneText(TMP_Text template, Transform parent, string name)
    {
        GameObject copy = Object.Instantiate(template.gameObject, parent);
        copy.name = name;
        for (int i = copy.transform.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(copy.transform.GetChild(i).gameObject);
        }

        return copy.GetComponent<TMP_Text>();
    }

    private static void CopyImage(Image source, Image target)
    {
        if (source == null) return;
        target.sprite = source.sprite;
        target.type = source.type;
        target.color = source.color;
        target.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max,
        float left, float right, float top, float bottom)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static Sprite KnobSprite()
    {
        return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        if (parent.name == name) return parent;

        foreach (Transform child in parent)
        {
            Transform found = FindDeep(child, name);
            if (found != null) return found;
        }

        return null;
    }
}
