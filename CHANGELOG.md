# Changelog

## [Unreleased]

## [2.1.0]

**Good to know before updating**

- The options menu has 11 settings instead of 60. All other values are in
  `Configs\SchattenwolfMods\AutoTraderSpeed.json`; values you had changed are carried over once. If that file cannot be
  read, selling and buying for resale stop until you fix it.
- Automatic buying now keeps a gold reserve for your clan's expenses; only food may dip into it. Without any income it
  buys no riding horses, hardwood, smelting weapons or equipment.
- "Keep wages (days)" is now "Expense reserve (days)" and covers all clan expenses. When gold falls short of it, held
  goods are sold, even at a loss.
- Other towns now count only with prices your party has heard as rumours (this cannot be switched off). Livestock is no
  longer bought for resale.
- Removed: the four presets and the "Fixed thresholds" price mode.

**New**

- Food is restocked while you wait in a town.

**Better**

- Fewer and shorter chat messages.
- Cleaner trade report with values before and after the run.

**Fixed**

- Large parties reach their food days target.
- Food is no longer sold and bought back in the same visit.
- Mounts are kept for the troop you actually upgrade to; pack animal capacity includes your perks.
- Food restock skips locked items. Gear you would not sell is no longer bought for resale.
- Charcoal you carry counts towards the hardwood target.

## [2.0.1]

- Fixed: large trade reports could make a saved game unloadable ("A problem occured while trying to load the saved game").
  The saved report history now has a size limit. If it is reached, the oldest reports are not saved; a single very large
  report is saved without its nearby prices and, if still too large, with fewer lines.
- The saved workshop data has the same size limit.
- Fixed: the "never visited" placeholder for a workshop no longer starts the 7-day hold, so the first plan after a visit is not postponed.
- This update does not repair a save that already fails to load. Load an earlier save instead.
