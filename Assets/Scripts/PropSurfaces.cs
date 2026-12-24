using System;
using UnityEngine;
using MetaCharacter = Oculus.Interaction.Locomotion.CharacterController;

/// Makes furniture solid. The models have no colliders of their own.
/// Builds invisible boxes when the game starts, so furniture can be moved freely in the scene.
/// Low boxes let cups and plushes rest on it. Tall ones stop the player, who cannot jump on top either.
/// Bullets and the baton pass through both. The aliens' paths go round the same furniture (AlienPathBaker).
[DefaultExecutionOrder(-70)]
public class PropSurfaces : MonoBehaviour
{
    public const int Layer = 9, SolidLayer = 10;
    /// Everything a weapon can hit.
    public const int WeaponMask = ~(1 << Layer | 1 << SolidLayer);

    [Tooltip("กลุ่มเฟอร์นิเจอร์ในฉาก")]
    public Transform[] furniture;
    [Tooltip("ชื่อชิ้นที่วางของได้ (ขึ้นต้นด้วยคำนี้)")]
    public string[] names = { "Table", "Seat", "CrateCube", "crate", "container", "Console", "Coffee_machine", "Snack_machine" };
    [Tooltip("เลเยอร์ของแก้วและตุ๊กตา")]
    public LayerMask props = 1 << 8;

    [Header("กันผู้เล่นเดินทะลุ")]
    public bool solid = true;
    [Tooltip("ของที่เตี้ยหรือแคบกว่านี้ เดินผ่านได้ (เมตร)")]
    public float smallestHeight = 0.35f, smallestWidth = 0.4f;
    [Tooltip("กล่องกันสูงจากพื้นกี่เมตร (สูงพอไม่ให้กระโดดขึ้น)")]
    public float solidHeight = 2.6f;
    [Tooltip("ต้นไม้กันเฉพาะกระถาง ไม่รวมใบ (สัดส่วนของความกว้าง)")]
    public float potWidth = 0.35f;
    public MetaCharacter character;
    public AlienPaths paths;

    public int SolidCount { get; private set; }

    void Awake()
    {
        foreach (var group in furniture)
            foreach (var part in group.GetComponentsInChildren<MeshFilter>())
            {
                if (!part.sharedMesh || part.GetComponent<Collider>()) continue;
                if (IsSurface(part.name)) Rest(part);
                if (solid) Block(part);
            }
        if (solid) character.LayerMask |= 1 << SolidLayer;
    }

    bool IsSurface(string part)
    {
        if (part.StartsWith("Console_screen")) return false;
        return Array.Exists(names, n => part.StartsWith(n, StringComparison.OrdinalIgnoreCase));
    }

    void Rest(MeshFilter part) => Add(part, Layer, part.sharedMesh.bounds).excludeLayers = ~props;

    /// A box from the floor up, for things that stand on the floor and are big enough to bump into.
    void Block(MeshFilter part)
    {
        var picture = part.GetComponent<MeshRenderer>();
        if (!picture || !picture.enabled || part.GetComponentInParent<Rigidbody>() || part.GetComponentInParent<Pickup>()) return;
        float floor = paths.transform.position.y;
        Bounds place = picture.bounds;
        if (place.min.y > floor + 0.5f || place.min.y < floor - 0.5f || place.max.y < floor + smallestHeight) return;
        if (Mathf.Max(place.size.x, place.size.z) < smallestWidth) return;

        Bounds box = part.sharedMesh.bounds;
        if (Array.IndexOf(paths.gates, part.transform) >= 0)
        {
            foreach (var machine in AlienPaths.GateMachines(part)) Raise(part, machine, floor);
            return;
        }
        if (part.sharedMesh.name.StartsWith("BambooPot"))
        {
            int up = UpAxis(part.transform);
            Vector3 size = box.size * potWidth;
            size[up] = box.size[up];
            box.size = size;
        }
        Raise(part, box, floor);
    }

    void Raise(MeshFilter part, Bounds box, float floor)
    {
        int up = UpAxis(part.transform);
        Vector3 axis = Vector3.zero;
        axis[up] = 1f;
        Vector3 inWorld = part.transform.TransformVector(axis);
        // Tilted things keep their own shape.
        if (Mathf.Abs(inWorld.normalized.y) > 0.95f)
        {
            float from = part.transform.InverseTransformPoint(new Vector3(part.transform.position.x, floor, part.transform.position.z))[up];
            float to = from + solidHeight / inWorld.y;
            Vector3 min = box.min, max = box.max;
            min[up] = Mathf.Min(from, to);
            max[up] = Mathf.Max(from, to);
            box.SetMinMax(min, max);
        }
        Add(part, SolidLayer, box).excludeLayers = ~0;
        SolidCount++;
    }

    static int UpAxis(Transform t)
    {
        Vector3 up = t.InverseTransformDirection(Vector3.up);
        up = new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z));
        return up.x > up.y && up.x > up.z ? 0 : up.y > up.z ? 1 : 2;
    }

    BoxCollider Add(MeshFilter part, int layer, Bounds shape)
    {
        var made = new GameObject(part.name) { layer = layer };
        made.transform.SetPositionAndRotation(part.transform.position, part.transform.rotation);
        made.transform.localScale = part.transform.lossyScale;
        made.transform.SetParent(transform, true);
        var box = made.AddComponent<BoxCollider>();
        box.center = shape.center;
        box.size = shape.size;
        return box;
    }
}
