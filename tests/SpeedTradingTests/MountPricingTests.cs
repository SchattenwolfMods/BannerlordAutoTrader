using AutoTrader.Report;
using AutoTrader.SpeedTrading;
using AutoTrader.Trading;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>T-0696: riding-mount price discipline (buy cap on the base value, keep-for-price on spare mounts).</summary>
    public class MountPricingTests
    {
        private static BuySettings BuySettings()
        {
            return new BuySettings(true, true, false, false, false, false, 0, 0, 0, 10, true,
                30, 30, 5, 14, false, 1.0, true, 100, 20);
        }

        private static SellSettings SellSettings()
        {
            return new SellSettings(2, true, false, 0, 0, 10, true, false, 2000, 30, 14, 1.0, 100, 20, false);
        }

        private static ItemView RidingMount(int price, int baseValue = 0, int averagePurchase = 0, bool war = false)
        {
            return new ItemView(price, 1, 1, false, false, false, 0, false,
                true, false, war, false, false, false, false, baseValue, averagePurchase);
        }

        // --- the cap itself ----------------------------------------------------

        [Fact]
        public void BuyCapIs125PercentOfTheBaseValue()
        {
            Assert.Equal(625, MountPricing.BuyCap(500));
            Assert.True(MountPricing.BuyPriceAcceptable(625, 500));
            Assert.False(MountPricing.BuyPriceAcceptable(626, 500));
        }

        [Fact]
        public void UnknownBaseValueChecksNothing()
        {
            Assert.True(MountPricing.BuyPriceAcceptable(99999, 0));
        }

        [Fact]
        public void KeepForPrice_OnlyBelowNinetyPercentOfTheAveragePurchase()
        {
            Assert.True(MountPricing.KeepForPrice(269, 300, 0));
            Assert.False(MountPricing.KeepForPrice(270, 300, 0));
            Assert.False(MountPricing.KeepForPrice(100, 0, 0)); // no purchase record: nothing to protect
            Assert.False(MountPricing.KeepForPrice(100, 300, 1)); // a forced sale leaves anyway
        }

        // --- buy gate ----------------------------------------------------------

        [Fact]
        public void BuyGate_SkipsAnOverpricedSpeedMount()
        {
            var d = BuyGate.Evaluate(RidingMount(661, baseValue: 500), BuySettings(), new BuyBudgets(3, 0), 0);
            Assert.Equal(BuyVerdict.Skip, d.Verdict);
            Assert.StartsWith(MountPricing.BuySkipReason, d.Reason);
        }

        [Fact]
        public void BuyGate_BuysAtOrUnderTheCap()
        {
            var d = BuyGate.Evaluate(RidingMount(600, baseValue: 500), BuySettings(), new BuyBudgets(3, 0), 0);
            Assert.Equal(BuyVerdict.Buy, d.Verdict);
            Assert.Equal(ReportReason.RidingMountForSpeed, d.Code);
        }

        [Fact]
        public void BuyGate_WithoutBaseValueBuysAsBefore()
        {
            var d = BuyGate.Evaluate(RidingMount(9999), BuySettings(), new BuyBudgets(3, 0), 0);
            Assert.Equal(BuyVerdict.Buy, d.Verdict);
        }

        [Fact]
        public void BuyGate_PackAnimalsAreNotPriceChecked()
        {
            var mule = new ItemView(9999, 1, 1, false, false, false, 0, false,
                true, true, false, false, false, false, false, 100, 0);
            Assert.Equal(BuyVerdict.Buy, BuyGate.Evaluate(mule, BuySettings(), new BuyBudgets(0, 5), 0).Verdict);
        }

        // --- sell gate ---------------------------------------------------------

        [Fact]
        public void SellGate_KeepsASparemountFarBelowItsPurchasePrice()
        {
            var d = SellGate.Evaluate(RidingMount(194, averagePurchase: 310), SellSettings(), new SellBudgets(2, 0, 0, 0, 0));
            Assert.Equal(SellVerdict.Keep, d.Verdict);
            Assert.Equal(ReportReason.BelowPurchasePrice, d.Code);
        }

        [Fact]
        public void SellGate_SellsWhenThePriceIsCloseToThePurchasePrice()
        {
            var d = SellGate.Evaluate(RidingMount(285, averagePurchase: 310), SellSettings(), new SellBudgets(2, 0, 0, 0, 0));
            Assert.Equal(SellVerdict.Sell, d.Verdict);
            Assert.Equal(ReportReason.SpareMount, d.Code);
        }

        [Fact]
        public void SellGate_SellsBelowCostWhenTheMountPushesTheHerdOverThePartySize()
        {
            var d = SellGate.Evaluate(RidingMount(194, averagePurchase: 310), SellSettings(), new SellBudgets(2, 0, 0, 0, 0, forcedMounts: 1));
            Assert.Equal(SellVerdict.Sell, d.Verdict);
        }

        [Fact]
        public void SellGate_NoPurchaseRecordSellsAsBefore()
        {
            var d = SellGate.Evaluate(RidingMount(50), SellSettings(), new SellBudgets(2, 0, 0, 0, 0));
            Assert.Equal(SellVerdict.Sell, d.Verdict);
        }

        [Fact]
        public void SellGate_WarMountSurplusIsProtectedTheSameWay()
        {
            var d = SellGate.Evaluate(RidingMount(300, averagePurchase: 600, war: true), SellSettings(), new SellBudgets(0, 2, 0, 0, 0));
            Assert.Equal(SellVerdict.Keep, d.Verdict);
            Assert.Equal(ReportReason.BelowPurchasePrice, d.Code);
        }

        [Fact]
        public void ProofLine_NamesThePriceTheValueAndTheCap()
        {
            Assert.Equal("[skip] Hunter @700 reason=MountPriceAboveCap value=500 cap=625",
                AutoTrader.Diagnostics.ProofLines.MountPriceSkip("Hunter", 700, 500, 625));
        }

        // --- advisor: how many of the sales are forced ------------------------

        private static PartySnapshot Snap(int members, int foot, int regular, int pack = 0, int livestock = 0)
        {
            return new PartySnapshot(members, foot, regular, 0, 0, pack, livestock, 0, 0, 0f, 100000f);
        }

        [Fact]
        public void Advisor_SurplusBeyondTheBandWithHerdRoomIsNotForced()
        {
            // 100 members, 50 foot, 70 mounts, no herd: band 5 (10 %), room 100 -> surplus 15, none over the party size.
            var plan = new PartySpeedAdvisor(bufferPercent: 10).Recommend(Snap(100, 50, 70));
            Assert.Equal(15, plan.SellRegular);
            Assert.Equal(0, plan.SellForced);
        }

        [Fact]
        public void Advisor_MountsOverTheHerdRoomAreForced()
        {
            // herd room = 100 - 60 pack = 40; ridable-target = 45 -> 5 of the mounts push the herd over 100.
            var plan = new PartySpeedAdvisor(bufferPercent: 10).Recommend(Snap(100, 50, 95, pack: 60));
            Assert.Equal(5, plan.SellForced);
            Assert.True(plan.SellRegular >= plan.SellForced);
        }

        [Fact]
        public void Advisor_ForcedNeverExceedsTheSurplus_AndIsZeroInManualMode()
        {
            var plan = new PartySpeedAdvisor(bufferPercent: 10).Recommend(Snap(100, 50, 95, pack: 60));
            Assert.True(plan.SellForced <= plan.SellRegular);
            Assert.Equal(0, plan.ForMountMode(false).SellForced);
        }
    }
}
