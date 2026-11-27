# Cash history in ClientFlexData

For cumulative earnings and spending by category and delivery amounts by order, see [the Cash Summary update](CashSummary/README-fa.md).

The server appends each actual cash balance change to `ClientFlexData["CashHistory"]["Recent"]`. This field is a compact JSON array with at most 10 entries, oldest first. Every entry has `utc`, `before`, `after`, and `reason`.

`ClientFlexData["Resource"]["CashChange"]` retains only the most recent change for compatibility. It is not the 10-entry history.

Before each write to `ClientFlexData["Resource"]["Cash"]`, call the updated `RecordCashChange(user, before, after, reason)` helper in the same server code path. The helper appends to the array, trims it to 10 entries, and updates `Resource/CashChange`. The client no longer appends history, so one server action creates one entry even if the client syncs later.

The complete server package is `CashHistory/setup.db`, built by `CashHistory/Build-Setup.ps1`. For manually updated servers, replace the `RecordCashChange` helper in all 12 affected entities and the `AddPurchaseCash` helper in `GlobalConfig/StoreManager.PaymentCode`; do not replace an independently edited live DB with the package without merging those edits.

The history cannot show a purchase that never changed cash. A complete payment audit needs a separate server-side order record and grant result.
