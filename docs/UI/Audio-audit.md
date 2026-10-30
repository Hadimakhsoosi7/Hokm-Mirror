# UI audio audit

Scope: authored Unity Button and AutoPanelAnimator definitions in Assets/_Scenes, Assets/_Assets and Assets/_Prefabs. Prefab instances and runtime listeners are not expanded; absence of a persistent audio listener is not proof a control was silent. Existing MainMenuButtons, FooterMenu, AutoPanelAnimator and currency feedback call UIAudioManager in code.

The common missing connection is click feedback for buttons with no explicit sound handler, including runtime action menus, profile/friends, donation packages and newly created alliance controls. UIAudioManager now observes eligible pointer/submit activation centrally for buttons, toggles and dropdowns. Slider/scrollbar dragging and input-field focus do not add click sounds. Existing UI sounds in the activation frame take priority, so no per-button listener or periodic hierarchy scan is needed. Disabled controls, blocked graphics, canceled touch and drag gestures do not trigger fallback feedback. Existing panel audio opt-outs are preserved. Programmatic panel activation without AutoPanelAnimator does not gain an invented panel sound.

Runtime validation still required on device for touch, keyboard submit, sound mute, scrolling, nested modals and interactions that already play a panel/swipe/currency sound.

Authored definitions: 878 buttons, 0 direct persistent manager references, 57 animated panels.

