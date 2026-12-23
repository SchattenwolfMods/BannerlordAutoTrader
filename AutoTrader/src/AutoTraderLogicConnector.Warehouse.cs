using AutoTrader.Trading;
using AutoTrader.Warehouse;
using AutoTrader.Warsails;
using Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Inventory;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Workshops;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace AutoTrader
{
    // Part of AutoTraderLogicConnector: Warehouse.
    partial class AutoTraderLogicConnector
    {
        /// <summary>True while trading in a town owned by the player clan.</summary>
        public bool IsInOwnedTown()
        {
            Settlement settlement = Settlement.CurrentSettlement;
            return settlement != null && settlement.IsTown && settlement.OwnerClan == Clan.PlayerClan;
        }

        /// <summary>Items currently held in this settlement's warehouse (the vanilla stash).</summary>
        public int GetStashItemCount()
        {
            Settlement settlement = Settlement.CurrentSettlement;
            if (settlement == null || settlement.Stash == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < settlement.Stash.Count; i++)
            {
                count += settlement.Stash[i].Amount;
            }
            return count;
        }

        private string _shownQuestWarning;

        /// <summary>
        /// Which stacks of this town's warehouse consignment and caravans may sell now, see
        /// <see cref="WarehouseSaleRules"/>. Quests, locks and workshops are read once for the whole walk.
        /// </summary>
        public Func<ItemRosterElement, bool> CreateWarehouseSaleFilter(Settlement settlement)
        {
            RefreshQuestDemands();
            // A trade run skips only a broken quest; the warehouse sells unattended, so it then keeps everything.
            string questWarning = QuestReadFailure
                ?? (_questDemands.ReadError == null ? null : QuestReadWarning(_questDemands.ReadError));
            bool questsUnreadable = questWarning != null;
            if (questsUnreadable)
            {
                // A broken quest stays broken: on screen once per game day, not once per town and caravan.
                string shownKey = (int)CampaignTime.Now.ToDays + "|" + questWarning;
                if (shownKey != _shownQuestWarning)
                {
                    _shownQuestWarning = shownKey;
                    AutoTraderHelpers.PrintMessage(questWarning);
                }
                AutoTraderHelpers.LogMessage(" - [warehouse] quests unreadable, nothing is sold or loaded from " + settlement.Name);
            }
            List<string> locks = GetLocks();
            HashSet<ItemCategory> workshopInputs = OwnWorkshopInputs(settlement);
            FilterSettings filter = BuildFilterSettings();
            int tier = SellGate.SellUpToTier(AutoTraderConfig.MatchEquipmentToHeroesValue,
                AutoTraderConfig.WeaponsArmorTierValue, GetBestEquippedTier());
            // Only the gear figures count here, the party stock and animal figures stay zero.
            SellSettings sell = new SellSettings(tier, AutoTraderConfig.KeepSmeltingValue, false, 0, 0, 0,
                false, false, 0, 0, 0, 0.0, 0, 0, false);

            return element =>
            {
                ItemObject item = element.EquipmentElement.Item;
                if (item == null || element.Amount <= 0)
                {
                    return false;
                }

                bool isHorse = AutoTraderHelpers.IsHorse(item);
                ItemView view = new ItemView(
                    settlement.Town.GetItemPrice(element.EquipmentElement, MobileParty.MainParty, true),
                    element.Amount,
                    (int)item.Tier + 1,
                    AutoTraderHelpers.IsArmor(item),
                    AutoTraderHelpers.IsWeapon(item),
                    item.IsCraftedByPlayer,
                    0,
                    item == DefaultItems.HardWood,
                    isHorse,
                    isHorse && item.HorseComponent.IsPackAnimal,
                    isHorse && item.HorseComponent.IsMount && item.ItemCategory == DefaultItemCategories.WarHorse,
                    isHorse && item.HorseComponent.IsMount && item.ItemCategory == DefaultItemCategories.NobleHorse,
                    AutoTraderHelpers.IsConsumable(item),
                    item == DefaultItems.Grain,
                    AutoTraderHelpers.IsLivestock(item));

                return WarehouseSaleRules.MayLeave(BuildFilterItem(element, IsLocked(element.EquipmentElement, locks), false),
                    filter, view, sell, workshopInputs.Contains(item.ItemCategory), questsUnreadable);
            };
        }

        // Vanilla workshops take their inputs by item category, so every item of an input category counts.
        private static HashSet<ItemCategory> OwnWorkshopInputs(Settlement settlement)
        {
            var inputs = new HashSet<ItemCategory>();
            foreach (Workshop workshop in Hero.MainHero.OwnedWorkshops)
            {
                if (workshop.Settlement != settlement || workshop.WorkshopType == null)
                {
                    continue;
                }
                foreach (WorkshopType.Production production in workshop.WorkshopType.Productions)
                {
                    foreach (var input in production.Inputs)
                    {
                        inputs.Add(input.Item1);
                    }
                }
            }
            return inputs;
        }

        /// <summary>
        /// Moves the remaining stack with this stack key from the party into this town's
        /// warehouse (the vanilla stash) and returns how many units were stored. A food stack moves only as
        /// many units as <paramref name="foodLeavable"/> (isGrain, stack units) allows, so the grain reserve
        /// and the food target are never undercut; everything else moves whole. Quest items are never stored: the stash is filled
        /// directly, past InventoryLogic, which would refuse them.
        /// </summary>
        public int DepositItemToStash(string stackKey, Func<bool, int, int> foodLeavable, out string itemName)
        {
            itemName = null;
            Settlement settlement = Settlement.CurrentSettlement;
            if (settlement == null || settlement.Stash == null)
            {
                return 0;
            }

            ItemRoster partyRoster = PartyBase.MainParty.ItemRoster;
            for (int i = 0; i < partyRoster.Count; i++)
            {
                ItemRosterElement element = partyRoster[i];
                ItemObject item = element.EquipmentElement.Item;
                if (item == null || GetStackKey(element) != stackKey)
                {
                    continue;
                }

                int amount = element.Amount;
                if (amount <= 0 || element.EquipmentElement.IsQuestItem)
                {
                    AutoTraderHelpers.PrintDebugMessage(" - [warehouse] quest item kept, not stored");
                    return 0;
                }

                if (AutoTraderHelpers.IsConsumable(item))
                {
                    amount = Math.Min(amount, Math.Max(0, foodLeavable(item == DefaultItems.Grain, amount)));
                    if (amount <= 0)
                    {
                        AutoTraderHelpers.PrintDebugMessage(" - [warehouse] food reserve kept, not stored");
                        return 0;
                    }
                }

                if (!LivestockTrade.MayStash(AutoTraderHelpers.IsLivestock(item)))
                {
                    AutoTraderHelpers.PrintDebugMessage(" - [warehouse] livestock is never stored");
                    return 0;
                }

                itemName = item.Name.ToString();

                EquipmentElement stored = element.EquipmentElement;
                settlement.Stash.AddToCounts(stored, amount);
                partyRoster.AddToCounts(stored, -amount);
                if (_screenDeposits != null)
                {
                    _screenDeposits.Ledger.Record(new StashDeposit(settlement.Stash, stored, itemName), amount);
                }
                AutoTraderHelpers.PrintDebugMessage(" - [warehouse] stored " + amount + "x " + itemName);
                return amount;
            }
            return 0;
        }

        /// <summary>
        /// Units this screen's run put into the warehouse and that are still stored: not taken back by a
        /// Reset/Cancel, or deliberately left there (see <see cref="TradeScreenDeposits"/>).
        /// </summary>
        public int GetDepositedUnits()
        {
            return _screenDeposits == null ? 0 : _screenDeposits.StoredUnits;
        }

        // The deposit bypasses InventoryLogic, which on Reset/Cancel restores the party roster from its
        // opening snapshot (the stored goods come back to the party) and knows nothing of the stash. Without
        // an undo the goods would be in both. The ledger hands each deposit out once, so pressing Reset again
        // or opening the screen later cannot undo anything twice. Chosen over deferring the stash move to
        // Done: the screen, the cargo weight and the report show the real state at once and nothing is
        // pending if the screen closes without the Done path.
        //
        // One instance per trade screen: it owns the ledger, the opening snapshot and the subscription, so the
        // handler never reads connector fields that a later screen could have replaced.
        private sealed class TradeScreenDeposits
        {
            private readonly InventoryLogic _logic;
            private readonly InventoryLogic.AfterResetDelegate _handler;
            // The screen's opening snapshot of the party roster; a different object at Reset means a new
            // snapshot was taken (InventoryLogic.SlaughterItem and DonateItem do that).
            private IReadOnlyList<ItemRosterElement> _openingPartySnapshot;
            private int _keptUnits;

            public readonly DepositLedger<StashDeposit> Ledger = new DepositLedger<StashDeposit>();

            public TradeScreenDeposits(InventoryLogic logic)
            {
                _logic = logic;
                _openingPartySnapshot = logic.GetElementsInInitialRoster(InventoryLogic.InventorySide.PlayerInventory);
                _handler = OnReset;
            }

            /// <summary>Units still stored: recorded and not undone, plus those kept or that could not be taken back.</summary>
            public int StoredUnits { get { return Ledger.Units + _keptUnits; } }

            public void Attach()
            {
                _logic.AfterReset += _handler;
            }

            /// <summary>Called when the screen closes: no further Reset can reach this state.</summary>
            public void Detach()
            {
                _logic.AfterReset -= _handler;
                _openingPartySnapshot = null;
            }

            private void OnReset(InventoryLogic logic, bool fromCancel)
            {
                try
                {
                    Undo(logic);
                }
                catch (Exception e)
                {
                    AutoTraderHelpers.LogError("AutoTraderLogicConnector.Warehouse.OnReset", e);
                    // Never interrupt vanilla's reset path.
                    AutoTraderHelpers.PrintDebugMessage("ERROR: undoing the warehouse deposits failed: " + e);
                }
            }

            private void Undo(InventoryLogic logic)
            {
                if (Ledger.Units == 0)
                {
                    return;
                }

                bool snapshotUnchanged = _openingPartySnapshot != null
                    && ReferenceEquals(logic.GetElementsInInitialRoster(InventoryLogic.InventorySide.PlayerInventory), _openingPartySnapshot);
                int undone = 0;
                int kept = 0;
                int failed = 0;
                foreach (KeyValuePair<StashDeposit, int> entry in Ledger.TakeAll())
                {
                    // Per entry, so one failure does not drop the rest.
                    try
                    {
                        StashDeposit deposit = entry.Key;
                        int index = deposit.Stash.FindIndexOfElement(deposit.Element);
                        int inStash = index < 0 ? DepositUndoPlanner.Missing : deposit.Stash.GetElementCopyAtIndex(index).Amount;
                        UndoStep step = DepositUndoPlanner.Plan(snapshotUnchanged, entry.Value, inStash);
                        if (step.Return > 0)
                        {
                            deposit.Stash.AddToCounts(deposit.Element, -step.Return);
                            undone += step.Return;
                            AutoTraderHelpers.PrintDebugMessage(" - [warehouse] undone " + step.Return + "x " + deposit.ItemName + " (back in the party by Reset)");
                        }
                        kept += step.Kept;
                        failed += step.Shortfall;
                    }
                    catch (Exception e)
                    {
                        AutoTraderHelpers.LogError("AutoTraderLogicConnector.Warehouse.Undo", e);
                        failed += entry.Value;
                        AutoTraderHelpers.PrintDebugMessage("ERROR: undoing a warehouse deposit failed: " + e);
                    }
                }

                if (kept > 0)
                {
                    AutoTraderHelpers.PrintDebugMessage(" - [warehouse] kept " + kept + " stored units: the screen took a new snapshot after the run");
                }
                AutoTraderHelpers.PrintDebugMessage(" - [warehouse] undone " + undone + " units in total");
                // Goods that stayed in the stash are still stored: the trade report counts them.
                _keptUnits += kept + failed;
                if (failed > 0)
                {
                    AutoTraderHelpers.PrintMessage(
                        new TextObject("{=AutoTrader_Msg_WarehouseUndoFailed}Warehouse: {COUNT} stored items could not be taken back out of the warehouse after the reset, so they may now be in your party and in the warehouse. Check them under Keep, Open stash.")
                            .SetTextVariable("COUNT", failed.ToString()).ToString());
                }
            }
        }

        private sealed class StashDeposit
        {
            public readonly ItemRoster Stash;
            public readonly EquipmentElement Element;
            public readonly string ItemName;

            public StashDeposit(ItemRoster stash, EquipmentElement element, string itemName)
            {
                Stash = stash;
                Element = element;
                ItemName = itemName;
            }
        }

    }
}
