using AutoTrader.Trading;
using AutoTrader.Warehouse;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>What consignment and caravan loading may take out of the warehouse.</summary>
    public class WarehouseSaleRulesTests
    {
        private static FilterItem Stored(bool locked = false, bool smithing = false, bool horse = false, bool armor = false,
            bool weapon = false, bool livestock = false, bool goods = true, bool food = false, string quest = null)
        {
            return new FilterItem(5, locked, false, smithing, horse, armor, weapon, livestock, goods, food, quest);
        }

        // Every category toggle on, speed-aware mounts, smithing materials kept.
        private static FilterSettings Filter(bool sellSmithing = false, bool sellGoods = true, bool sellWeapons = true)
        {
            return new FilterSettings(sellSmithing, true, false, true, sellWeapons, false, true, sellGoods, true);
        }

        private static ItemView View(int price = 100, int tier = 1, bool armor = false, bool weapon = false,
            bool crafted = false, bool horse = false, bool pack = false, bool noble = false)
        {
            return new ItemView(price, 5, tier, armor, weapon, crafted, 0, false, horse, pack, false, noble, false, false, false);
        }

        private static SellSettings Sell()
        {
            return new SellSettings(2, true, false, 0, 0, 0, true, false, 2000, 0, 0, 0.0, 0, 0, false);
        }

        private static bool MayLeave(FilterItem item, FilterSettings filter, ItemView view, bool workshopInput = false,
            bool questsUnreadable = false)
        {
            return WarehouseSaleRules.MayLeave(item, filter, view, Sell(), workshopInput, questsUnreadable);
        }

        [Fact]
        public void PlainTradeGood_IsSold()
        {
            Assert.True(MayLeave(Stored(), Filter(), View()));
        }

        [Fact]
        public void SmithingMaterial_StaysUnlessSellingItIsOn()
        {
            Assert.False(MayLeave(Stored(smithing: true), Filter(), View()));
            Assert.True(MayLeave(Stored(smithing: true), Filter(sellSmithing: true), View()));
        }

        [Fact]
        public void LockedItem_Stays()
        {
            Assert.False(MayLeave(Stored(locked: true), Filter(), View()));
        }

        [Fact]
        public void OwnWorkshopInput_Stays_EvenWithSmithingSalesOn()
        {
            Assert.False(MayLeave(Stored(), Filter(), View(), workshopInput: true));
            Assert.False(MayLeave(Stored(smithing: true), Filter(sellSmithing: true), View(), workshopInput: true));
        }

        [Fact]
        public void QuestGoods_Stay()
        {
            Assert.False(MayLeave(Stored(quest: "Deliver the herd"), Filter(), View()));
        }

        [Fact]
        public void CategoryNotSold_Stays()
        {
            Assert.False(MayLeave(Stored(), Filter(sellGoods: false), View()));
            Assert.False(MayLeave(Stored(weapon: true, goods: false), Filter(sellWeapons: false), View(weapon: true)));
        }

        [Fact]
        public void PlayerCraftedWeapon_Stays()
        {
            Assert.False(MayLeave(Stored(weapon: true, goods: false), Filter(), View(weapon: true, crafted: true)));
        }

        [Fact]
        public void GearAboveTheTierLimit_Stays_WithinItIsSold()
        {
            Assert.False(MayLeave(Stored(armor: true, goods: false), Filter(), View(armor: true, tier: 3)));
            Assert.False(MayLeave(Stored(weapon: true, goods: false), Filter(), View(weapon: true, tier: 3)));
            Assert.True(MayLeave(Stored(armor: true, goods: false), Filter(), View(armor: true, tier: 2)));
        }

        [Theory]
        // price, noble, pack
        [InlineData(100, false, false)]
        [InlineData(2000, false, false)]
        [InlineData(100, true, false)]
        [InlineData(100, false, true)]
        public void MountsAndPackAnimals_AreNeverTaken(int price, bool noble, bool pack)
        {
            FilterItem horse = Stored(horse: true, goods: false);

            Assert.False(MayLeave(horse, Filter(), View(price: price, horse: true, noble: noble, pack: pack)));
        }

        [Fact]
        public void UnreadableQuests_NothingLeaves()
        {
            Assert.False(MayLeave(Stored(), Filter(), View(), questsUnreadable: true));
            Assert.False(MayLeave(Stored(armor: true, goods: false), Filter(), View(armor: true), questsUnreadable: true));
        }

        [Fact]
        public void OtherLivestock_IsStillSold()
        {
            Assert.True(MayLeave(Stored(livestock: true), Filter(), View()));
        }
    }
}
