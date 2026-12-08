using NightPursuit.Core.Control;
using NightPursuit.Core.Weapons;
using NightPursuit.Phone;

namespace NightPursuit.Phone.Tests;

public class TouchWeaponsTests
{
    static Loadout Full() => new(new LoadoutDefinition(Oil: 3, Smoke: 2, Caltrops: 2, Missiles: 1, Strikes: 1));

    [Fact]
    public void Switch_CyclesFiveInOrder()
    {
        var lo = Full();
        var t = new TouchWeapons();
        Assert.Equal(PhoneWeapon.Oil, t.Selected);
        var seen = new List<PhoneWeapon>();
        for (int i = 0; i < 5; i++) { t.Switch(lo); seen.Add(t.Selected); }
        Assert.Equal(new[] { PhoneWeapon.Smoke, PhoneWeapon.Caltrops, PhoneWeapon.Missile, PhoneWeapon.Strike, PhoneWeapon.Oil }, seen);
    }

    [Fact]
    public void Switch_SkipsEmpty()
    {
        var lo = new Loadout(new LoadoutDefinition(Oil: 3, Smoke: 0, Caltrops: 2, Missiles: 1, Strikes: 0));
        var t = new TouchWeapons();
        t.Switch(lo);
        Assert.Equal(PhoneWeapon.Caltrops, t.Selected);
    }

    [Fact]
    public void Switch_AllEmpty_StaysAndLabelSaysEmpty()
    {
        var lo = new Loadout(new LoadoutDefinition(Oil: 0, Smoke: 0, Caltrops: 0, Missiles: 0, Strikes: 0));
        var t = new TouchWeapons();
        t.Switch(lo);
        Assert.Equal(PhoneWeapon.Oil, t.Selected);
        Assert.Equal("EMPTY", t.SwitchLabel(lo));
        Assert.False(t.FireReady(lo));
    }

    [Fact]
    public void Labels()
    {
        var lo = Full();
        var t = new TouchWeapons();
        var expect = new[]
        {
            ("OIL \u00D73", "DROP OIL"), ("SMOKE \u00D72", "DROP SMOKE"), ("CALTROPS \u00D72", "DROP CALTROPS"),
            ("MISSILE \u00D71", "FIRE MISSILE"), ("STRIKE \u00D71", "CALL STRIKE"),
        };
        foreach (var (sw, fire) in expect)
        {
            Assert.Equal(sw, t.SwitchLabel(lo));
            Assert.Equal(fire, t.FireLabel(lo));
            t.Switch(lo);
        }
    }

    [Fact]
    public void Count_ReadsEachWeapon()
    {
        var lo = Full();
        var t = new TouchWeapons();
        Assert.Equal(3, t.Count(lo, PhoneWeapon.Oil));
        Assert.Equal(2, t.Count(lo, PhoneWeapon.Smoke));
        Assert.Equal(2, t.Count(lo, PhoneWeapon.Caltrops));
        Assert.Equal(1, t.Count(lo, PhoneWeapon.Missile));
        Assert.Equal(1, t.Count(lo, PhoneWeapon.Strike));
    }

    [Fact]
    public void Fire_Oil_SelectsThenDrops()
    {
        var lo = Full();
        var t = new TouchWeapons();
        var a = t.Fire(lo);
        Assert.Equal(new[] { new GameAction(ActionKind.SelectRear, (int)RearWeapon.Oil), new GameAction(ActionKind.DropRear) }, a);
    }

    [Fact]
    public void Fire_SmokeAndCaltrops_SelectThenDrop()
    {
        var lo = Full();
        var t = new TouchWeapons();
        t.Switch(lo);
        Assert.Equal(new[] { new GameAction(ActionKind.SelectRear, (int)RearWeapon.Smoke), new GameAction(ActionKind.DropRear) }, t.Fire(lo));
        t.Switch(lo);
        Assert.Equal(new[] { new GameAction(ActionKind.SelectRear, (int)RearWeapon.Caltrops), new GameAction(ActionKind.DropRear) }, t.Fire(lo));
    }

    [Fact]
    public void Fire_Missile_IsFireMissile()
    {
        var lo = Full();
        var t = new TouchWeapons();
        for (int i = 0; i < 3; i++) t.Switch(lo);
        Assert.Equal(PhoneWeapon.Missile, t.Selected);
        Assert.Equal(new[] { new GameAction(ActionKind.FireMissile) }, t.Fire(lo));
    }

    [Fact]
    public void Fire_Strike_IsFireStrike()
    {
        var lo = Full();
        var t = new TouchWeapons();
        for (int i = 0; i < 4; i++) t.Switch(lo);
        Assert.Equal(PhoneWeapon.Strike, t.Selected);
        Assert.Equal(new[] { new GameAction(ActionKind.FireStrike) }, t.Fire(lo));
    }

    [Fact]
    public void SelectedRunsOut_StaysSelected_ShowsRecharge()
    {
        var lo = new Loadout(new LoadoutDefinition(Oil: 0, Smoke: 2, Caltrops: 2, Missiles: 1, Strikes: 0));
        var t = new TouchWeapons();
        Assert.Equal(PhoneWeapon.Oil, t.Selected);
        Assert.Equal("OIL \u00D70", t.SwitchLabel(lo));
        Assert.False(t.FireReady(lo));
        Assert.Empty(t.Fire(lo));
    }

    [Fact]
    public void OilRecharges_BackInCycle()
    {
        var lo = new Loadout(new LoadoutDefinition(Oil: 0, Smoke: 0, Caltrops: 0, Missiles: 0, Strikes: 0));
        var t = new TouchWeapons();
        Assert.Equal("EMPTY", t.SwitchLabel(lo));
        for (int i = 0; i < 100000 && lo.Oil.Charges == 0; i++) lo.Update(0.1);
        Assert.True(lo.Oil.Charges > 0);
        Assert.Equal("OIL \u00D71", t.SwitchLabel(lo));
        t.Switch(lo);
        Assert.Equal(PhoneWeapon.Oil, t.Selected);
    }

    [Fact]
    public void CrateRestock_BackInCycle()
    {
        var lo = new Loadout(new LoadoutDefinition(Oil: 0, Smoke: 0, Caltrops: 0, Missiles: 0, Strikes: 0));
        var t = new TouchWeapons();
        lo.Restock(SupplyItem.Missile, 1);
        t.Switch(lo);
        Assert.Equal(PhoneWeapon.Missile, t.Selected);
        Assert.Equal("MISSILE \u00D71", t.SwitchLabel(lo));
        Assert.True(t.FireReady(lo));
    }

    [Fact]
    public void FireReady_FalseWhileCoolingDown()
    {
        var lo = Full();
        var t = new TouchWeapons();
        lo.Oil.TryUse();
        Assert.False(t.FireReady(lo));
        lo.Update(10);
        Assert.True(t.FireReady(lo));
    }
}
