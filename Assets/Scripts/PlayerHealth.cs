using UnityEngine;
using UnityEngine.Events;

/// Player health. Every attack goes through TakeDamage or Kill.
[DisallowMultipleComponent]
public class PlayerHealth : MonoBehaviour
{
    [Tooltip("เลือดสูงสุดของผู้เล่น")]
    public float maxHealth = 200f;
    [Tooltip("เลือดสูงสุดเมื่อฮีลเกินเต็ม (ไม่ลดเองตามเวลา)")]
    public float overhealCap = 300f;
    [Tooltip("ลำแสงบอสโดนหนึ่งครั้งเสียเลือดเท่าไร (โดนซ้ำตาม Hit Interval ของบอส)")]
    public float beamDamage = 20f;
    [Tooltip("โหมดอมตะสำหรับถ่ายวิดีโอ: ยังโดนดาเมจ แต่เลือดไม่ต่ำกว่า 1 (ติ๊กก่อนกด Play)")]
    public bool godMode;
    [Tooltip("เรียกทุกครั้งที่ผู้เล่นโดนดาเมจ")]
    public UnityEvent OnDamaged = new UnityEvent();
    [Tooltip("เรียกทุกครั้งที่ฮีลได้")]
    public UnityEvent OnHealed = new UnityEvent();
    [Tooltip("เรียกครั้งเดียวตอนผู้เล่นตาย")]
    public UnityEvent OnDied = new UnityEvent();

    public float CurrentHealth { get; private set; }
    public bool IsDead { get; private set; }

    void Awake() => Restore();

    public void TakeBeamHit() => TakeDamage(beamDamage);

    public void Kill() => TakeDamage(CurrentHealth);

    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f) return;
        CurrentHealth = Mathf.Max(godMode ? 1f : 0f, CurrentHealth - amount);
        IsDead = CurrentHealth <= 0f;
        OnDamaged.Invoke();
        if (IsDead) OnDied.Invoke();
    }

    public bool CanHeal => !IsDead && CurrentHealth < overhealCap;

    /// Adds health, past full up to the overheal cap.
    public void Heal(float amount)
    {
        if (!CanHeal || amount <= 0f) return;
        CurrentHealth = Mathf.Min(overhealCap, CurrentHealth + amount);
        OnHealed.Invoke();
    }

    /// Full health and alive again.
    public void Restore()
    {
        CurrentHealth = maxHealth;
        IsDead = false;
    }
}
