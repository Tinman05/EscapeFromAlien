using UnityEngine;
using UnityEngine.Events;

/// Boss health. Weapons call TakeDamage on the IDamageable found in the hit collider's parents.
[DisallowMultipleComponent]
public class BossHealth : MonoBehaviour, IDamageable
{
    [Tooltip("เลือดสูงสุดของบอส")]
    public float maxHealth = 100f;
    [Tooltip("เรียกทุกครั้งที่บอสโดนดาเมจ")]
    public UnityEvent OnDamaged = new UnityEvent();
    [Tooltip("เรียกครั้งเดียวตอนบอสตาย")]
    public UnityEvent OnDied = new UnityEvent();

    [Header("ตอนตาย")]
    [Tooltip("ใช้เวลากี่วินาทีในการล้มและจม")]
    public float deathTime = 3f;
    [Tooltip("จมลงกี่เมตร")]
    public float sinkDistance = 4.5f;
    [Tooltip("เอียงตัวกี่องศา")]
    public float tiltAngle = 25f;

    public float CurrentHealth { get; private set; }
    public bool IsDead { get; private set; }

    float deathTimer;
    Vector3 deathPosition;
    Quaternion deathRotation;

    void Awake() => ResetHealth();

    void Update() => Tick(Time.deltaTime);

    /// Refills health. Does not revive a dead boss.
    public void ResetHealth()
    {
        if (!IsDead) CurrentHealth = maxHealth;
    }

    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f) return;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
        OnDamaged.Invoke();
        if (CurrentHealth <= 0f && !IsDead) Die();
    }

    void Die()
    {
        IsDead = true;
        deathPosition = transform.position;
        deathRotation = transform.rotation;
        if (TryGetComponent(out BossBeamAttack attack)) attack.StopAttack();
        foreach (var hitCollider in GetComponentsInChildren<Collider>()) hitCollider.enabled = false;
        OnDied.Invoke();
    }

    /// Plays the collapse. Public so it can be simulated without Play mode.
    public void Tick(float dt)
    {
        if (!IsDead) return;
        deathTimer += dt;
        float t = Mathf.Clamp01(deathTimer / Mathf.Max(0.01f, deathTime));
        transform.SetPositionAndRotation(
            deathPosition + Vector3.down * (sinkDistance * t * t),
            deathRotation * Quaternion.Euler(0f, 0f, tiltAngle * Mathf.Clamp01(t * 2f)));
        if (t >= 1f) gameObject.SetActive(false);
    }
}
