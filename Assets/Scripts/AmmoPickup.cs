/// Ammo box: spare magazines for every gun that uses them.
public class AmmoPickup : Pickup
{
    static WeaponBelt belt;

    protected override bool Collect()
    {
        if (!belt) belt = FindFirstObjectByType<WeaponBelt>();
        return belt && belt.useAmmoBoxes && belt.AddAmmoBox();
    }
}
