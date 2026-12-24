using UnityEngine;

/// The player's device, in the left hand or at the waist: radar and health.
/// Also runs the flashlight, which shines from the player's face.
/// The radar has the player in the middle and the direction they look at the top.
public class ArmScanner : MonoBehaviour
{
    [Header("เรดาร์")]
    [Tooltip("ระยะเรดาร์ (เมตร)")]
    public float range = 20f;
    [Tooltip("บอสที่ไกลกว่าระยะเรดาร์ แสดงที่ขอบจอ")]
    public bool showBossAtEdge = true;

    [Header("ไฟฉาย")]
    public Light flashlight;
    [Tooltip("ปุ่มเปิดปิดไฟฉาย (X = มือซ้าย)")]
    public OVRInput.RawButton lightButton = OVRInput.RawButton.X;
    public bool lightOnAtStart = true;
    [Tooltip("ความสว่าง")]
    public float brightness = 80f;
    [Tooltip("ส่องไกลกี่เมตร")]
    public float lightRange = 25f;
    [Tooltip("ความกว้างลำแสง (องศา)")]
    public float lightAngle = 70f;
    [Tooltip("แสงเริ่มหน้าใบหน้ากี่เมตร (เลยของที่ถือ ของในมือจะได้ไม่ขาวจ้า)")]
    public float lightStart = 0.75f;
    [Tooltip("ลดการสั่นของแสงตามหัว (วินาที) 0 = ตามหัวทันที")]
    [Range(0f, 0.3f)] public float lightSmooth = 0.06f;

    [Header("อ้างอิง")]
    public PlayerHealth health;
    public GameRestart restart;
    public BossHealth boss;
    public Transform eyes;
    [Tooltip("จอเรดาร์")]
    public MeshRenderer screen;

    /// How many enemies the radar shows now.
    public int Shown { get; private set; }

    const int MaxDots = 24;
    // Walls and aliens, not the player.
    const int blocksLight = 1 << 0 | 1 << 8;
    static readonly int DotsId = Shader.PropertyToID("_Dots"), CountId = Shader.PropertyToID("_DotCount"), HealthId = Shader.PropertyToID("_Health");
    readonly Vector4[] dots = new Vector4[MaxDots];
    MaterialPropertyBlock block;
    Quaternion aim = Quaternion.identity;
    Renderer[] parts;
    Vector3 ahead = Vector3.forward;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        flashlight.enabled = lightOnAtStart;
        parts = GetComponentsInChildren<Renderer>();
    }

    void Update()
    {
        if (OVRInput.GetDown(lightButton)) SwitchLight();
        flashlight.intensity = brightness;
        flashlight.range = lightRange;
        flashlight.spotAngle = lightAngle;
        flashlight.innerSpotAngle = lightAngle * 0.5f;
    }

    public void SwitchLight() => flashlight.enabled = !flashlight.enabled;

    public void ShowDevice(bool visible)
    {
        if (parts[0].enabled == visible) return;
        foreach (var part in parts) part.enabled = visible;
    }

    void LateUpdate()
    {
        // Looking straight down has no direction, so the last one is kept.
        Vector3 look = eyes.forward;
        look.y = 0f;
        if (look.sqrMagnitude > 0.05f) ahead = look.normalized;

        Shown = 0;
        if (boss && !boss.IsDead && restart.PlayerInArena) Add(boss.transform.position, true);
        foreach (var alien in Alien.All) if (!alien.IsDead) Add(alien.transform.position, false);
        block.SetVectorArray(DotsId, dots);
        block.SetFloat(CountId, Shown);
        block.SetVector(HealthId, new Vector4(health.CurrentHealth / health.overhealCap, health.maxHealth / health.overhealCap, Mathf.Ceil(health.CurrentHealth)));
        screen.SetPropertyBlock(block);
        PlaceLight();
    }

    void PlaceLight()
    {
        // Smoothed inside the tracking space, so turning with the stick does not leave the light behind.
        aim = Quaternion.Slerp(aim, eyes.localRotation, lightSmooth <= 0f ? 1f : 1f - Mathf.Exp(-Time.deltaTime / lightSmooth));
        Transform lamp = flashlight.transform;
        lamp.rotation = eyes.parent.rotation * aim;
        Vector3 from = eyes.position;
        float start = lightStart;
        // Pulled back when a wall or an enemy is closer than that.
        if (Physics.Raycast(from, lamp.forward, out RaycastHit hit, lightStart + 0.3f, blocksLight, QueryTriggerInteraction.Ignore))
            start = Mathf.Clamp(hit.distance - 0.3f, 0f, lightStart);
        lamp.position = from + lamp.forward * start;
    }

    void Add(Vector3 enemy, bool isBoss)
    {
        if (Shown >= MaxDots) return;
        Vector3 to = enemy - eyes.position;
        var at = new Vector2(to.x * ahead.z - to.z * ahead.x, to.x * ahead.x + to.z * ahead.z) / range;
        if (at.sqrMagnitude > 1f)
        {
            if (!isBoss || !showBossAtEdge) return;
            at.Normalize();
        }
        dots[Shown++] = new Vector4(at.x, at.y, isBoss ? 1f : 0f);
    }
}
