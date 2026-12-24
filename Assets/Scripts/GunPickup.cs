using UnityEngine;

/// A gun lying in a room. Touching it adds it to the belt for good.
public class GunPickup : Pickup
{
    [Tooltip("ปืนใน WeaponBelt ที่จะได้")]
    public Gun gun;
    public WeaponBelt belt;

    protected override bool Collect() => belt.Collect(gun);
}
