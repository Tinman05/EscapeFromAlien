using UnityEngine;

/// Tracer lines and hit marks shared by all weapons. Everything is reused, nothing is created while playing.
public class ShotEffects : MonoBehaviour
{
    public Material tracerMaterial;
    public Material markMaterial;
    public Material sparkMaterial;
    [Tooltip("เส้นกระสุนค้างกี่วินาที")]
    public float tracerTime = 0.06f;
    [Tooltip("รอยกระสุนบนกำแพงค้างกี่วินาที")]
    public float markTime = 6f;
    [Tooltip("ประกายตอนโดนบอสค้างกี่วินาที")]
    public float sparkTime = 0.15f;
    public float markSize = 0.08f;
    public float sparkSize = 0.5f;

    const int Count = 24;
    readonly LineRenderer[] tracers = new LineRenderer[Count];
    readonly MeshRenderer[] marks = new MeshRenderer[Count];
    readonly float[] tracerEnd = new float[Count];
    readonly float[] markEnd = new float[Count];
    int nextTracer, nextMark;

    void Awake()
    {
        var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        for (int i = 0; i < Count; i++)
        {
            var line = new GameObject("Tracer").AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = tracerMaterial;
            line.widthMultiplier = 0.012f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.enabled = false;
            tracers[i] = line;

            var mark = new GameObject("Mark");
            mark.transform.SetParent(transform, false);
            mark.AddComponent<MeshFilter>().sharedMesh = quad;
            marks[i] = mark.AddComponent<MeshRenderer>();
            marks[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            marks[i].enabled = false;
        }
    }

    public void Tracer(Vector3 from, Vector3 to)
    {
        var line = tracers[nextTracer];
        line.SetPosition(0, from);
        line.SetPosition(1, to);
        line.enabled = true;
        tracerEnd[nextTracer] = Time.time + tracerTime;
        nextTracer = (nextTracer + 1) % Count;
    }

    public void Mark(Vector3 point, Vector3 normal, bool onBoss)
    {
        var mark = marks[nextMark];
        mark.sharedMaterial = onBoss ? sparkMaterial : markMaterial;
        mark.transform.SetPositionAndRotation(point + normal * 0.01f, Quaternion.LookRotation(-normal));
        mark.transform.localScale = Vector3.one * (onBoss ? sparkSize : markSize);
        mark.enabled = true;
        markEnd[nextMark] = Time.time + (onBoss ? sparkTime : markTime);
        nextMark = (nextMark + 1) % Count;
    }

    void Update()
    {
        for (int i = 0; i < Count; i++)
        {
            if (tracers[i].enabled && Time.time >= tracerEnd[i]) tracers[i].enabled = false;
            if (marks[i].enabled && Time.time >= markEnd[i]) marks[i].enabled = false;
        }
    }
}
