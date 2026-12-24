using UnityEngine;
using UnityEngine.AI;

/// Where aliens can walk. The data is rebuilt from the scene by Assets/Editor/AlienPathBaker
/// when the scene is saved or Play is pressed, so moved furniture is always taken into account.
[DefaultExecutionOrder(-100)]
public class AlienPaths : MonoBehaviour
{
    [Tooltip("ชั้นแล็บ")]
    public NavMeshData lab;
    public Bounds labBounds;
    public float labRadius = 0.5f;
    [Tooltip("ช่องลม")]
    public NavMeshData vent;
    public Bounds ventBounds;
    public float ventRadius = 0.35f;
    [Tooltip("ของแต่งที่ต้องเดินอ้อม (ไม่มี Collider จึงใช้กรอบของโมเดล)")]
    public Transform[] decor;
    [Tooltip("ซุ้มประตูที่เดินทะลุตรงกลางได้ (กันเฉพาะเครื่องสองข้าง)")]
    public Transform[] gates;

    /// Area number of the floor inside a gate: aliens walk there but never appear there.
    public const int GateArea = 2;

    /// The machines at both ends of a gate, in the gate's own space. The ring and stairs between them stay open.
    public static Bounds[] GateMachines(MeshFilter gate)
    {
        const float machineWidth = 0.27f; // of the whole width
        Bounds machines = gate.sharedMesh.GetSubMesh(0).bounds;
        Vector3 scale = gate.transform.lossyScale;
        int wide = 0;
        for (int i = 1; i < 3; i++)
            if (Mathf.Abs(machines.size[i] * scale[i]) > Mathf.Abs(machines.size[wide] * scale[wide])) wide = i;
        Vector3 size = machines.size, left = machines.center, right = machines.center;
        size[wide] *= machineWidth;
        left[wide] -= (machines.size[wide] - size[wide]) * 0.5f;
        right[wide] += (machines.size[wide] - size[wide]) * 0.5f;
        return new[] { new Bounds(left, size), new Bounds(right, size) };
    }

    NavMeshDataInstance labInstance, ventInstance;

    void OnEnable()
    {
        labInstance = NavMesh.AddNavMeshData(lab);
        ventInstance = NavMesh.AddNavMeshData(vent);
    }

    void OnDisable()
    {
        labInstance.Remove();
        ventInstance.Remove();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(labBounds.center, labBounds.size);
        Gizmos.DrawWireCube(ventBounds.center, ventBounds.size);
    }
}