| Asset | Buttons | Explicit audio references | Animated panels |
|---|---:|---:|---:|
| Assets\_Scenes\GameScene - Copy.unity | 98 | 0 | 14 |
| Assets\_Scenes\LoginScene.unity | 7 | 0 | 2 |
| Assets\_Scenes\Menu.unity | 195 | 0 | 28 |
| Assets\_Assets\Prefabs\AvatarSelectionPrefab.prefab | 2 | 0 | 0 |
| Assets\_Assets\Prefabs\ChatComposer.prefab | 5 | 0 | 0 |
| Assets\_Assets\Prefabs\ClanBlackListPanel.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\ClanConfirmationPanel.prefab | 3 | 0 | 0 |
| Assets\_Assets\Prefabs\ClanMemberActionPanel.prefab | 3 | 0 | 0 |
| Assets\_Assets\Prefabs\ClanOptionsContextMenu.prefab | 3 | 0 | 0 |
| Assets\_Assets\Prefabs\ClanPanel.prefab | 8 | 0 | 0 |
| Assets\_Assets\Prefabs\ClanPlayerItem.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\ClanPlayerRequestItem.prefab | 3 | 0 | 0 |
| Assets\_Assets\Prefabs\ClanRequestsListPanel.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\ClanSearchResultListItem.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\CoinGiftSenderPrefab.prefab | 2 | 0 | 0 |
| Assets\_Assets\Prefabs\EditClanPanel 1.prefab | 6 | 0 | 1 |
| Assets\_Assets\Prefabs\EditClanPanel.prefab | 6 | 0 | 1 |
| Assets\_Assets\Prefabs\EditProfilePanel.prefab | 4 | 0 | 1 |
| Assets\_Assets\Prefabs\FriendRequestItem.prefab | 3 | 0 | 0 |
| Assets\_Assets\Prefabs\FriendsItem.prefab | 3 | 0 | 0 |
| Assets\_Assets\Prefabs\ItemUpgradePrefab.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\LeaderbordListItem-Default.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\NotifPrefab.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\PassRoadRewardGroupPanel.prefab | 2 | 0 | 0 |
| Assets\_Assets\Prefabs\PlayerSearchResultListItem.prefab | 3 | 0 | 0 |
| Assets\_Assets\Prefabs\ProfilePanel.prefab | 15 | 0 | 0 |
| Assets\_Assets\Prefabs\VoiceChatStartedMessage.prefab | 1 | 0 | 0 |
| Assets\_Assets\Resources\ChatEmojiKeyboard.prefab | 374 | 0 | 0 |
| Assets\_Assets\Resources\HokmClanDesigned.prefab | 32 | 0 | 1 |
| Assets\_Assets\Resources\HokmClanPlaceholder.prefab | 33 | 0 | 0 |
| Assets\_Assets\Prefabs\GamePlay\PlayerLeftUI.prefab | 3 | 0 | 0 |
| Assets\_Assets\Prefabs\GamePlay\VoiceChatAfterMatchMessage.prefab | 2 | 0 | 0 |
| Assets\_Assets\Prefabs\Panels\AfterDonationPanel.prefab | 1 | 0 | 1 |
| Assets\_Assets\Prefabs\Panels\AnnouncementPanel.prefab | 2 | 0 | 1 |
| Assets\_Assets\Prefabs\Panels\CoinPiggyBankPanel.prefab | 1 | 0 | 1 |
| Assets\_Assets\Prefabs\Panels\ComingSoonPanel.prefab | 2 | 0 | 1 |
| Assets\_Assets\Prefabs\Panels\DonateCoinPanel.prefab | 2 | 0 | 1 |
| Assets\_Assets\Prefabs\Panels\GiftPanel.prefab | 1 | 0 | 1 |
| Assets\_Assets\Prefabs\Panels\GiftPanelItem.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\Panels\ItemInfoAndUpgradePanel.prefab | 1 | 0 | 1 |
| Assets\_Assets\Prefabs\Panels\RateGamePanel.prefab | 7 | 0 | 1 |
| Assets\_Assets\Prefabs\Panels\SpecialOfferPanel.prefab | 2 | 0 | 1 |
| Assets\_Assets\Prefabs\StorePrefabs\Bundles\StoreBigBundleItem 1.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\StorePrefabs\Bundles\StoreMediumBundleItem 1.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\StorePrefabs\Bundles\StoreMediumBundleItem 2.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\StorePrefabs\Bundles\StoreSmallBundleItem 1.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\StorePrefabs\Bundles\StoreSmallBundleItem 2.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\StorePrefabs\Bundles\StoreSmallBundleItem 3.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\StorePrefabs\Cards\Store Card Pack 1.prefab | 3 | 0 | 0 |
| Assets\_Assets\Prefabs\StorePrefabs\Cards\Store Card Pack 2.prefab | 3 | 0 | 0 |
| Assets\_Assets\Prefabs\StorePrefabs\Cards\Store Card Pack 3.prefab | 3 | 0 | 0 |
| Assets\_Assets\Prefabs\StorePrefabs\Cards\Store Card Pack 4.prefab | 3 | 0 | 0 |
| Assets\_Assets\Prefabs\StorePrefabs\Cards\Store Card Pack 5.prefab | 3 | 0 | 0 |
| Assets\_Assets\Prefabs\StorePrefabs\Cards\Store Card Pack 6.prefab | 3 | 0 | 0 |
| Assets\_Assets\Prefabs\StorePrefabs\GoldPasses\Booster Pack Bronze.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\StorePrefabs\GoldPasses\Booster Pack Gold.prefab | 1 | 0 | 0 |
| Assets\_Assets\Prefabs\StorePrefabs\GoldPasses\Booster Pack Silver.prefab | 1 | 0 | 0 |
| Assets\_Prefabs\CardButton_0.prefab | 1 | 0 | 0 |
| Assets\_Prefabs\MessageContextMenu.prefab | 3 | 0 | 0 |
| Assets\_Prefabs\ShortMessage.prefab | 1 | 0 | 0 |
| Assets\_Prefabs\StickerItemPrefab.prefab | 1 | 0 | 0 |
| Assets\_Prefabs\Gacha\ChestPaymentConfirmation.prefab | 2 | 0 | 0 |

## Existing panel audio opt-outs (preserved)

- Assets\_Scenes\Menu.unity — LoadinPurchase

User-requested exceptions: no automatic clicks or panel sounds under ChatComposerView / ChatEmojiKeyboard; ClanMemberActionPanel has silent open/close without fallback clicks. DorehamiMenuUI and DorehamiMenuUI_2 use sounded AutoPanelAnimator transitions.
