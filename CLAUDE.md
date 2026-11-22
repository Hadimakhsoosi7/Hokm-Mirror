# Hokm — online Hokm card game (Unity 6000.3, URP, Android)

## Hard rules
- NEVER modify anything under `Assets/TetraSDK/` (third-party Tetra SDK). Read only, and only when needed.
- Keep both server copies under `ServerReference/`, outside `Assets/`, to prevent Unity from importing server files such as temporary DLLs that can cause assembly load errors.
- Use `ServerReference/HokmbazServer/` as a local copy for inspection. Place server change files and instructions in `ServerUpdates/`. The project owner applies them manually to the live server.
- Never edit `ServerReference/HokmbazServer/Data/*.db` or delete backups (`*.bak`, `Archive/`) without explicit permission.
- `GachaDevelopment/ServerScripts/GachaRuntime` is obsolete — do not use or install. Current gacha code: `GachaAdditive`.
- `ServerReference/BezanBahadorServer/` is a read-only reference for another game. Never modify it.
- Do not touch third-party asset folders (TextMesh Pro, RTLTMPro, LeanTween, EnhancedScroller, UI kits, Plugins, GooglePackages, GA-SDK).

## Where things are
- Client code: `Assets/_Scripts/` (one folder per feature: Shop, Clan, Gacha, Network, HokmGameSession, Core ...)
- Core game logic: `Assets/_Scripts/Core/` (Card, Deck, GamePhase, GameModeConfig)
- Networking with Tetra: `Assets/_Scripts/Network/`, `Assets/_Scripts/Client/`
- Feature docs: `docs/`, server change instructions: `ServerUpdates/*/README-fa.md`
- Persian text uses RTLTMPro + `Packages/com.hadimakhsoosi7.rtl-localization-studio` (RTL bridge in its `RTL/` folder).

## Working style
- Keep changes minimal and local to the feature; don't refactor unrelated code.
- Don't scan the whole project; ask which feature/file if unclear.
- The user speaks Persian; reply in Persian, keep code/comments in English.
- Be concise: short answers, no long explanations unless I ask "why".
