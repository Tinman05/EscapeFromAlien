using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// After the boss is dead: victory text, credits, and then the game starts again from the beginning.
/// The text is in pictures (Assets/Ending), because Thai vowels and tone marks land in the wrong place in the game's own text.
public class Ending : MonoBehaviour
{
    [Header("รูปข้อความ (ข้อความต้นฉบับอยู่ใน Assets/Ending/credits_source.txt)")]
    public Texture2D victory;
    public Texture2D names, namesWithNumbers, sources;
    [Tooltip("ติ๊ก = มีรหัสนักศึกษา ไม่ติ๊ก = มีแต่ชื่อ")]
    public bool showNumbers = true;

    [Header("เวลา (วินาที)")]
    [Tooltip("รอหลังบอสล้มลงจนหมด")]
    public float waitAfterDeath = 2f;
    public float victoryTime = 5f, namesTime = 9f, sourcesTime = 8f, fadeTime = 0.8f;
    [Tooltip("กด A ค้างกี่วินาทีเพื่อข้ามไปเริ่มเกมใหม่")]
    public float holdToSkip = 1f;

    [Header("แผ่นข้อความ")]
    [Tooltip("ห่างจากผู้เล่นกี่เมตร")]
    public float distance = 2.7f;
    public float width = 2.1f;
    [Tooltip("ฉากหลังมืดลงแค่ไหนตอนเครดิต (1 = ดำสนิท)")]
    [Range(0f, 1f)] public float darkness = 0.9f;

    [Header("ในฉาก")]
    public Material panelMaterial;
    public BossHealth boss;
    public GameRestart restart;
    public ScreenOverlay overlay;
    public LabAliens labAliens;
    public VentAliens ventAliens;

    public bool IsPlaying { get; private set; }

    static readonly int MapId = Shader.PropertyToID("_MainTex"), AlphaId = Shader.PropertyToID("_Alpha");
    MeshRenderer panel;
    MaterialPropertyBlock block;
    Transform head;
    float held, yaw;
    bool skip;

    void OnEnable() => boss.OnDied.AddListener(Begin);

    void OnDisable() => boss.OnDied.RemoveListener(Begin);

    void Begin()
    {
        if (!IsPlaying) StartCoroutine(Play());
    }

    IEnumerator Play()
    {
        IsPlaying = true;
        labAliens.enabled = ventAliens.enabled = false;
        foreach (var alien in Alien.All.ToArray()) Destroy(alien.gameObject);
        yield return new WaitForSeconds(boss.deathTime + waitAfterDeath);
        // Died together with the boss: they come back first, and the win counts.
        while (restart.IsRestarting) yield return null;

        MakePanel();
        yield return Page(victory, victoryTime);
        yield return Darken(darkness);
        yield return Page(showNumbers ? namesWithNumbers : names, namesTime);
        yield return Page(sources, sourcesTime);
        panel.enabled = false;
        yield return Darken(1f);
        StartAgain();
    }

    void MakePanel()
    {
        head = Camera.main.transform;
        yaw = head.eulerAngles.y;
        block = new MaterialPropertyBlock();
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(quad.GetComponent<Collider>());
        quad.name = "EndingPanel";
        quad.transform.SetParent(transform, false);
        panel = quad.GetComponent<MeshRenderer>();
        panel.sharedMaterial = panelMaterial;
        panel.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        panel.receiveShadows = false;
        panel.enabled = false;
        Place(true);
    }

    IEnumerator Page(Texture2D picture, float time)
    {
        if (!picture) yield break;
        block.SetTexture(MapId, picture);
        panel.transform.localScale = new Vector3(width, width * picture.height / picture.width, 1f);
        for (float t = 0f; t < time && !skip; t += Time.deltaTime)
        {
            block.SetFloat(AlphaId, Mathf.Clamp01(Mathf.Min(t, time - t) / Mathf.Max(0.01f, fadeTime)));
            panel.SetPropertyBlock(block);
            panel.enabled = true;
            yield return null;
        }
        panel.enabled = false;
    }

    IEnumerator Darken(float target)
    {
        while (!Mathf.Approximately(overlay.Fade, target))
        {
            overlay.Fade = Mathf.MoveTowards(overlay.Fade, target, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
            yield return null;
        }
    }

    void Update()
    {
        if (!panel) return;
        Tick(OVRInput.Get(OVRInput.RawButton.A), Time.deltaTime);
        Place(false);
    }

    /// A short press never skips.
    public void Tick(bool button, float dt)
    {
        held = button ? held + dt : 0f;
        if (held >= holdToSkip) skip = true;
    }

    /// Stays put while the player looks around a little, and drifts after them when they turn away.
    void Place(bool now)
    {
        float away = Mathf.DeltaAngle(yaw, head.eulerAngles.y);
        if (now) yaw = head.eulerAngles.y;
        else if (Mathf.Abs(away) > 25f) yaw += away * Mathf.Min(1f, Time.deltaTime * 1.5f);
        Vector3 wanted = head.position + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * distance;
        panel.transform.position = now ? wanted : Vector3.Lerp(panel.transform.position, wanted, Mathf.Min(1f, Time.deltaTime * 3f));
        panel.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    static void StartAgain()
    {
        var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
        // Works in the Editor also when the scene is not in the build list. Loads the scene as it was last saved.
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(scene.buildIndex);
#endif
    }
}
