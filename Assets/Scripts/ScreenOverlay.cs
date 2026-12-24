using UnityEngine;

/// Quad in front of the eyes: a short red glow at the edges when hurt, and a black fade for restarts.
[RequireComponent(typeof(MeshRenderer))]
public class ScreenOverlay : MonoBehaviour
{
    [Tooltip("ความเข้มของขอบแดงตอนโดนดาเมจ")]
    [Range(0f, 1f)] public float hurtStrength = 0.6f;
    [Tooltip("ขอบแดงจางหายในกี่วินาที")]
    public float hurtTime = 0.6f;

    /// 0 = clear, 1 = black.
    public float Fade { get; set; }
    public float Hurt { get; private set; }
    /// What it fades to.
    public Color FadeColor { get; set; } = Color.black;

    static readonly int HurtId = Shader.PropertyToID("_Hurt"), FadeId = Shader.PropertyToID("_Fade"), FadeColorId = Shader.PropertyToID("_FadeColor");
    MeshRenderer quad;
    MaterialPropertyBlock block;

    void Awake()
    {
        quad = GetComponent<MeshRenderer>();
        block = new MaterialPropertyBlock();
        Apply();
    }

    public void ShowHurt() => Hurt = hurtStrength;

    public void Clear() => Hurt = 0f;

    void LateUpdate()
    {
        Hurt = Mathf.MoveTowards(Hurt, 0f, hurtStrength / Mathf.Max(0.01f, hurtTime) * Time.deltaTime);
        Apply();
    }

    void Apply()
    {
        quad.enabled = Hurt > 0f || Fade > 0f;
        block.SetFloat(HurtId, Hurt);
        block.SetFloat(FadeId, Fade);
        block.SetColor(FadeColorId, FadeColor);
        quad.SetPropertyBlock(block);
    }
}
