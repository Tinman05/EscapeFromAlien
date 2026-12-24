using UnityEngine;

/// The lamps along the right way through the vent. A soft wave runs over them towards the exit, so one look tells
/// which way to go. The children are the lamps, in order from the hall to the boss room.
public class VentLights : MonoBehaviour
{
    public VentRoute vent;
    [Tooltip("แสงจางๆ ที่ตะแกรงทางออก")]
    public Light exitLight;
    [Tooltip("ความสว่างตอนปกติ และตอนคลื่นแสงวิ่งผ่าน")]
    public float dim = 0.55f;
    public float bright = 1.7f;
    [Tooltip("คลื่นแสงวิ่งไปทางออกเร็วกี่เมตรต่อวินาที")]
    public float speed = 5f;
    [Tooltip("คลื่นห่างกันกี่เมตร")]
    public float spacing = 14f;

    static readonly int ColorId = Shader.PropertyToID("_EmissionColor");
    Renderer[] lamps;
    int[] slots;
    float[] along;
    Color[] colors;
    MaterialPropertyBlock block;

    void Start()
    {
        block = new MaterialPropertyBlock();
        int count = transform.childCount;
        lamps = new Renderer[count];
        slots = new int[count];
        along = new float[count];
        colors = new Color[count];
        for (int i = 0; i < count; i++)
        {
            lamps[i] = transform.GetChild(i).GetComponentInChildren<Renderer>();
            if (i > 0) along[i] = along[i - 1] + Vector3.Distance(transform.GetChild(i).position, transform.GetChild(i - 1).position);
            var materials = lamps[i].sharedMaterials;
            for (int m = 0; m < materials.Length; m++)
                if (materials[m] && materials[m].IsKeywordEnabled("_EMISSION")) slots[i] = m;
            colors[i] = materials[slots[i]].GetColor(ColorId);
        }
        if (exitLight) exitLight.enabled = false;
    }

    void Update()
    {
        bool on = vent.IsActive;
        if (exitLight && exitLight.enabled != on) exitLight.enabled = on;
        if (!on) return;
        for (int i = 0; i < lamps.Length; i++)
        {
            // How far behind the front of the wave this lamp is, 0..1.
            float phase = Mathf.Repeat(Time.time * speed - along[i], spacing) / spacing;
            float wave = phase < 0.12f ? phase / 0.12f : Mathf.Pow(1f - (phase - 0.12f) / 0.88f, 2f);
            block.SetColor(ColorId, colors[i] * Mathf.Lerp(dim, bright, Mathf.SmoothStep(0f, 1f, wave)));
            lamps[i].SetPropertyBlock(block, slots[i]);
        }
    }
}
