using UnityEngine;

/// Holding the left controller's menu button switches god mode during play. A short press does nothing.
public class GodModeButton : MonoBehaviour
{
    public PlayerHealth health;
    [Tooltip("ปุ่มบนคอนโทรลเลอร์ (Start = ปุ่มเมนูสามขีดข้างซ้าย)")]
    public OVRInput.RawButton button = OVRInput.RawButton.Start;
    [Tooltip("กดค้างกี่วินาที")]
    public float holdTime = 2f;
    [Tooltip("ข้อความในจอขึ้นกี่วินาที")]
    public float messageTime = 1.5f;
    public Texture2D onPicture, offPicture;
    public Material messageMaterial;

    static readonly int MapId = Shader.PropertyToID("_MainTex");
    MeshRenderer message;
    MaterialPropertyBlock block;
    float held, hideAt;
    bool done, shown;

    void Start() => shown = health.godMode;

    void Update()
    {
        Tick(OVRInput.Get(button), Time.unscaledDeltaTime);
        // Also when the box in the Inspector was ticked during play.
        if (shown != health.godMode)
        {
            shown = health.godMode;
            Show(shown ? onPicture : offPicture);
        }
        if (message && message.enabled && Time.unscaledTime >= hideAt) message.enabled = false;
    }

    /// Switches once per hold.
    public void Tick(bool pressed, float dt)
    {
        if (!pressed)
        {
            held = 0f;
            done = false;
            return;
        }
        held += dt;
        if (done || held < holdTime) return;
        done = true;
        health.godMode = !health.godMode;
    }

    void Show(Texture2D picture)
    {
        if (!message)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(quad.GetComponent<Collider>());
            quad.name = "GodModeMessage";
            quad.transform.SetParent(Camera.main.transform, false);
            quad.transform.localPosition = new Vector3(0f, -0.22f, 1.2f);
            quad.transform.localScale = new Vector3(0.3f, 0.3f * picture.height / picture.width, 1f);
            message = quad.GetComponent<MeshRenderer>();
            message.sharedMaterial = messageMaterial;
            message.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            block = new MaterialPropertyBlock();
        }
        block.SetTexture(MapId, picture);
        message.SetPropertyBlock(block);
        message.enabled = true;
        hideAt = Time.unscaledTime + messageTime;
    }
}
