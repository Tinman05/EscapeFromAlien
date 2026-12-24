using System.Collections.Generic;
using UnityEngine;

/// Darkens the game and makes some of the ceiling lamps flicker.
/// Works only while playing: the light values saved in the scene are never changed,
/// so with darkMode off everything looks exactly as it does in the Editor.
public class FlickerLights : MonoBehaviour
{
    [Header("ความมืดทั้งฉาก")]
    [Tooltip("เอาติ๊กออก = แสงเดิมทุกอย่าง")]
    public bool darkMode = true;
    [Tooltip("ความสว่างของแล็บ(1 = ปกติ มากขึ้น = สว่างขึ้น)")]
    [Range(0.05f, 3f)] public float brightness = 1f;
    [Tooltip("แดดเหลือกี่ส่วน (0 = ไม่มีแดดเลย แดดทะลุหลังคาได้)")]
    [Range(0f, 1f)] public float sunLeft = 0f;
    [Tooltip("ท้องฟ้าสีดำตอนเล่น (เว้นว่าง = ท้องฟ้าเดิม)")]
    public Material blackSky;
    [Tooltip("แสงจางๆ ที่ทำให้พอเห็นทาง แทนแสงจากท้องฟ้า: จากบน จากข้าง จากพื้น")]
    public Color fillAbove = new Color(0.38f, 0.44f, 0.52f);
    public Color fillSide = new Color(0.28f, 0.33f, 0.40f);
    public Color fillBelow = new Color(0.17f, 0.19f, 0.23f);
    [Tooltip("เงาสะท้อนบนโลหะเหลือกี่ส่วน")]
    [Range(0f, 1f)] public float reflectionLeft = 0.35f;
    [Tooltip("ความสว่างของห้องบอส")]
    [Range(0.05f, 3f)] public float arenaBrightness = 1.6f;
    [Tooltip("ความสว่างของช่องลม")]
    [Range(0.05f, 3f)] public float ventBrightness = 2f;
    [Tooltip("เปลี่ยนความสว่างระหว่างพื้นที่ในกี่วินาที")]
    public float areaChangeTime = 1.5f;

    [Header("ไฟกระพริบ")]
    [Tooltip("เอาติ๊กออก = ไฟนิ่งทุกดวง แต่ยังมืดอยู่")]
    public bool flicker = true;
    [Tooltip("โคมที่กระพริบ")]
    public MeshRenderer[] flickering;
    [Tooltip("ไฟนิ่งนานกี่วินาทีก่อนกระพริบอีกชุด (สั้นสุด, นานสุด)")]
    public Vector2 steadyTime = new Vector2(7f, 22f);
    [Tooltip("หนึ่งชุดหรี่กี่ครั้ง (น้อยสุด, มากสุด)")]
    public Vector2Int dipsInBurst = new Vector2Int(2, 5);
    [Tooltip("หรี่ลงกี่ส่วน (น้อยสุด, มากสุด) 1 = ดับสนิท")]
    public Vector2 dipDepth = new Vector2(0.3f, 0.55f);

    [Header("แสงจากโคม")]
    [Tooltip("สีของแสงและหลอด")]
    public Color lampColor = new Color(0.86f, 0.95f, 1f);
    [Tooltip("ความสว่างของแสงที่โคมส่องลงมา")]
    public float lampBrightness = 24f;
    [Tooltip("ความสว่างของหลอดเอง (เดิม 3)")]
    public float glowBrightness = 0.9f;
    [Tooltip("แสงส่องไกลกี่เมตร")]
    public float lampRange = 10f;
    [Tooltip("ความกว้างของแสง (องศา)")]
    [Range(30f, 170f)] public float lampAngle = 130f;
    [Tooltip("แสงของโคมเริ่มจางเมื่อห่างกี่เมตร และดับเมื่อห่างกี่เมตร")]
    public Vector2 fadeDistance = new Vector2(14f, 20f);
    [Tooltip("ไฟสลัวจากเพดานกลางห้องบอส (0 = ไม่มี)")]
    public float arenaLamp = 900f;
    [Tooltip("ความสูงของไฟห้องบอสจากพื้นชั้นล่าง (เมตร)")]
    public float arenaLampHeight = 18f;

    [Header("อ้างอิง")]
    public Light sun;
    [Tooltip("วัสดุหลอดไฟเดิม โคมทุกตัวในฉากที่ใช้วัสดุนี้จะถูกหรี่")]
    public Material lampGlow;
    [Tooltip("ดวงไฟที่ย้ายไปอยู่กับโคมใกล้ผู้เล่น")]
    public Light[] lights;
    public Transform eyes;
    public GameRestart restart;
    public VentRoute vent;

