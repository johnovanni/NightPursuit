using NightPursuit.Core.Control;
using NightPursuit.Core.Weapons;

namespace NightPursuit.Phone;

public enum PhoneWeapon { Oil, Smoke, Caltrops, Missile, Strike }

/// <summary>The phone's two weapon buttons: SWITCH cycles the five weapons, FIRE uses the selected one.</summary>
public sealed class TouchWeapons
{
    const int Weapons = 5;

    public PhoneWeapon Selected { get; private set; } = PhoneWeapon.Oil;

    static ChargedWeapon Of(Loadout lo, PhoneWeapon w) => w switch
    {
        PhoneWeapon.Oil => lo.Oil,
        PhoneWeapon.Smoke => lo.Smoke,
        PhoneWeapon.Caltrops => lo.Caltrops,
        PhoneWeapon.Missile => lo.Missiles,
        _ => lo.Strike,
    };

    public int Count(Loadout lo, PhoneWeapon w) => Of(lo, w).Charges;

    bool AnyLeft(Loadout lo)
    {
        for (int i = 0; i < Weapons; i++) if (Count(lo, (PhoneWeapon)i) > 0) return true;
        return false;
    }

    /// <summary>Moves to the next weapon that has charges; stays put when none has.</summary>
    public void Switch(Loadout lo)
    {
        for (int i = 1; i <= Weapons; i++)
        {
            var w = (PhoneWeapon)(((int)Selected + i) % Weapons);
            if (Count(lo, w) > 0) { Selected = w; return; }
        }
    }

    public GameAction[] Fire(Loadout lo)
    {
        if (Count(lo, Selected) <= 0) return [];
        return Selected switch
        {
            PhoneWeapon.Oil => Drop(RearWeapon.Oil),
            PhoneWeapon.Smoke => Drop(RearWeapon.Smoke),
            PhoneWeapon.Caltrops => Drop(RearWeapon.Caltrops),
            PhoneWeapon.Missile => [new GameAction(ActionKind.FireMissile)],
            _ => [new GameAction(ActionKind.FireStrike)],
        };
    }

    static GameAction[] Drop(RearWeapon w) => [new GameAction(ActionKind.SelectRear, (int)w), new GameAction(ActionKind.DropRear)];

    public string SwitchLabel(Loadout lo) =>
        AnyLeft(lo) ? $"{Name(Selected)} \u00D7{Count(lo, Selected)}" : "EMPTY";

    public string FireLabel(Loadout lo) => Selected switch
    {
        PhoneWeapon.Oil => "DROP OIL",
        PhoneWeapon.Smoke => "DROP SMOKE",
        PhoneWeapon.Caltrops => "DROP CALTROPS",
        PhoneWeapon.Missile => "FIRE MISSILE",
        _ => "CALL STRIKE",
    };

    public bool FireReady(Loadout lo) => Of(lo, Selected).Ready;

    static string Name(PhoneWeapon w) => w.ToString().ToUpperInvariant();
}
