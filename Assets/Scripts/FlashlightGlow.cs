using UnityEngine;

/// Makes something small easy to find: it glows softly while the flashlight is on. No need to point the light at it.
/// Stops for good once it was taken.
public class FlashlightGlow : MonoBehaviour
{
    public ArmScanner scanner;
    public Color color = Color.white;
    [Tooltip("ความแรงของแสงเรือง (0 = ไม่เรือง)")]
    [Range(0f, 4f)] public float glow = 1f;
    [Tooltip("ค่อยๆ ติดและดับในกี่วินาที")]
    public float fadeTime = 0.3f;
    [Tooltip("แสงนวลรอบของชิ้นเล็กๆ เช่น คีย์การ์ด (เว้นว่างได้)")]
    public Light halo;

    static readonly int ColorId = Shader.PropertyToID("_EmissionColor"), MapId = Shader.PropertyToID("_EmissionMap");
    MaterialPropertyBlock block;
    Renderer[] parts;
    Keycard card;
    float level, shown, haloStrength;

    void Awake()
    {
        card = GetComponent<Keycard>();
        if (halo)
        {
            haloStrength = halo.intensity;
            halo.enabled = false;
        }
        block = new MaterialPropertyBlock();
        parts = GetComponentsInChildren<Renderer>();
        // A material that never glowed ignores the colour below. Own copies, the files stay as they are.
        foreach (var part in parts)
            foreach (var material in part.materials)
            {
                if (material.IsKeywordEnabled("_EMISSION")) continue;
                material.EnableKeyword("_EMISSION");
                material.SetColor(ColorId, Color.black);
            }
    }

    void LateUpdate()
    {
        bool on = scanner && scanner.flashlight.enabled && !(card && card.IsCarried);
        level = Mathf.MoveTowards(level, on ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
        // Breathes a little, so it does not look like a lamp.
        float now = level * glow * (0.85f + 0.15f * Mathf.Sin(Time.time * 2.5f));
        if (Mathf.Abs(now - shown) < 0.005f && (now > 0f || shown == 0f)) return;
        shown = now;
        if (halo)
        {
            halo.enabled = now > 0f;
            halo.intensity = haloStrength * now / Mathf.Max(0.01f, glow);
        }
        if (now > 0f)
        {
            block.SetTexture(MapId, Texture2D.whiteTexture);
            block.SetColor(ColorId, color * now);
        }
        foreach (var part in parts) part.SetPropertyBlock(now > 0f ? block : null);
    }
}
