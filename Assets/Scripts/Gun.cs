using System.Collections.Generic;
using UnityEngine;

/// One gun. The same script drives every gun; only the numbers differ.
public class Gun : MonoBehaviour
{
    public enum AmmoSource { RefillsItself, AmmoBoxes }

    [Header("การยิง")]
    [Tooltip("ดาเมจต่อกระสุน (ต่อเม็ด)")]
    public float damage = 10f;
    [Tooltip("ยิงได้กี่นัดต่อวินาที")]
    public float shotsPerSecond = 4f;
    [Tooltip("ติ๊ก = กดค้างยิงรัว ไม่ติ๊ก = กดหนึ่งครั้งยิงหนึ่งนัด")]
    public bool automatic;
    [Tooltip("ยิงหนึ่งนัดออกกี่เม็ด")]
    public int pellets = 1;
    [Tooltip("กระจายได้กี่องศาจากแนวเล็ง")]
    public float spread = 0.5f;
    [Tooltip("ระยะยิง (เมตร)")]
    public float range = 80f;

    [Header("กระสุน")]
    [Tooltip("RefillsItself = หมดแล้วรอเติมเอง, AmmoBoxes = ต้องเก็บกล่องกระสุน")]
    public AmmoSource ammoSource = AmmoSource.AmmoBoxes;
    [Tooltip("กระสุนเต็มปืน = หนึ่งแมกกาซีน")]
    public int startAmmo = 12;
    [Tooltip("แมกกาซีนสำรองตอนได้ปืนมา")]
    public int startMagazines = 1;
    [Tooltip("แมกกาซีนที่ได้จากกล่องกระสุนหนึ่งกล่อง")]
    public int magazinesPerBox = 5;
    [Tooltip("สีแมกกาซีนที่เอว")]
    public Color magazineColor = new Color(0.3f, 0.6f, 1f);
    [Tooltip("ปืนที่เติมเอง: รอกี่วินาทีหลังหมด")]
    public float refillTime = 3f;

    [Header("ชิ้นส่วน")]
    [Tooltip("ปลายกระบอก ลูกศรสีน้ำเงินคือทิศที่ยิง")]
    public Transform muzzle;
    [Range(0f, 1f)] public float vibration = 0.5f;

    /// Raised at every shot of the player, for ears.
    public static event System.Action Fired;

    public int Ammo { get; private set; }
    /// Bullets outside the gun. A half-used magazine keeps what is left in it.
    public int Spare { get; private set; }
    public int Magazines => Mathf.CeilToInt(Spare / (float)Mathf.Max(1, startAmmo));
    public bool IsRefilling => ammoSource == AmmoSource.RefillsItself && Ammo <= 0;

    static readonly RaycastHit[] hits = new RaycastHit[32];
    static readonly Collider[] touching = new Collider[16];
    // Plushes and cups hit by this shot: one push each, stronger with more pellets.
    static readonly Dictionary<HoldablePlush, Vector3> knocked = new Dictionary<HoldablePlush, Vector3>();
    static Transform eyes;
    float nextShot;
    float refillAt;
    bool started;

    void Awake() => Prepare();

    void Prepare()
    {
        if (started) return;
        started = true;
        Ammo = startAmmo;
        if (ammoSource == AmmoSource.AmmoBoxes) Spare = startMagazines * startAmmo;
    }

    /// Called every frame by WeaponBelt, also while the gun is put away.
    public void Tick()
    {
        Prepare();
        if (IsRefilling && Time.time >= refillAt) Ammo = startAmmo;
    }

    /// Returns true when magazines were added.
    public bool AddBox()
    {
        Prepare();
        if (ammoSource != AmmoSource.AmmoBoxes) return false;
        Spare += magazinesPerBox * startAmmo;
        return true;
    }

    /// Fills the gun from the spare bullets. Returns false when it was full or nothing is left.
    public bool Reload()
    {
        Prepare();
        int moved = Mathf.Min(startAmmo - Ammo, Spare);
        if (moved <= 0) return false;
        Ammo += moved;
        Spare -= moved;
        return true;
    }

