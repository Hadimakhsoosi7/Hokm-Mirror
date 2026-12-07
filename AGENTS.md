# Hokm — Online Card Game (Unity 6000.3, URP, Android)

## 1. Hard Rules & Boundaries
- **NEVER modify** `Assets/TetraSDK/` or `Assets/TetraSDK.zip` (third-party Tetra SDK; read-only when strictly needed).
- **Server References:** Keep both copies under `ServerReference/`, outside `Assets/`, to prevent Unity from importing server files such as temporary DLLs that can cause assembly load errors.
- **Hokmbaz:** Treat `ServerReference/HokmbazServer/` as read-only. Edit canonical C# and metadata in `ServerUpdates/` directly by collection and entity group/name. Never create per-update copies. See `ServerUpdates/README.md` and `docs/ServerArchitecture-fa.md`. Include ignored local scripts when inspecting dependencies. Never stage secrets. Compare new snapshots in a separate directory and preserve local edits. The project owner applies them manually to the live server.
- **BezanBahador:** `ServerReference/BezanBahadorServer/` is a read-only reference. Never modify it.
- **Database & Backups:** Never edit `ServerReference/HokmbazServer/Data/*.db` or delete backups (`*.bak`, `Archive/`) without explicit permission.
- **Gacha:** `GachaDevelopment/ServerScripts/GachaRuntime` is obsolete. Active gacha system is `GachaAdditive` (`Assets/_Scripts/Gacha/`, `HokmGameSession.Gacha.cs`).
- **Third-Party Assets:** Do not touch `TextMesh Pro`, `RTLTMPro`, `LeanTween`, `EnhancedScroller`, UI kits, `Plugins`, `GooglePackages`, `GA-SDK-UNITY-master`.
- **Context Hygiene (Token Saving):** Do NOT read or scan `Library/`, `obj/`, `Logs/`, `Builds/`, `UserSettings/`, `.utmp/`, `RecoveryPreview/`, `*.csproj`, `*.zip`, or `*.bak`.

## 2. Project Architecture & Quick Map
All client gameplay and feature code lives under `Assets/_Scripts/` (organized by feature folder):

### Core Gameplay (`Assets/_Scripts/Core/`)
- **Cards & Tricks:** `Card.cs`, `Deck.cs`, `TrickManager.cs`, `RoundSimulator.cs`, `Player.cs`, `GamePhase.cs`
- **Modes & Configs:** `GameModes.cs`, `GameModeConfig.cs`, `HokmMatchConfig.cs`, `GameSceneBootstrap.cs`
- **Rules (`IGameRules.cs`):** `HokmRules.cs`, `ShelemRules.cs`, `TarneebRules.cs`, `ThunderRules.cs`, `TreasureRules.cs`, `UpsideRules.cs`, `CoupRules.cs`, `StandardTrickRules.cs`, `LiarsGame.cs`
- **Bot Policies (`IBotPolicy.cs`):** `HokmBotPolicy.cs`, `ShelemBotPolicy.cs`, `TarneebBotPolicy.cs`, `ThunderBotPolicy.cs`, `TreasureBotPolicy.cs`, `UpsideBotPolicy.cs`, `LiarsBotPolicy.cs`, `GenericBotPolicy.cs`, `SearchBotPolicy.cs`

### Active Match Session (`Assets/_Scripts/HokmGameSession/`)
`HokmGameSession` is split into **partial classes** by concern — edit only the relevant file:
- `HokmGameSession.cs` (core state & setup)
- `HokmGameSession.Play.cs` (trick/card play)
- `HokmGameSession.Rounds.cs` (round transitions & scoring)
- `HokmGameSession.Bidding.cs` / `HokmGameSession.Kitty.cs` (Shelem/Tarneeb bidding & kitty)
- `HokmGameSession.Bot.cs` / `HokmGameSession.SearchBot.cs` (bot turn execution & matchmaking bots)
- `HokmGameSession.CatchUp.cs` / `HokmGameSession.Desync.cs` (reconnect, state sync, catch-up budget)
- `HokmGameSession.Timer.cs` (turn timers)
- `HokmGameSession.Liars.cs` / `HokmGameSession.Gacha.cs` / `HokmGameSession.Tutorial.cs`

### In-Game UI (`Assets/_Scripts/HokmUIManager/`)
- Split into modular logic components: `DealAndTurnUILogic.cs`, `TrumpUILogic.cs`, `BiddingUILogic.cs`, `ShelemKittyUILogic.cs`, `ShelemScoreUILogic.cs`, `MatchResultUILogic.cs`, `PlayerProfileUILogic.cs`, `SystemAndChatUILogic.cs`, `HokmAfkOverlayUI.cs`, `TableBackgroundManager.cs`, plus mode-specific UI (`ThunderUILogic.cs`, `TreasureUILogic.cs`, `UpsideUILogic.cs`).

### Networking & Meta Features (`Assets/_Scripts/`)
- **Networking:** `Network/` (`LoginManager.cs`, `MatchmakingManager.cs`, `ConnectionMonitor.cs`)
- **Economy & Profile:** `Client/` (`CurrencyManager.cs`, `DailyRewardManager.cs`, `ProfileManager.cs`), `Shop/`, `SkinShop/`, `Gacha/`, `Chest/`, `Booster/`, `GoldenPath/`, `SpecialOfferPanel/`, `TablesConfig/`
- **Social & Competitive:** `Clan/`, `Friends/`, `FriendlyMatch/`, `LeaderBoard/`, `Chat/`, `QuickChat/`, `Stickers/`, `VoiceChat/`, `Throwable/`, `Inbox/`, `Donation/`
- **Mode-Specific Folders:** `Shelem/`, `Liars/`, `Palace/`, `ModeTutorial/`, `ReDeal/`
- **Localization & RTL:** Persian text uses `RTLTMPro` + `Packages/com.hadimakhsoosi7.rtl-localization-studio` (RTL bridge in its `RTL/` folder).
- **Docs & Checklists:** Feature docs in `docs/*-fa.md` (e.g., `AddGameMode-fa.md`, `NewModes-Checklist-fa.md`, `LiarsMode-fa.md`, `Palace-fa.md`, `SearchBots-fa.md`) and `GameplayTasks-fa.md`.

## 3. Working Style & Token Efficiency
- **Minimal & Targeted:** Keep changes minimal and strictly local to the requested feature. Do not refactor unrelated code.
- **No Blind Scanning:** Use the map above to jump directly to the target file instead of running broad project searches. If the target feature/file is ambiguous, ask the user first.
- **Language:** Reply to the user in **Persian (فارسی)**, concisely and without fluff. Keep all C# code, identifiers, and code comments in **English**.
