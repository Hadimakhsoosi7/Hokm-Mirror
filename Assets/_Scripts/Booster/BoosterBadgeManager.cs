using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

[Serializable]
public class BoosterBadgeUI
{
    public GameObject badgeContainer;
    public TextMeshProUGUI multiplierText;
}

public class BoosterBadgeManager : MonoBehaviour
{
    [Header("All Badges in Scene")]
    [SerializeField] private List<BoosterBadgeUI> badges = new List<BoosterBadgeUI>();

    private void OnEnable()
    {
        UpdateAllBadges();
        InvokeRepeating(nameof(UpdateAllBadges), 3f, 3f);
    }

    private void OnDisable()
    {
        CancelInvoke(nameof(UpdateAllBadges));
    }

    public void UpdateAllBadges()
    {
        try
        {
            var boosterData = Tetra.TetraServer.ClientFlexData["Booster"];

            DateTime expiryTime = boosterData["ExpiryTime"].asDatetimeDef(DateTime.MinValue);
            float multiplier = boosterData["Multiplier"].asFloatDef(1.0f);

            bool isBoosterActive = DateTime.UtcNow < expiryTime && multiplier > 1.0f;
            string textToShow = $"{multiplier:0.#}x";

            foreach (var badge in badges)
            {
                if (badge.badgeContainer != null)
                {
                    if (badge.badgeContainer.activeSelf != isBoosterActive)
                    {
                        badge.badgeContainer.SetActive(isBoosterActive);
                    }

                    if (isBoosterActive && badge.multiplierText != null)
                    {
                        if (badge.multiplierText.text != textToShow)
                        {
                            badge.multiplierText.text = textToShow;
                        }
                    }
                }
            }
        }
        catch (Exception e)
        {
            GameLog.LogWarning($"[BoosterBadge] Error updating badges, hiding them: {e.Message}");

            foreach (var badge in badges)
            {
                if (badge.badgeContainer != null)
                {
                    if (badge.badgeContainer.activeSelf)
                    {
                        badge.badgeContainer.SetActive(false);
                    }
                }
            }
        }
    }
}