    /// After dying: a full gun and at least the magazines it came with, so nobody is stuck without ammo.
    public void Restock()
    {
        Prepare();
        Ammo = startAmmo;
        if (ammoSource == AmmoSource.AmmoBoxes) Spare = Mathf.Max(Spare, startMagazines * startAmmo);
    }

    /// Fires if the gun is ready. shooter is skipped by the shot (the player's own body).
    public bool TryFire(bool unlimitedAmmo, Transform shooter, ShotEffects effects)
    {
        Prepare();
        bool usesAmmo = ammoSource == AmmoSource.RefillsItself || !unlimitedAmmo;
        if (Time.time < nextShot || (usesAmmo && Ammo <= 0)) return false;
        nextShot = Time.time + 1f / Mathf.Max(0.1f, shotsPerSecond);
        if (usesAmmo && --Ammo <= 0) refillAt = Time.time + refillTime;
        knocked.Clear();
        for (int i = 0; i < pellets; i++) FirePellet(shooter, effects);
        foreach (var pair in knocked) pair.Key.Knock(pair.Value, pair.Value.magnitude);
        Fired?.Invoke();
        return true;
    }

    void FirePellet(Transform shooter, ShotEffects effects)
    {
        Vector2 off = Random.insideUnitCircle * Mathf.Tan(spread * Mathf.Deg2Rad);
        Vector3 aim = (muzzle.forward + muzzle.right * off.x + muzzle.up * off.y).normalized;
        // Start at the grip, so a barrel pushed through a wall does not shoot past it.
        float barrel = Mathf.Max(0f, Vector3.Dot(muzzle.position - transform.position, muzzle.forward));
        Vector3 from = muzzle.position - muzzle.forward * barrel;
        if (HitTouching(from, aim, shooter, effects)) return;
        int count = Physics.RaycastNonAlloc(from, aim, hits, range + barrel, PropSurfaces.WeaponMask, QueryTriggerInteraction.Ignore);
        int best = -1;
        for (int i = 0; i < count; i++)
        {
            if (shooter && hits[i].transform.IsChildOf(shooter)) continue;
            if (HoldablePlush.IsSmall(hits[i].collider, out _)) continue;
            if (best < 0 || hits[i].distance < hits[best].distance) best = i;
        }
        for (int i = 0; i < count; i++)
        {
            if (best >= 0 && hits[i].distance > hits[best].distance || !HoldablePlush.IsSmall(hits[i].collider, out var small) || !small) continue;
            knocked.TryGetValue(small, out Vector3 push);
            knocked[small] = push + aim * damage;
        }
        if (best < 0)
        {
            if (effects) effects.Tracer(muzzle.position, muzzle.position + aim * range);
            return;
        }
        RaycastHit hit = hits[best];
        var target = hit.collider.GetComponentInParent<IDamageable>();
        if (target != null) target.TakeDamage(damage);
        if (!effects) return;
        effects.Tracer(muzzle.position, hit.point);
        effects.Mark(hit.point, hit.normal, target != null);
    }

    /// A ray does not notice what it starts inside of. An enemy whose body the gun is in, or who stands between
    /// the shooter and the gun, takes the shot.
    bool HitTouching(Vector3 from, Vector3 aim, Transform shooter, ShotEffects effects)
    {
        if (!eyes && shooter)
        {
            var rig = shooter.GetComponentInParent<OVRCameraRig>() ?? shooter.GetComponentInChildren<OVRCameraRig>();
            if (rig) eyes = rig.centerEyeAnchor;
        }
        IDamageable target = null;
        int count = Physics.OverlapSphereNonAlloc(from, 0.03f, touching, PropSurfaces.WeaponMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count && target == null; i++) target = touching[i].GetComponentInParent<IDamageable>();
        if (target == null && eyes && Physics.Linecast(eyes.position, from, out RaycastHit hit, PropSurfaces.WeaponMask, QueryTriggerInteraction.Ignore))
            target = hit.collider.GetComponentInParent<IDamageable>();
        if (target == null) return false;
        target.TakeDamage(damage);
        if (effects) effects.Mark(muzzle.position, -aim, true);
        return true;
    }
}
