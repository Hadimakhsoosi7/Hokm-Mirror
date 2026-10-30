> Superseded: use ClanAccess/README.md and ClanAccess/EntityCode.cs.txt. Do not install the GachaInventory patch for the selected approach.

# Alliance trophy projection — no login hook

The source for the engine's native Clan.Join implementation is not in this workspace. This patch uses the existing engine API; it does not change Clan.Join or OnUserOnline.

## Apply in the server panel

Open Entity Manager, choose group `Manager`, entity `GachaInventory`, and open its Code/Script editor. Keep a copy of the existing code. If it matches the provided runtime version, use `Deployment/GachaInventory.EntityCode.cs.txt` as the replacement. If the live code has newer edits, merge only these changes:

1. Add the `SyncClanTrophy(User u)` helper directly above `SetWallet`.
2. Replace `SetWallet` with the provided method. It validates the values, writes the authoritative wallet, and synchronizes the server Trophy resource.
3. At the end of `Load(User u)`, before `return s`, add `SyncClanTrophy(u);`, after validation and recovery. This repairs old accounts on their next economy state read, without requiring reconnect. The helper skips unchanged values.

Keep `GlobalConfig > Clan.ScoreResourceName` equal to `Trophy`. Leave `RuntimeEvents.UserActivity`, `OnUserOnline`, and `ClanCode` unchanged. Compile/save the entity using the server's script editor. Test an existing account by requesting `Manager>GachaInventory.GetState` before attempting to join an alliance; normal inventory/menu loading also invokes this operation. No client-supplied trophy value is accepted.

Existing accounts are repaired when the economy state is loaded, not at deployment time. An administrative bulk backfill is not included. Other custom writers that directly edit Profile Trophy must use the same projection when committing; audit them before enabling unrelated legacy economy scripts.

## Optional offline preparation

`Build-ClanTrophySetup.ps1 -InputDatabase <current Setup.db> -OutputDatabase <new Setup.db>` patches only the matching SetWallet/Load fragments in `Entity/Manager>GachaInventory`, preserving other script edits. It never edits the source database and refuses an existing output. Do not deploy an output from a failed run. Use a database from the current server, not the sample database, for a real deployment.

## Validation

Compiled the full replacement against the bundled TetraGameServerEngine.dll. Passed 360 behavioral checks, including old-account repair, idempotent reads, win/loss projection, and existing economy recovery tests. Tested the database patch against Setup.staged.20261019-134916.db and confirmed exactly one changed document: Entity/Manager>GachaInventory. GlobalConfig and login hooks remained unchanged. No live server was modified; live save/reload behavior and online join tests remain to be verified.
