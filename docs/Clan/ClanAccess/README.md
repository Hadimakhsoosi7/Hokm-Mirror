# Manager > ClanAccess — server installation

Create or edit a normal client-visible Entity in group `Manager`, named exactly `ClanAccess`. Replace its complete Code/Script with `EntityCode.cs.txt`. Do not paste Tests.cs.txt. Add these properties:

| Name | Type | Initial value |
|---|---|---|
| Enabled | Bool | True |
| MinLevel | Int | 2 |
| CreateCostCoin | Int | 2000 |
| ClosedMessage | String | بخش اتحاد به‌زودی در دسترس قرار می‌گیرد. |

Compile and save the entity, reload it using the server panel's normal workflow, and reconnect clients if the entity is new/not in their entity list. Install the updated Unity client as well. Keep `Clan.ScoreResourceName = Trophy`. No changes to ClanActivity, UserActivity, GachaInventory or the engine DLL are required. Retired GachaInventory patches in ../Deployment must not be installed.

## Behavior

GetStatus returns server policy, the level computed from authoritative ProfileFlexData.Progress.XP, and the current fee. The formula matches ProgressManager: level = floor((sqrt(1 + XP / 12.5) - 1) / 2) + 1. Level 2 starts at XP 100. Prepare rejects disabled access or insufficient level and projects authoritative Trophy to the legacy resource. The updated client's native Clan requests are preceded by Prepare. The section displays a blocking notice while loading, offline, closed, or level-locked. Settings are refreshed every 15 seconds and before the creation confirmation. The overlay is AllianceAccessPanel in ClanMenuView, with optional authored AllianceAccessText binding.

Create accepts RequestId and alliance attributes, with a quoted cost used solely to detect price changes. It reads the real cost and wallet on the server. Under the economy's shared lock it validates policy and membership, records a receipt, and deducts Coin; it then calls the native CreateNewClan API from the authenticated user's core session. A definite native rejection refunds the exact charged fee. A successful request can be replayed with the same ID without another charge. Concurrent/ambiguous requests cannot debit again. InsufficientCoin does not create a receipt or an alliance. The client refreshes its wallet, opens NotEnoughCurrencyManager, exchanges Cash for Coin through the existing server economy, and retries the same creation request after a successful exchange. There is no client wallet deduction.

Changing the fee while a confirmation is open returns PriceChanged without charging; reconfirm using the updated fee. Setting Enabled=False returns the configured ClosedMessage. Raising MinLevel locks the UI for accounts below the new threshold; it does not eject existing members. These are live settings, not client constants.

## Receipts and interrupted requests

A receipt is stored in the user's ServerFlexData.ClanAccess.CreateReceipt. Reserving, Debited or Refunding after a server interruption are intentionally not auto-refunded or automatically retried: the native create outcome and durable wallet state cannot be assumed. An administrator must inspect the account's alliance, wallet and receipt and resolve it once. This is a journal, not a cross-database atomic transaction. Never clear an unresolved receipt blindly, which could permit a duplicate charge or incorrect refund. Created/Refunded are completed states.

## Concrete enforcement limit of this engine

The native Clan.CreateClan / Clan.Join / messaging endpoints still exist. The updated client uses paid Create and server Prepare, but this Entity cannot globally disable or intercept those legacy endpoints. Thus fee, level and shutdown checks are enforced by ClanAccess, not universally by every native endpoint or old client. Global enforcement requires an existing server-side request filtering facility or engine support to disable/restrict legacy routes. No such configurable facility was found in the supplied DLL. Do not treat client UI locking as that missing server-wide control.

## Validation and deployment checks

The entity was compiled against the actual engine using its default reference set (engine + Newtonsoft; no added MongoDB reference). 37 behavioral checks passed, covering debit-before-create, replay, insufficient funds, level-2 boundary, shutdown, stale fee, native failure refund, concurrent calls and ambiguous failure. The Unity client compiled with zero errors. No live server was changed.

After installation test: XP 99 vs 100, 1999 vs 2000 Coin, changing the fee, Cash conversion and retry, double taps, private/public creation, deliberate native rejection/refund, closed/reopened section and policy refresh. Confirm that receipts/wallet survive a server restart and manually reconcile interrupted states before production use.

Run `Verify.ps1` from this directory to reproduce engine compilation and the behavioral suite.
