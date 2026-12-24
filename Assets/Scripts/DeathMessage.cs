using UnityEngine;

/// Shows a picture with text on the dark screen while the player who died is brought back.
public class DeathMessage : MonoBehaviour
{
    [Tooltip("รูปข้อความตอนตาย (เปลี่ยนรูปได้)")]
    public Texture2D picture;
    [Tooltip("กว้างกี่เมตร และห่างจากตากี่เมตร")]
    public float width = 1.1f, distance = 2f;
    public Material messageMaterial;
    public GameRestart restart;
    public Ending ending;

    static readonly int MapId = Shader.PropertyToID("_MainTex"), AlphaId = Shader.PropertyToID("_Alpha");
    MeshRenderer message;
    MaterialPropertyBlock block;

    public bool IsShowing => message && message.enabled;

    void LateUpdate()
    {
        bool show = restart.IsRestarting && !ending.IsPlaying && picture;
        if (!show)
        {
            if (message) message.enabled = false;
            return;
        }
        if (!message) Make();
        block.SetTexture(MapId, picture);
        block.SetFloat(AlphaId, restart.overlay.Fade);
        message.SetPropertyBlock(block);
        message.enabled = true;
    }

    void Make()
    {
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(quad.GetComponent<Collider>());
        quad.name = "DeathMessage";
        quad.transform.SetParent(Camera.main.transform, false);
        quad.transform.localPosition = Vector3.forward * distance;
        quad.transform.localScale = new Vector3(width, width * picture.height / picture.width, 1f);
        message = quad.GetComponent<MeshRenderer>();
        message.sharedMaterial = messageMaterial;
        message.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        block = new MaterialPropertyBlock();
    }
}
