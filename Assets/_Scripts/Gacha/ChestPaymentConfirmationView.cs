using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ChestPaymentConfirmationView : MonoBehaviour
{
    [SerializeField] private TMP_Text titleLabel, descriptionLabel, priceLabel;
    [SerializeField] private Button confirmButton, cancelButton;

    public void Configure(int cost, bool parallel, Action confirm, Action cancel)
    {
        titleLabel.text = parallel ? "شروع هم‌زمان؟" : "همین حالا باز شود؟";
        descriptionLabel.text = parallel ? "تایمر دوم برای همین صندوق فعال می‌شود" : "زمان انتظار این صندوق حذف می‌شود";
        priceLabel.text = cost.ToString();
        bool submitted = false;
        bool recorded = false;
        void Report(string action) => AnalyticsManager.Track("chest_interaction",
            new { schema_v = 2, action, cost, kind = parallel ? "parallel" : "speedup" });
        Report("confirm_view");
        confirmButton.onClick.RemoveAllListeners();
        confirmButton.onClick.AddListener(() =>
        {
            if (submitted) return;
            if (GachaService.IsBusy || GachaService.HasPendingOperation) return;
            submitted = true;
            if (!recorded) Report("confirm");
            recorded = true;
            confirmButton.interactable = false;
            confirm();
        });
        cancelButton.onClick.RemoveAllListeners();
        cancelButton.onClick.AddListener(() =>
        {
            if (!recorded) Report("cancel");
            recorded = true;
            cancel();
        });
    }
}
