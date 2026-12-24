using UnityEngine;

/// Heal box. Stays on the floor while the player is already at the overheal cap.
public class HealPickup : Pickup
{
    [Tooltip("ฮีลกี่หน่วย")]
    public float amount = 50f;

    static PlayerHealth health;

    protected override bool Collect()
    {
        if (!health) health = FindFirstObjectByType<PlayerHealth>();
        if (!health || !health.CanHeal) return false;
        health.Heal(amount);
        return true;
    }
}
