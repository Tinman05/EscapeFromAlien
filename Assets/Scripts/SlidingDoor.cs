using System.Collections;
using UnityEngine;

/// Moves its parts between their closed places (where they are in the scene) and an open offset.
/// The colliders move with the parts, so a closed door also stops walking and teleporting.
public class SlidingDoor : MonoBehaviour
{
    [System.Serializable]
    public struct Part
    {
        public Transform transform;
        [Tooltip("เลื่อนไปทางไหนตอนเปิด (เมตร)")]
        public Vector3 openOffset;
    }

    public Part[] parts;
    [Tooltip("ใช้เวลาเปิดหรือปิดกี่วินาที")]
    public float moveTime = 1.5f;
    [Tooltip("ซ่อนบานตอนเปิดสุด (ใช้กับบานที่โผล่พ้นกำแพง)")]
    public bool hideWhenOpen;

    /// 0 = closed, 1 = open.
    public float Openness { get; private set; }

    Vector3[] closed;

    void Awake()
    {
        closed = new Vector3[parts.Length];
        for (int i = 0; i < parts.Length; i++) closed[i] = parts[i].transform.position;
    }

    public IEnumerator Open() => MoveTo(1f);

    public IEnumerator Close() => MoveTo(0f);

    IEnumerator MoveTo(float target)
    {
        Show(true);
        while (!Mathf.Approximately(Openness, target))
        {
            Openness = Mathf.MoveTowards(Openness, target, Time.deltaTime / Mathf.Max(0.01f, moveTime));
            float t = Mathf.SmoothStep(0f, 1f, Openness);
            for (int i = 0; i < parts.Length; i++) parts[i].transform.position = closed[i] + parts[i].openOffset * t;
            yield return null;
        }
        if (hideWhenOpen && target > 0.5f) Show(false);
    }

    void Show(bool visible)
    {
        foreach (var part in parts)
            foreach (var r in part.transform.GetComponentsInChildren<Renderer>()) r.enabled = visible;
    }
}
