# AutoTrader

![AutoTrader banner](images/AutoTraderWarsails.png)

Your party trades for you. One option in town sells and buys, and you stay fast.

- Sells and buys in one step, with a report of what happened and why
- Optional: trade on each town entry (no town menu option then). Villages keep the menu option
- Won't sell below what you paid while a nearby town pays more
- Handles mounts and pack animals with your party speed in mind
- Food and wages come first; quest items stay safe

This is a fork of [AutoTrader](https://github.com/Eskalior/BannerlordAutoTrader) by Eskalior for Mount & Blade II: Bannerlord, MIT licensed like the
original ([LICENSE.txt](LICENSE.txt)). Module id and folder are `AutoTraderSpeed`; do not enable it together with
the original. Fork maintained by GitHub user `SchattenwolfMods`.

## Requirements

- Mount & Blade II: Bannerlord v1.5.7 (`SubModule.xml` depends on `Native` v1.5.7).
- Harmony (`Bannerlord.Harmony`) and ButterLib (`Bannerlord.ButterLib`), which MCM needs.
- UIExtenderEx, module `Bannerlord.UIExtenderEx`: adds the "Trade report" button to the trade screen.
- Mod Configuration Menu (MCM) v5, module `Bannerlord.MBOptionScreen`. All settings live there.
- A single-player campaign (the module is single-player only).

## What this fork adds

Each item links to its spec, which has the details and the acceptance results.

- **Only prices you know** (always on): trade decisions, the report's nearby
  prices, sell offers and the workshop comparison use only the game's trade rumours plus the market you are in. The
  report shows how long a price stays valid; without a known price the item value applies. Villages and livestock
  never appear in rumours, so livestock is judged by its item value: none is bought for resale, and the herd is only filled when cheap. Off = live prices of all
  towns in range, as before.
- **Quest goods protection**: goods a running quest asks for are not sold or moved to the warehouse
  ("ProtectQuestGoods" in the fine-tuning file). Quest rewards and goods you are meant to sell on are excluded.
  [SPEC-QUEST-GOODS](docs/SPEC-QUEST-GOODS.md), [SPEC-QUEST-EXCLUSIONS](docs/SPEC-QUEST-EXCLUSIONS.md).
- **Warehouse** in towns your clan owns (the town stash): by default it only stores what the merchant cannot afford;
  daily sales and caravan pickup are opt-in. Mounts and pack animals in the stash are never sold or loaded, and nothing
  is while any quest cannot be read. They also leave locked and quest items, smithing materials (unless "Sell
  smithing materials" is on), the inputs of your workshops in that town and whatever a trade run would keep.
- **No sale below purchase price** while a nearby town pays more ("Never sell below purchase price",
  with a margin setting); [SPEC-LOSS-FLOOR](docs/SPEC-LOSS-FLOOR.md).
- **Buy order by profit per scarce resource**: purpose-driven buys (riding mounts, hardwood) come first, then
  resale goods ranked by profit per gold or per cargo weight. [SPEC-BUY-RANKING](docs/SPEC-BUY-RANKING.md).
- **Buy-back buffer**: a percentage band that stops the mod from buying livestock, spare mounts or hardwood
  in one run and selling them again in the next. Nothing is stored in the savegame.
  [SPEC-BUDGET-DAMPING](docs/SPEC-BUDGET-DAMPING.md).
- **Speed- and upgrade-aware animal trading**: keeps spare mounts for foot soldiers and for pending troop
  upgrades, and enough pack animals for the cargo. Land only; at sea it has no effect.
  [Details](AutoTrader/src/SpeedTrading/README.md), [SPEC-MOUNT-LOGIC-DOCS](docs/SPEC-MOUNT-LOGIC-DOCS.md).
- **War Sails cargo weight**: with "Cargo basis = Fleet cargo only (War Sails)" the carried weight counts
  animals by their at-sea weight. Custom profiles work as MCM presets (see below).
  [SPEC-WARSAILS-CARGO](docs/SPEC-WARSAILS-CARGO.md). Under that basis the trader buys no riding mounts or
  pack animals (at sea they only add weight); livestock is ranked and checked with its sea weight.
  [SPEC-SEA-ANIMALS](docs/SPEC-SEA-ANIMALS.md).
- **Smelt fodder stops at the need**: smeltable weapons are bought only until stock plus the hardwood the
  carried weapons would yield reaches the target. [SPEC-SMELT-FODDER-CAP](docs/SPEC-SMELT-FODDER-CAP.md).
- **Adjustable profit taking**: in the trade-rumours mode a bought good sells once it fetches the set
  percentage over its purchase price ("Take profit at", default 125 %). [SPEC-PROFIT-TAKING](docs/SPEC-PROFIT-TAKING.md).
- **Minimum resale profit**: a stack is only bought for resale if it should earn at least a floor in total
  ("MinResaleProfitGold": 25 gold by default, plus an optional percent of your gold that is off by default;
  the larger floor counts, 0 and 0 turn the rule off), so single cheap units no longer produce a trade report.
  Upgrading players get this rule with a 25-gold floor. [SPEC-MIN-RESALE-PROFIT](docs/SPEC-MIN-RESALE-PROFIT.md).
- **The herd stays**: livestock within the herd room is not sold for price while the trader buys livestock
  or "Livestock" in the menu is "Keep herd as food". [SPEC-HERD-KEEP](docs/SPEC-HERD-KEEP.md).
- **Trade report on demand**: after "Automatically trade wares" at most one chat line of up to 90 characters sums up the run (units sold
  and bought and the trade result without animal purchases; gold invested in animals is named in the net gold hover text of the report and
  in AutoTrader.log); the full report
  (bought, sold, kept, with reasons) opens with the "Trade report" button of the trade screen, in any town or
  village trade screen, and with the "Trade report" entry of the town menu once there is a report (runs on town
  entry or while waiting open no trade screen). While the run's own trade screen is still open, the
  report already lists that run with a note that it is applied with Done (Cancel discards it). "OpenTradeReportAfterRun" in the fine-tuning file opens it after each run
  (off by default). [SPEC-REPORT-ON-DEMAND](docs/SPEC-REPORT-ON-DEMAND.md), [SPEC-TRADE-REPORT-UI](docs/SPEC-TRADE-REPORT-UI.md).
- **Gold reserve, so automation cannot bankrupt you**: E is your clan's daily expenses, I its daily running income
  (caravans, workshops, fiefs, mercenary pay; own trading does not count). Automatic purchases, the food top-up
  included, only spend gold above the reserve R (buying the grain reserve itself, or other food while no grain is on
  sale, keeps only the "Expense reserve" part). R is the larger of "Reserve for uncovered expenses" days (default 7) of the expenses
  income does not cover and "Expense reserve" days (default 3) of all expenses, plus the gold the game still takes once to
  fill up caravans, clan parties and garrisons that are below 5000 (kept in full, not counted as a daily expense), plus
  the cost of the grain missing for the grain reserve. Without any income no riding horses, hardwood, smelting weapons or equipment are bought
  automatically (buying by hand works as before). The cash floor C is the narrower figure: "Expense reserve" days of
  expenses plus the missing grain. If your gold is below C after the normal sales, goods you hold (price too low, held
  for a better market) are sold, smallest relative loss first, until you have twice C; the report ("Sold to cover
  wages") says what went and what it cost. With "Resupply" on, food ranks first below three days of food and may then
  use the whole gold (with it off, no food is bought for the cash floor and food buying is as before). Switch the
  selling off with "SellHeldGoodsWhenShort" in the fine-tuning file (on by default); the food rules follow "Resupply".
  Other mods can read R through `AutoTrader.CashFloorApi.CurrentCashFloorGold`.
  Save note: the trade report history is now saved in a new format. Older saves load fine, and removing the mod
  stays safe, but downgrading to an earlier version of this mod empties the trade report history.
  [SPEC-CASH-FLOOR](docs/SPEC-CASH-FLOOR.md).
- **Grain is the food basis**: the party always keeps a grain reserve of a few days ("Grain reserve (days)", Supplies,
  default 5). "Restock food automatically" buys grain, the cheapest food, up to that reserve in every gold band, and while your
  gold is comfortable tops all food up to "Food days (top-up)" (cheapest first, grain first). The reserve is a floor
  that is never undercut; grain above it is an ordinary trade good. Other food is ordinary resale, but never sold if
  that would leave the party with less than the reserve days of food. While your gold is comfortable, no food at all
  is sold if that would leave less than the "Food days (top-up)". A town without grain gets one exception: a small stopgap of other
  food, cheapest first, and only up to the shortfall. The gold reserve holds back the gold for the missing grain days,
  the trade report summary shows "Grain reserve (days)", and the report rows say when the reserve was bought or a
  stopgap was needed. Save note: the trade report history format changed again; older saves load fine, but
  downgrading empties the history. [SPEC-GRAIN-RESERVE](docs/SPEC-GRAIN-RESERVE.md).
- **German translation** of the MCM page and the on-screen messages (the game language selects it).
  [SPEC-LOCALIZATION-DE](docs/SPEC-LOCALIZATION-DE.md).

## Installation

Download this fork from [Nexus Mods](https://www.nexusmods.com/mountandblade2bannerlord/mods/15811). It is not
on the public Steam Workshop yet; the Workshop page linked below belongs to the original AutoTrader. To build from
source instead:

1. Install the MSBuild toolchain with the .NET Framework 4.8 targeting pack (for example Visual Studio or
   the Visual Studio Build Tools), the game, and MCM v5 and UIExtenderEx from the Steam Workshop (the build
   references `MCMv5.dll` and `Bannerlord.UIExtenderEx.dll`, see `McmBinPath` and `UixBinPath` in
   `AutoTrader/Directory.Build.props`; both can be set in `paths.props.user`, and the build stops with a
   message when the UIExtenderEx DLL is missing).
2. Clone this repository and copy `AutoTrader/paths.props.user.template` to `AutoTrader/paths.props.user`.
   Set `BannerlordPath` to your Bannerlord install folder. Without that file the build tries a few default
   Steam library locations.
3. Build `AutoTrader/src/AutoTrader.csproj` (old-style project, platform x64) with MSBuild, for example
   `msbuild AutoTrader/src/AutoTrader.csproj /p:Configuration=Release /p:Platform=x64`.
4. The post-build step copies the module into `<game>\Modules\AutoTraderSpeed` (DLL, `SubModule.xml`,
   `ModuleData`). Enable "AutoTrader" in the launcher.

Further setup notes: [CONTRIBUTING.md](CONTRIBUTING.md). To get the original mod instead:
[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=2875660601),
[Nexus Mods](https://www.nexusmods.com/mountandblade2bannerlord/mods/135).

## Configuration

Open Mod Options (MCM) and pick "AutoTrader". The page holds the eleven everyday choices, in three groups:

- **Trade:** Trade automatically when entering a town (off by default; hides the town menu option while on),
  Trade goods, Sell weapons, Armor, Expense reserve (days), Reserve for uncovered expenses (days).
- **Supplies and animals:** Food days (top-up), Hardwood supply, Mount management, Livestock.
- **Warehouse:** Warehouse.

The two reserve settings decide what purchases leave untouched; other mods can read the resulting reserve
(`AutoTrader.CashFloorApi.CurrentCashFloorGold`). "Expense reserve" is the setting formerly called "Keep wages"; a
stored value is kept.

All other values are in a text file, created once at the first start:
`%USERPROFILE%\Documents\Mount and Blade II Bannerlord\Configs\SchattenwolfMods\AutoTraderSpeed.json`.
Every line in it is commented out; remove the two slashes to change a value, then restart the game.
`Vorlagen\AutoTraderSpeed.json` next to it always lists every key with its current default. Values you had
changed in the menu of an older version are taken over once. If the file cannot be read, the chat says so
and nothing is sold or bought for resale until it is fixed; food is still restocked. If the menu file of an older
version cannot be read, the takeover waits: repair or delete `Vorlagen\AutoTraderSpeed.mcm-alt.json` (the copy of
that file), then restart. If no copy could be made, the chat names `AutoTraderSpeed.takeover-pending`; delete that file
to go on with the values in the menu. A German translation is included.

## Custom profiles

AutoTrader does not have its own profile system; its menu settings live in Mod Configuration Menu (MCM).
Profiles cover the menu settings only, not the fine-tuning file.

- The active values are stored globally, not in a savegame: one file per mod under
  `%USERPROFILE%\Documents\Mount and Blade II Bannerlord\Configs\ModSettings\Global\AutoTraderSpeed\`.
  They apply to every save.
- Per-save profiles are not offered, so nothing about the settings is written into your savegames.
- AutoTrader adds no "save profile" button of its own, and MCM has none either: its Mod Options page can pick
  a preset but cannot save one. A custom profile is a small JSON file you create by hand.

To make your own profile as an MCM preset:

1. Create the folder `%USERPROFILE%\Documents\Mount and Blade II Bannerlord\Configs\ModSettings\Presets\AutoTraderSpeed_v3\`
   if it does not exist (`AutoTraderSpeed_v3` is the settings id; this is not the folder with the
   active-values file above).
2. Put a `.json` file in it, for example [`example-profile.json`](docs/examples/example-profile.json):

   ```json
   {
     "Id": "example-profile",
     "Name": "Example profile",
     "Settings": {
       "GoodsMode": 1,
       "KeepWages": 7,
       "TradeOnTownEntry": true
     }
   }
   ```

   Give every preset file its own `Id`; `Name` is what the dropdown shows. Under `Settings` list the options
   by their property name (the keys in the active-values file `AutoTraderSpeed_v3.json`). Numbers are written
   as numbers, on/off options as `true`/`false`, a dropdown option as the position of the entry in its list,
   counted from 0 (`"GoodsMode": 1` is the second entry, "Sell only"). Options you leave out are set
   to their default when the preset is chosen, not kept as they are (MCM starts from a fresh settings object).
3. MCM reads this folder for the presets of AutoTrader, so the preset should show up in the preset
   dropdown of its page in Mod Options (restart the game if it does not).

## Logging

AutoTrader writes a short log so a play session can be checked afterwards: `Documents\Mount and Blade II Bannerlord\Configs\AutoTrader.log`
(the previous session stays as `AutoTrader.previous.log`; each file is capped at 20 MB).

- **Proof log** (on by default in a source build, off in the public release package; "ProofLog" in the fine-tuning file): one short line per trade, held good, cash floor decision, daily summary and
  click in the trade report window, plus the mod version and all settings at the start of each game. It contains no user name and
  does not slow trading down. Errors are always logged, whatever the switches say.
- **Debug logging** (off by default, "DebugMode" in the fine-tuning file): the verbose trace of every filter check. It slows trading down; switch it on only to track down a problem.

The line formats are listed in [docs/SPEC-GRAIN-RESERVE.md](docs/SPEC-GRAIN-RESERVE.md#proof-log).

## Tests

Unit tests for the engine-free logic need no game install: `dotnet test tests/SpeedTradingTests/SpeedTradingTests.csproj`.
Scenarios that run inside a real campaign on a separate test rig are described in
[tests/InGame/README.md](tests/InGame/README.md). A structure review snapshot is kept in
[docs/REVIEW.md](docs/REVIEW.md).

## Contributing

Contributions are welcome! Please see [CONTRIBUTING.md](CONTRIBUTING.md) for detailed setup instructions.
The build steps are under Installation above.

## License

MIT License - see [LICENSE.txt](LICENSE.txt) for details.