    /// Time between two dips anywhere in the game, so nobody ever sees 3 flashes in one second.
    const float MinDipGap = 0.55f;
    const float SwapTime = 0.8f, SnapDistance = 1f;
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    class Lamp
    {
        public MeshRenderer renderer;
        public int slot;
        public Vector3 position;
        public Quaternion rotation;
        public Material glow; // own copy, only for lamps that flicker
        public float level = 1f, away;
        public float nextDip, dipStart = -10f, down, hold, up, depth;
        public int dipsLeft;
    }

    readonly List<Lamp> lamps = new List<Lamp>();
    Lamp[] lampOf;
    float[] weight;
    Material steadyGlow;
    float sunIntensity, reflection, area;
    Material sky;
    UnityEngine.Rendering.AmbientMode ambientMode;
    Color above, side, below;
    float nextDipAllowed, arenaWeight;
    Vector3 arenaCentre;
    Vector3 lastEyes;
    bool isDark;

    /// Light level of each flickering lamp, 1 = steady.
    public float Level(int index) => lamps.Find(l => l.renderer == flickering[index]).level;

    void Start()
    {
        sunIntensity = sun.intensity;
        // The boss moves and jumps, the middle of its room does not.
        arenaCentre = restart.boss.transform.position;
        sky = RenderSettings.skybox;
        ambientMode = RenderSettings.ambientMode;
        above = RenderSettings.ambientSkyColor;
        side = RenderSettings.ambientEquatorColor;
        below = RenderSettings.ambientGroundColor;
        reflection = RenderSettings.reflectionIntensity;
        steadyGlow = new Material(lampGlow);
        lampOf = new Lamp[lights.Length];
        weight = new float[lights.Length];
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            int slot = System.Array.IndexOf(r.sharedMaterials, lampGlow);
            if (slot < 0) continue;
            bool flickers = System.Array.IndexOf(flickering, r) >= 0;
            lamps.Add(new Lamp
            {
                renderer = r,
                slot = slot,
                position = r.bounds.center + r.transform.forward * 0.15f,
                rotation = Quaternion.LookRotation(r.transform.forward, r.transform.up),
                glow = flickers ? new Material(lampGlow) : null,
                nextDip = Time.time + Random.Range(steadyTime.x * 0.3f, steadyTime.y)
            });
        }
        foreach (var l in lights) l.enabled = false;
        lastEyes = eyes.position;
        if (darkMode) SetDark(true);
        area = AreaBrightness();
        ApplyArea();
    }

    void OnDestroy()
    {
        Destroy(steadyGlow);
        foreach (var lamp in lamps) if (lamp.glow) Destroy(lamp.glow);
    }

    void LateUpdate()
    {
        if (darkMode != isDark) SetDark(darkMode);
        if (!isDark) return;

        // After a teleport or restart nothing may fade in late.
        bool jumped = Vector3.Distance(eyes.position, lastEyes) > SnapDistance;
        lastEyes = eyes.position;
        float wanted = AreaBrightness();
        area = jumped ? wanted : Mathf.MoveTowards(area, wanted, Time.deltaTime / Mathf.Max(0.01f, areaChangeTime));
        ApplyArea();

        steadyGlow.SetColor(EmissionId, lampColor * glowBrightness);
        foreach (var lamp in lamps)
        {
            if (!lamp.glow) continue;
            Flicker(lamp);
            lamp.glow.SetColor(EmissionId, lampColor * (glowBrightness * lamp.level));
        }
        PlaceLights(jumped);
    }

    float AreaBrightness()
    {
        if (vent.PlayerInside) return ventBrightness;
        if (restart.PlayerInArena || OnLowerFloor) return arenaBrightness;
        return brightness;
    }

    // The boss room's lift stop is on the lower floor but outside the round room.
    bool OnLowerFloor => eyes.position.y < vent.bossMouth.position.y - 3f;

    void ApplyArea()
    {
        sun.intensity = sunIntensity * (isDark ? sunLeft * area : 1f);
        RenderSettings.ambientSkyColor = isDark ? fillAbove * area : above;
        RenderSettings.ambientEquatorColor = isDark ? fillSide * area : side;
        RenderSettings.ambientGroundColor = isDark ? fillBelow * area : below;
        RenderSettings.reflectionIntensity = reflection * (isDark ? reflectionLeft : 1f);
    }

    void SetDark(bool dark)
    {
        isDark = dark;
        RenderSettings.skybox = dark && blackSky ? blackSky : sky;
        RenderSettings.ambientMode = dark ? UnityEngine.Rendering.AmbientMode.Trilight : ambientMode;
        foreach (var lamp in lamps)
        {
            var materials = lamp.renderer.sharedMaterials;
            materials[lamp.slot] = !dark ? lampGlow : lamp.glow ? lamp.glow : steadyGlow;
            lamp.renderer.sharedMaterials = materials;
        }
        for (int i = 0; i < lights.Length; i++)
        {
            lights[i].enabled = false;
            lampOf[i] = null;
            weight[i] = 0f;
        }
        ApplyArea();
    }

    void Flicker(Lamp lamp)
    {
        float now = Time.time;
        float t = now - lamp.dipStart;
        if (t >= lamp.down + lamp.hold + lamp.up)
        {
            lamp.level = 1f;
            if (!flicker || now < lamp.nextDip || now < nextDipAllowed) return;
            if (lamp.dipsLeft == 0) lamp.dipsLeft = Random.Range(dipsInBurst.x, dipsInBurst.y + 1);
            lamp.down = Random.Range(0.1f, 0.18f);
            lamp.hold = Random.Range(0.03f, 0.25f);
            lamp.up = Random.Range(0.14f, 0.3f);
            lamp.depth = Random.Range(dipDepth.x, dipDepth.y);
            lamp.dipStart = now;
            nextDipAllowed = now + Mathf.Max(MinDipGap, lamp.down + lamp.hold + lamp.up);
            lamp.dipsLeft--;
            lamp.nextDip = now + (lamp.dipsLeft > 0 ? Random.Range(0.6f, 1.6f) : Random.Range(steadyTime.x, steadyTime.y));
            return;
        }
        float dark = t < lamp.down ? t / lamp.down : t < lamp.down + lamp.hold ? 1f : 1f - (t - lamp.down - lamp.hold) / lamp.up;
        lamp.level = 1f - lamp.depth * Mathf.SmoothStep(0f, 1f, dark);
    }

    void PlaceLights(bool jumped)
    {
        foreach (var lamp in lamps) lamp.away = Vector3.Distance(lamp.position, eyes.position);
        bool inArena = restart.PlayerInArena;
        arenaWeight = jumped ? (inArena ? 1f : 0f) : Mathf.MoveTowards(arenaWeight, inArena ? 1f : 0f, Time.deltaTime);
        for (int i = 0; i < lights.Length; i++)
        {
            // Another lamp must be clearly nearer before a light leaves this one.
            Lamp nearest = Nearest();
            bool stay = lampOf[i] != null && lampOf[i].away < fadeDistance.y && (nearest == null || nearest.away > lampOf[i].away - 1.5f || !Farthest(i));
            weight[i] = jumped && !stay ? 0f : Mathf.MoveTowards(weight[i], stay ? 1f : 0f, Time.deltaTime / SwapTime);
            if (!stay && weight[i] <= 0f)
            {
                lampOf[i] = nearest;
                if (nearest != null)
                {
                    lights[i].transform.SetPositionAndRotation(nearest.position, nearest.rotation);
                    if (jumped) weight[i] = 1f;
                }
            }
            bool on = lampOf[i] != null && weight[i] > 0f;
            if (i == 0 && !on && arenaWeight > 0f && arenaLamp > 0f)
            {
                LightArena(lights[i]);
                continue;
            }
            lights[i].enabled = on;
            if (!on) continue;
            float near = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeDistance.x, fadeDistance.y, lampOf[i].away));
            lights[i].intensity = lampBrightness * lampOf[i].level * near * weight[i];
            lights[i].color = lampColor;
            lights[i].range = lampRange;
            lights[i].spotAngle = lampAngle;
            lights[i].innerSpotAngle = lampAngle * 0.4f;
        }
    }

    /// No ceiling lamp is near the boss, so an idle light hangs above it.
    void LightArena(Light light)
    {
        light.enabled = true;
        light.transform.SetPositionAndRotation(arenaCentre + Vector3.up * arenaLampHeight, Quaternion.LookRotation(Vector3.down, Vector3.forward));
        light.intensity = arenaLamp * arenaWeight;
        light.color = lampColor;
        light.range = 45f;
        light.spotAngle = 150f;
        light.innerSpotAngle = 60f;
    }

    /// The nearest lamp in reach that has no light yet.
    Lamp Nearest()
    {
        Lamp best = null;
        foreach (var lamp in lamps)
            if (lamp.away < fadeDistance.y && (best == null || lamp.away < best.away) && System.Array.IndexOf(lampOf, lamp) < 0) best = lamp;
        return best;
    }

    bool Farthest(int index)
    {
        foreach (var lamp in lampOf) if (lamp != null && lamp.away > lampOf[index].away) return false;
        return true;
    }
}
