using UnityEngine;
using MetaCharacter = Oculus.Interaction.Locomotion.CharacterController;

/// The player as the aliens know them: where they are, what they can see, and their health.
public class AlienTarget : MonoBehaviour
{
    [Tooltip("ทั้งฝูงผลัดกันกัด ห่างกันอย่างน้อยกี่วินาที (มากขึ้น = ง่ายขึ้น)")]
    public float timeBetweenBites = 1.8f;

    [Tooltip("ไล่ผู้เล่นพร้อมกันได้มากสุดกี่ตัว ตัวอื่นรอจนกว่าจะมีที่ว่าง (ตัวที่โดนยิงมาเสมอ)")]
    public int maxChasing = 3;

    /// No room for another one that chases the player.
    public bool HasEnoughChasers => Chasers >= maxChasing;

    public int Chasers
    {
        get
        {
            int n = 0;
            foreach (var alien in Alien.All) if (!alien.IsWaiting && !alien.IsDead) n++;
            return n;
        }
    }

    float nextBite;

    /// Aliens take turns, so a crowd is a threat but cannot empty the health bar at once.
    public bool TakeBiteTurn()
    {
        if (Time.time < nextBite) return false;
        nextBite = Time.time + timeBetweenBites;
        return true;
    }

    [Header("ไฟฉายกับการถูกมองเห็น")]
    [Tooltip("ติ๊ก = ปิดไฟฉายแล้วเอเลี่ยนที่ยังไม่รู้ตัวจะไม่เห็นผู้เล่น ไม่ติ๊ก = เห็นตลอดแบบเดิม")]
    public bool darkHides = true;
    [Tooltip("ปิดไฟอยู่ แต่เข้าใกล้กว่านี้ก็ยังรู้ตัว (เมตร)")]
    public float nearDistance = 3f;
    [Tooltip("ได้ยินเสียงปืนไกลกี่เมตร")]
    public float gunshotDistance = 12f;
    public ArmScanner scanner;

    /// False while the player hides in the dark.
    public bool Shows => !darkHides || !scanner || scanner.flashlight.enabled;

    void OnEnable() => Gun.Fired += HearGunshot;

    void OnDisable() => Gun.Fired -= HearGunshot;

    void HearGunshot()
    {
        for (int i = Alien.All.Count - 1; i >= 0; i--)
            if (!HasEnoughChasers && Alien.All[i].IsWaiting && Distance(Alien.All[i].transform.position) < gunshotDistance) Alien.All[i].Startle();
    }

    [Header("อ้างอิง")]
    [Tooltip("ตัวละครของ Meta (Locomotor/PlayerController)")]
    public MetaCharacter character;
    [Tooltip("กล้องกลางหัว (CenterEyeAnchor)")]
    public Transform eyes;
    public PlayerHealth health;
    [Tooltip("เลเยอร์ที่บังสายตา (กำแพง ประตู กล่องกั้น)")]
    public LayerMask walls = 1;

    public Vector3 Feet => character.Pose.position + Vector3.down * (character.Height * 0.5f + character.SkinWidth);

    /// Nothing solid between the player's eyes and this point. It does not matter where the player looks.
    public bool HasClearLine(Vector3 point) => !Physics.Linecast(point, eyes.position, walls, QueryTriggerInteraction.Ignore);

    /// An alien standing here would be visible to the player.
    public bool CouldSeeAlienAt(Vector3 floor) => HasClearLine(floor + Vector3.up * 0.3f) || HasClearLine(floor + Vector3.up * 1.1f)
        || HasClearLine(floor + Vector3.up * 1.7f);

    public float Distance(Vector3 point)
    {
        Vector3 d = point - Feet;
        d.y = 0f;
        return d.magnitude;
    }
}
