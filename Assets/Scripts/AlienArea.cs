using UnityEngine;
using UnityEngine.AI;

/// Box on the floor where aliens may appear. Move, turn or resize it freely.
public class AlienArea : MonoBehaviour
{
    [Tooltip("กว้าง x ยาว (เมตร) ลูกศรน้ำเงินคือด้านยาว")]
    public Vector2 size = new Vector2(6f, 6f);
    [Tooltip("ปากประตูหรือปากช่องด้านทางเดิน")]
    public Transform entrance;
    [Tooltip("จุดที่ตัวเฝ้ายืน (เฉพาะทางแยก) เว้นว่าง = กลางกรอบ")]
    public Transform guard;

    public Vector3 GuardPlace => NavMesh.SamplePosition(guard ? guard.position : transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas) ? hit.position : transform.position;

    /// A random place in the box where an alien can stand and from where it can walk to the entrance.
    public bool TryPoint(out Vector3 point)
    {
        point = default;
        Vector3 local = new Vector3((Random.value - 0.5f) * size.x, 0f, (Random.value - 0.5f) * size.y);
        if (!NavMesh.SamplePosition(transform.TransformPoint(local), out NavMeshHit hit, 0.7f, NavMesh.AllAreas & ~(1 << AlienPaths.GateArea))) return false;
        point = hit.position;
        return PathLength(point, entrance.position) < float.PositiveInfinity;
    }

    /// Length of the walk between two places, or infinity when there is no complete way.
    public static float PathLength(Vector3 from, Vector3 to)
    {
        var path = new NavMeshPath();
        if (!NavMesh.SamplePosition(to, out NavMeshHit end, 1.5f, NavMesh.AllAreas)) return float.PositiveInfinity;
        if (!NavMesh.CalculatePath(from, end.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
            return float.PositiveInfinity;
        float length = 0f;
        var corners = path.corners;
        for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
        return length;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.2f, 0.1f, 1f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.up * 0.5f, new Vector3(size.x, 1f, size.y));
        Gizmos.matrix = Matrix4x4.identity;
        if (entrance) Gizmos.DrawLine(transform.position + Vector3.up * 0.5f, entrance.position + Vector3.up * 0.5f);
    }
}
