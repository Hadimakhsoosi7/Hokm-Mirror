using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using RTLTMPro;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hokm.UI
{
    public sealed class ReferralUI : MonoBehaviour
    {
        [SerializeField] private GameObject friendsPrefab, codePrefab, rowPrefab;
        [SerializeField] private Sprite cashIcon, chestIcon;
        [SerializeField] private MenuChestFlow chestFlow;

        private const string Body = "Panel_BG/SubPanel_BG";
        private const string InstallUrl = "http://cafebazaar.ir/app/?id=Com.awringames.Hokmbaz&ref=share";
        private static readonly string[] Ordinals =
            { "اولین", "دومین", "سومین", "چهارمین", "پنجمین", "ششمین", "هفتمین", "هشتمین", "نهمین", "دهمین" };
        private GameObject popup;
        [SerializeField] private Transform root;
        private Transform content;
        private RTLTextMeshPro message, code, count, instructions;
        private Image copyIcon;
        private TMP_InputField input;
        private Button submit, copy, share;
        private JObject status, preview;
        private bool enteringCode, busy;
        private int request;
        private readonly List<Transform> rows = new();

        public event System.Action InviteeClaimed;

        public void OpenFriendsPanel() => Open(false);
        public void OpenCodePanel() => Open(true);

        private void Awake()
        {
            var template = codePrefab.transform.Find(Body + "/SubmitBTN").GetComponent<Button>();
            AddButton(template, "ReferralFriendsBTN", "دعوت دوستان", .515f, false);
            AddButton(template, "ReferralCodeBTN", "کد معرف", .047f, true);
        }

        private void AddButton(Button template, string id, string label, float left, bool redeem)
        {
            var button = Instantiate(template, transform);
            button.name = id;
            var rect = (RectTransform)button.transform;
            rect.anchorMin = new Vector2(left, .92f);
            rect.anchorMax = new Vector2(left + .438f, .995f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            button.GetComponentInChildren<RTLTextMeshPro>().text = label;
            button.onClick.AddListener(() => Open(redeem));
        }

        private void Open(bool redeem)
        {
            if (!root) root = transform.root;
            if (popup) Destroy(popup);
            rows.Clear();
            enteringCode = redeem;
            popup = Instantiate(redeem ? codePrefab : friendsPrefab, root);
            popup.name = redeem ? codePrefab.name : friendsPrefab.name;
            var body = popup.transform.Find(Body);
            if (redeem)
            {
                input = body.Find("ReferralCodeInput").GetComponent<TMP_InputField>();
                input.characterLimit = 33;
                input.lineType = TMP_InputField.LineType.SingleLine;
                input.text = "";
                submit = body.Find("SubmitBTN").GetComponent<Button>();
                submit.onClick.AddListener(Submit);
                message = body.Find("ErrorTXT").GetComponent<RTLTextMeshPro>();
                message.gameObject.SetActive(true);
            }
            else
            {
                instructions = body.Find("InviteBanner/InstructionsTXT").GetComponent<RTLTextMeshPro>();
                message = Instantiate(instructions, instructions.transform.parent);
                message.name = "ReferralStatusTXT";
                message.textWrappingMode = TextWrappingModes.Normal;
                var details = body.Find("ReferralDetails");
                code = details.Find("ReferralCode/ReferralCodeTXT").GetComponent<RTLTextMeshPro>();
                count = details.Find("InviteCountTXT").GetComponent<RTLTextMeshPro>();
                var box = details.Find("ReferralCode");
                var iconButton = box.Find("CopyBTN").GetComponent<Button>();
                iconButton.enabled = false;
                box.GetComponent<Image>().raycastTarget = true;
                copy = box.gameObject.AddComponent<Button>();
                copy.targetGraphic = iconButton.targetGraphic;
                copyIcon = iconButton.transform.Find("CopyIcon").GetComponent<Image>();
                share = body.Find("InviteBTN").GetComponent<Button>();
                copy.onClick.AddListener(CopyCode);
                share.onClick.AddListener(Share);
                content = body.Find("RewardsScrollView").GetComponent<ScrollRect>().content;
                foreach (Transform preview in content) preview.gameObject.SetActive(false);
            }
            AutoPanelAnimator.OpenPopup(popup, true);
            Load();
        }

        private bool Current(int id) => this && popup && popup.activeSelf && request == id;

        private void Load()
        {
            int id = ++request;
            if (!enteringCode) code.text = count.text = "";
            ClearRows();
            status = null;
            preview = null;
            busy = true;
            Render("در حال دریافت اطلاعات…");
            ReferralClient.GetRewardPreview(data =>
            {
                if (!Current(id) || status != null || data == null) return;
                preview = data;
                if (!enteringCode) ShowRows(data);
                Render();
            });
            ReferralClient.GetStatus(data =>
            {
                if (!Current(id)) return;
                int steps = (int?)data["ActiveSteps"] ?? -1;
                if (steps < 0 || !(data["Rewards"] is JArray rewards) || rewards.Count < steps ||
                    string.IsNullOrEmpty((string)data["MyCode"]))
                {
                    Fail(id, "InvalidReferralResponse");
                    return;
                }
                status = data;
                if (!enteringCode && (rows.Count != steps || !JToken.DeepEquals(preview?["Rewards"], rewards)))
                    ShowRows(data);
                busy = false;
                Render();
            }, error => Fail(id, error));
        }

        private void ClearRows()
        {
            foreach (var row in rows)
            {
                row.gameObject.SetActive(false);
                Destroy(row.gameObject);
            }
            rows.Clear();
        }

        private void ShowRows(JObject data)
        {
            ClearRows();
            int steps = (int)data["ActiveSteps"];
            for (int i = 0; i < steps; i++)
            {
                int step = i + 1;
                var item = Instantiate(rowPrefab, content).transform;
                item.Find("Locked").gameObject.SetActive(false);
                item.Find("Claimed").gameObject.SetActive(false);
                item.Find("Claimable").gameObject.SetActive(false);
                item.Find("Claimable/ClaimBTN").GetComponent<Button>().onClick.AddListener(() => Claim(step));
                string ordinal = i < Ordinals.Length ? Ordinals[i] : PersianDigits(step.ToString()) + "‌امین";
                item.Find("MilestoneTXT").GetComponent<RTLTextMeshPro>().text = $"جایزه {ordinal} دعوت";
                SetReward(item.Find("RewardFrame"), data["Rewards"][i]);
                rows.Add(item);
            }
        }

        private static string Amount(JToken value) =>
            ((int?)value ?? 0).ToString("N0", CultureInfo.InvariantCulture);

        private static string PersianDigits(string text)
        {
            for (int digit = 0; digit < 10; digit++)
                text = text.Replace((char)('0' + digit), (char)('۰' + digit));
            return text.Replace(',', '٬');
        }

        private void Render(string notice = null)
        {
            if (status == null && preview != null)
            {
                string state = busy ? "در حال بررسی حساب…" : "وضعیت حساب در دسترس نیست.";
                notice = $"حداقل سطح {preview["MinLevel"]}، جایزهٔ ثبت کد {Amount(preview["InviteeCoins"])} سکه\n{state}";
            }
            int level = (int?)status?["MinLevel"] ?? 0;
            int steps = (int?)status?["ActiveSteps"] ?? 0;
            int accepted = (int?)status?["AcceptedCount"] ?? 0;
            bool eligible = steps > 0 && (int?)status?["MyLevel"] >= level;
            string coins = Amount(status?["InviteeCoins"]);
            string condition = steps == 0 ? "دعوت دوستان فعلاً غیرفعال است." :
                $"هر دو بازیکن باید به سطح {level} برسند. دعوت‌کننده باید زودتر بازی را نصب کرده باشد.";

            if (enteringCode)
            {
                string inviter = (string)status?["InviterCode"];
                bool bound = !string.IsNullOrEmpty(inviter);
                bool claimed = (bool?)status?["InviteeRewardClaimed"] == true;
                if (bound) input.SetTextWithoutNotify(inviter);
                input.interactable = !busy && eligible && !bound;
                submit.interactable = !busy && !claimed && (status == null || bound || eligible);
                submit.GetComponentInChildren<RTLTextMeshPro>().text = busy ? "صبر کن…" :
                    status == null ? "تلاش مجدد" : claimed ? "دریافت شد" : bound ? "دریافت جایزه" : "ثبت کد";
                message.color = notice != null && !busy ? new Color(.8f, .1f, .08f) : new Color(.32f, .16f, .06f);
                message.text = notice ?? (claimed ? "جایزهٔ کد معرف را دریافت کرده‌ای." :
                    bound ? $"کد ثبت شد. جایزه‌ات را بگیر، {coins} سکه" :
                    eligible ? $"با ثبت کد یک دوست قدیمی‌تر، {coins} سکه بگیر. کد قابل تغییر نیست." : condition);
                return;
            }

            copy.interactable = status != null;
            share.interactable = !busy && eligible && accepted < steps;
            share.transform.Find("InviteTXT").GetComponent<RTLTextMeshPro>().text =
                status == null && !busy ? "تلاش مجدد" : "دعوت دوستان";
            if (status == null) share.interactable = !busy;
            bool showInstructions = status != null && notice == null && eligible && accepted < steps;
            instructions.gameObject.SetActive(showInstructions);
            message.gameObject.SetActive(!showInstructions);
            if (!showInstructions)
                message.text = notice ?? (steps > 0 && accepted >= steps ? "ظرفیت دعوت‌هایت\nتکمیل شده است." : condition);
            if (status == null) return;
            code.text = (string)status["MyCode"];
            count.text = PersianDigits($"{accepted} از {steps}");
            string claimedSteps = (string)status["ClaimedSteps"] ?? ",";
            for (int i = 0; i < steps; i++)
            {
                int step = i + 1;
                var row = rows[i];
                bool taken = claimedSteps.Contains($",{step},");
                row.Find("Locked").gameObject.SetActive(!taken && step > accepted);
                row.Find("Claimed").gameObject.SetActive(taken);
                row.Find("Claimable").gameObject.SetActive(!taken && step <= accepted);
                row.Find("Claimable/ClaimBTN").GetComponent<Button>().interactable = !busy;
            }
        }

        private void SetReward(Transform frame, JToken reward)
        {
            var icon = frame.Find("RewardIcon").GetComponent<Image>();
            var label = frame.Find("RewardTXT").GetComponent<RTLTextMeshPro>();
            icon.preserveAspect = true;
            switch ((string)reward["Kind"])
            {
                case "Coin":
                    label.text = "×" + PersianDigits(Amount(reward["Amount"]));
                    break;
                case "Cash":
                    icon.sprite = cashIcon;
                    label.text = "×" + PersianDigits(Amount(reward["Amount"]));
                    break;
                case "Avatar":
                    icon.sprite = AvatarManager.Instance ? AvatarManager.Instance.GetAvatarSprite((string)reward["Id"]) : null;
                    label.text = "آواتار";
                    break;
                case "MagicalOwnedCards":
                    icon.sprite = chestIcon;
                    label.text = "صندوق جادویی";
                    break;
                default:
                    icon.sprite = null;
                    label.text = "جایزه";
                    break;
            }
            icon.enabled = icon.sprite != null;
        }

        private void CopyCode()
        {
            if (status == null) return;
            GUIUtility.systemCopyBuffer = (string)status["MyCode"];
            var icon = copyIcon;
            var check = rowPrefab.transform.Find("Claimed/Checkmark").GetComponent<Image>();
            icon.overrideSprite = check.sprite;
            icon.color = new Color(.1f, .5f, .08f);
            LeanTween.cancel(icon.gameObject);
            LeanTween.delayedCall(icon.gameObject, 1.5f, () =>
            {
                if (!icon) return;
                icon.overrideSprite = null;
                icon.color = Color.white;
            }).setIgnoreTimeScale(true);
        }

        private void Share()
        {
            if (status == null) { Load(); return; }
            string invitation = $"حکم باز\nاز طریق این لینک بازی رو نصب کن 📲\n{InstallUrl}\n\n" +
                $"این کد معرف من توی بازیه:\n{status["MyCode"]}\n\n" +
                "بعد از نصب، توی بخش دوستان کد رو وارد کن تا جایزه‌تو بگیری 💯\n" +
                "یادت نره یه دست بازی کنی تا منم جایزه‌مو بگیرم ✅";
#if UNITY_ANDROID && !UNITY_EDITOR
            new NativeShare().SetSubject("حکم باز").SetText(invitation).Share();
#else
            GUIUtility.systemCopyBuffer = invitation;
#endif
        }

        private void Submit()
        {
            if (busy) return;
            if (status == null) { Load(); return; }
            if (!string.IsNullOrEmpty((string)status["InviterCode"])) { Claim(0); return; }
            string value = input.text.Trim().TrimStart('#');
            for (int digit = 0; digit < 10; digit++)
                value = value.Replace((char)('۰' + digit), (char)('0' + digit))
                             .Replace((char)('٠' + digit), (char)('0' + digit));
            if (value.Length == 0 || value.Length > 32) { Render(Error("InvalidCode")); return; }
            int id = ++request;
            busy = true;
            Render("در حال ثبت کد…");
            ReferralClient.Redeem(value, result =>
            {
                if (!Current(id)) return;
                status["InviterCode"] = (string)result["InviterCode"];
                busy = false;
                Claim(0);
            }, error => Fail(id, error));
        }

        private void Claim(int step)
        {
            if (busy || status == null) return;
            int id = ++request;
            busy = true;
            Render("در حال دریافت جایزه…");
            void Complete(JObject receipt)
            {
                CurrencyManager.Refresh();
                var chest = receipt["ChestContents"] as JObject;
                if (chest != null) GachaService.Refresh();
                if (!Current(id)) return;
                busy = false;
                if (step == 0)
                {
                    status["InviteeRewardClaimed"] = true;
                    InviteeClaimed?.Invoke();
                    status["InviteeCoins"] = receipt["Amount"];
                }
                else status["ClaimedSteps"] = (string)status["ClaimedSteps"] + step + ",";
                Render();
                if (step == 0) message.text = $"{Amount(receipt["Amount"])} سکه دریافت کردی.";
                else if (receipt["Reward"] is JObject reward)
                {
                    instructions.gameObject.SetActive(false);
                    message.gameObject.SetActive(true);
                    message.text = (string)reward["Kind"] switch
                    {
                        "Coin" => $"{Amount(reward["Amount"])} سکه دریافت کردی.",
                        "Cash" => $"{Amount(reward["Amount"])} اسکناس دریافت کردی.",
                        "Avatar" => "آواتار به مجموعه‌ات اضافه شد.",
                        _ => "جایزه را دریافت کردی."
                    };
                    LeanTween.delayedCall(popup, 2f, () =>
                    {
                        if (Current(id)) Render();
                    }).setIgnoreTimeScale(true);
                }
                if (chest != null && chestFlow) chestFlow.ShowGoldenPathReward(chest, "Magical", root);
            }
            if (step == 0) ReferralClient.ClaimInviteeReward(Complete, error => Fail(id, error));
            else ReferralClient.ClaimStep(step, Complete, error => Fail(id, error));
        }

        private void Fail(int id, string error)
        {
            if (!Current(id)) return;
            if (status != null && (error == "AlreadyClaimed" || error == "AlreadyInvited" ||
                error == "StepLocked" || error == "NoInviter" || error == "ReferralDisabled"))
            {
                if (error == "AlreadyClaimed")
                {
                    CurrencyManager.Refresh();
                    if (!enteringCode) GachaService.Refresh();
                }
                Load();
                return;
            }
            busy = false;
            Render(Error(error));
        }

        private static string Error(string error) => error switch
        {
            "InvalidCode" => "کد معرف معتبر نیست.",
            "SelfReferral" => "نمی‌توانی کد خودت را وارد کنی.",
            "LevelRequired" => "هنوز هر دو بازیکن به سطح لازم نرسیده‌اید.",
            "InstallOrderInvalid" => "معرف باید زودتر از تو بازی را نصب کرده باشد.",
            "InviterFull" => "ظرفیت دعوت این دوست تکمیل شده است.",
            "ReferralDisabled" => "دعوت دوستان فعلاً غیرفعال است.",
            "GachaLocked" => "برای دریافت صندوق، ابتدا قصر را باز کن.",
            "NoOwnedPalaceItems" => "ابتدا یک آیتم در قصر به دست بیاور.",
            "WalletLimit" => "ظرفیت کیف پولت تکمیل شده است.",
            "ReferralOffline" or "ReferralTransportError" => "اتصال اینترنت را بررسی کن و دوباره تلاش کن.",
            _ => "درخواست انجام نشد. دوباره تلاش کن."
        };
    }
}
