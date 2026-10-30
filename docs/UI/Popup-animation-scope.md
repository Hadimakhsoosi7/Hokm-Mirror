# Explicit popup animation coverage

Popup controllers opt in through AutoPanelAnimator.OpenPopup/ClosePopup. OpenPopup adds an animator and its required CanvasGroup when missing; existing animation types, durations, sound choices and mute flags remain authored. No hierarchy-wide name scan or automatic animation of all panels is used.

FooterMenu, SocialFooterUI, root shop/home/clan/cosmetics/social pages, friends/social embedded tabs, voice room content, game HUD, chat composers/keyboards and AllianceAccessPanel are excluded. VoiceLobbyMenu changes only premiumPurchasePanel. ChatRoomUI changes only the floating globalChatMenuUI. PalaceInventoryView changes only its separate upgrade popup, not the inventory footer page. FriendlyMatchUIManager also opts DorehamiMenuUI/createJoinPanel and DorehamiMenuUI_2/lobbyPanel into sounded open/close animations, per explicit user request. Other footer/navigation roots remain excluded.

User close actions animate. Startup resets, logout/access revocation, scene teardown, and ProfilePanelUI.CloseImmediately for donation handoff remain immediate. Repeated ClosePanel calls are ignored while closing; a requested reopen cancels the outstanding close animation. Disable cancels outstanding tweens. Close events on Menu scene's ThankyouPanel, BackToActiveTable and AccountRecoveryTimer were also changed from raw SetActive(false) to the animator's ClosePanel, with missing serialized components added.

| Controller | Popup references |
|---|---|
| Assets\_Scripts\FirstTimeAvatarPopup.cs | `avatarPanel` |
| Assets\_Scripts\AnnouncementPanel\AnnouncementUI.cs | `newsPanel` |
| Assets\_Scripts\Avatar\AvatarSelectionPanel.cs | `targetPanel` |
| Assets\_Scripts\Booster\BoosterStatusUI.cs | `popupPanel` |
| Assets\_Scripts\Chat\ChatRoomUI.cs | `globalChatMenuUI` |
| Assets\_Scripts\Chat\MessageContextMenuUI.cs | `popupPanel` |
| Assets\_Scripts\Clan\ClanContextMenuView.cs | `gameObject` |
| Assets\_Scripts\Clan\ClanMenuView.cs | `BlacklistPanel`, `ConfirmationPanel`, `ContextPanel`, `FormPanel`, `MembersPanel`, `RequestsPanel` |
| Assets\_Scripts\Client\NotEnoughCurrencyManager.cs | `goToStorePanel`, `payWithCashPanel` |
| Assets\_Scripts\Client\ProfilePanelUI.cs | `editProfilePanel`, `profilePanel` |
| Assets\_Scripts\Donation\DonationPanelUI.cs | `mainPanel`, `successPanel` |
| Assets\_Scripts\Donation\GiftInboxPanelUI.cs | `panel` |
| Assets\_Scripts\FriendlyMatch\FriendlyMatchUIManager.cs | `lockedWarningPanel`, `resumeRoomPanel` |
| Assets\_Scripts\Gacha\MenuChestFlow.cs | `panel` |
| Assets\_Scripts\Gacha\PalaceInventoryView.cs | `panel` |
| Assets\_Scripts\GoldenPath\GoldenPathUI.cs | `buyPassPopupPanel` |
| Assets\_Scripts\LeaderBoard\LeaderboardUI.cs | `panel` |
| Assets\_Scripts\News\NewsPanelUI.cs | `newsPanel` |
| Assets\_Scripts\Profile\EditProfilePanelUI.cs | `avatarSelectionPanel`, `buyPremiumPanel`, `editProfilePanel` |
| Assets\_Scripts\Rate\RateManager.cs | `profileEditPanel`, `ratePanel`, `thankYouPanel` |
| Assets\_Scripts\SettingsPanel\SettingsPanel.cs | `panel`, `supportPanel`, `targetPanel` |
| Assets\_Scripts\SMSManager\AccountRecoveryUI.cs | `timerPanel` |
| Assets\_Scripts\SMSManager\ChatPhoneRegistrationPopup.cs | `popupRoot` |
| Assets\_Scripts\UI\ComingSoonController.cs | `comingSoonPanel` |
| Assets\_Scripts\UI\DailyRewardUI.cs | `rewardPanel` |
| Assets\_Scripts\VoiceChat\MatchVoiceController.cs | `paywallPanel` |
| Assets\_Scripts\VoiceChat\VoiceLobbyMenu.cs | `premiumPurchasePanel` |

Validation: client compilation and whitespace checks pass. Visual/touch validation in Unity Play Mode remains outstanding; check close/reopen, modal transitions, backdrop clicks, donation handoff, native input focus, and unchanged footer navigation.

Sound exceptions: composer controls and their emoji/sticker keyboard do not emit automatic click or panel feedback. ClanMemberActionPanel retains animations but has playSounds=False; its open/close also suppress automatic fallback clicks. Friendly-game panels explicitly retain panel sounds.
