# Changelog

## [Unreleased]

- The menu has 11 settings instead of 60. All other values are in `Configs\SchattenwolfMods\AutoTraderSpeed.json`; values you had changed are taken over once. A file that cannot be read stops all selling and all buying for resale until it is fixed; food is still restocked. A damaged menu file of an older version is taken over once its copy is repaired or deleted; if no copy could be made, delete `AutoTraderSpeed.takeover-pending` to go on with the values in the menu.
- Changed: automatic purchases can no longer bankrupt you. Everything but the grain reserve (and other food while no grain is on sale) only spends gold above a reserve based on your clan's daily expenses and income: 7 days of the expenses your income does not cover (new setting "Reserve for uncovered expenses (days)"), at least 3 days of all expenses, plus the one-off gold still due to fill up your caravans, clan parties and garrisons, plus the missing grain. "Keep wages (days)" is now "Expense reserve (days)"; your value is kept. Without income (caravans, workshops, fiefs, mercenary pay) no riding horses, hardwood, smelting weapons or equipment are bought automatically. The sale of held goods when gold runs short now counts clan expenses instead of troop wages only. Other mods reading `CashFloorApi.CurrentCashFloorGold` now get this reserve.
- Removed: the four built-in presets, the "Fixed thresholds" price mode and switching "Only prices you know" off.
- Fewer chat messages; warehouse sales are summed up in one line per game day.
- The trade report summary shows net gold, realised profit and speed; the unit price column and the corner close button are gone.
- Fixed: while waiting in a town, other food is now bought at once when the grain sells out or gets too dear. Before, this waited for the next try a day later.
- Fixed: while your gold is comfortable, food is no longer sold below the food days target. Before, it was sold and then bought back, often dearer, in the same town.
- Fixed: large parties can now reach the food days target. The grain limit was raised only to what the grain reserve needs, so the top-up stopped early.
- Fixed: a party with less than three days of food now buys food for the reserve from the gold kept for wages. Before, it bought nothing when its gold covered the food but not the wages.
- Storing goods in the warehouse no longer leaves the party with less food than the food days target.
- Fixed: weapons and armour are no longer bought for resale when selling them is switched off, or above the tier the trader may sell. Such gear only piled up.
- Fixed: mounts kept back for troop upgrades now follow the troop you upgrade to, as the game does. Before, war mounts could be sold although an upgrade needed them, and kept although none did.
- Fixed: ordinary horses that pending troop upgrades need are no longer sold as spare mounts, as far as the herd has room for them. While your gold is not comfortable they are sold as before, so the gold is there for food.
- Fixed: charcoal you carry counts towards the hardwood target, so no extra wood is bought for it.
- Fixed: the finest ingot, which is never refined further, no longer raises the hardwood target.
- A failed run puts one line in the chat instead of the full stack trace, which is now written to AutoTrader.log.
- Chat messages are shorter: each is one line of at most 90 characters and carries no error text. Details are in the trade report and in AutoTrader.log.
- Trade report: values before and after the run stand side by side next to the money figures, the window uses three font sizes and is only as high as its rows.
- Fixed: the carrying capacity of pack animals includes your perks, so fewer pack animals are kept or bought for the same cargo.
- Fixed: the automatic food restock leaves locked items on the market.
- Locked food stacks are not counted as food on sale. If you lock grain only to protect it from being sold, no grain is restocked either, and stand-in food is bought instead.
- Fixed: the "Minimalist (sell loot only)" preset no longer buys hardwood.
- Food while waiting in a town: with "Restock food automatically" on, the party is checked every game hour and food is bought when it runs low (below 7 days with the default settings). Only the food reserve is bought, nothing is sold. If the market cannot supply you, one message says so.
- New setting "Only prices you know" (on by default): other towns count only with the prices your party has heard as trade rumours, and the report shows how long each stays valid. Without a known price the item value applies and the report says so. Livestock never appears in rumours, so it is judged by its item value: none is bought for resale, and the herd is only filled when cheap. Switch it off for the previous behaviour.
- Buttons keep their native proportions: the inventory report button is 64 high, the run arrows are larger and the three tabs have the left, centre and right shapes.
- Trade report: item pictures are no longer squashed, rows are higher, and the window border no longer has a black band. The list shows whole rows only; the window is a little higher.
- Trade report: the summary and the goods table sit on framed panels, and every table row has its own row plate.

## [2.0.1]

- Fixed: large trade reports could make a saved game unloadable ("A problem occured while trying to load the saved game").
  The saved report history now has a size limit. If it is reached, the oldest reports are not saved; a single very large
  report is saved without its nearby prices and, if still too large, with fewer lines.
- The saved workshop data has the same size limit.
- Fixed: the "never visited" placeholder for a workshop no longer starts the 7-day hold, so the first plan after a visit is not postponed.
- This update does not repair a save that already fails to load. Load an earlier save instead.
