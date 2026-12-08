# Rewarded coin card
The first row of the gold shop spans all columns and is one normal product row high.
CompleteFrame.png contains the complete card with no WATCH AD button or Remaining caption.
WatchAdButton.png is an independent button sprite. Remaining is TextMeshPro text.

The existing project has no ad SDK configured. Attach a MonoBehaviour implementing
IShopRewardedAdProvider to GoHomeRewardedAdController.adProvider on the menu controller.
Return true to ShowRewarded's callback only for a verified completed rewarded ad, on Unity's main thread.
Cancellation, failure and unavailable ads do not grant coins or consume a daily view.
The service grants five coins, permits two completed views per local calendar day,
ignores duplicate completion callbacks, and saves reward and quota together in level progress.

# Rewarded random booster card
The first row of the booster shop spans both columns and is one normal product row high.
The approved CompleteFrame.png contains the intact frame, small booster/ad illustration, stars and +1 mystery icon.
WATCH AD is a separate movable button using the shared button sprite; Remaining is a separate editable TMP caption.
Both controls reveal complete opaque cream when moved or hidden.
Remaining has Auto Size disabled. Saved font/position edits survive initialization.

GoHomeRewardedAdController.WatchBooster uses the same IShopRewardedAdProvider as the coin offer.
Only a verified completed ad grants exactly one randomly chosen Swap, Upgrade, Rotate or Freeze.
All four types have equal probability when inventory has space. Counts update through BoosterInventory
and persist across Replay and app restarts. The shop briefly identifies the awarded booster.
There are two completed booster views per local calendar day, separate from the coin quota.
Cancellation, failure, unavailable ads and repeated completion callbacks do not add a reward or spend a view.
Busy state is shared by both offers to prevent overlapping ad requests.
No ad SDK is assigned in the current project. An unavailable ad shows AD NOT READY and gives nothing.
