using System.Collections.Generic;
using UnityEngine;

/// Moves every item to its own random spot when the game starts.
/// Spots are the grandchildren of this object: child = room, grandchild = spot.
/// Switch a room object off to stop using that room. Spots can be moved freely.
[DefaultExecutionOrder(-50)]
public class RandomPlacer : MonoBehaviour
{
    [Tooltip("ของที่จะสุ่มวาง แต่ละชิ้นออกหนึ่งครั้งเสมอ")]
    public Transform[] items;
    [Tooltip("ติ๊ก = แต่ละชิ้นต้องอยู่คนละห้อง")]
    public bool differentRooms;
    public Color gizmoColor = Color.yellow;

    void Start() => Place();

    public void Place()
    {
        var rooms = new List<List<Transform>>();
        foreach (Transform room in transform)
        {
            if (!room.gameObject.activeSelf) continue;
            var spots = new List<Transform>();
            foreach (Transform spot in room) if (spot.gameObject.activeSelf) spots.Add(spot);
            if (spots.Count == 0) continue;
            Shuffle(spots);
            rooms.Add(spots);
        }

        var chosen = new List<Transform>();
        if (differentRooms)
        {
            Shuffle(rooms);
            foreach (var spots in rooms) chosen.Add(spots[0]);
        }
        else
        {
            foreach (var spots in rooms) chosen.AddRange(spots);
            Shuffle(chosen);
        }

        if (chosen.Count < items.Length)
            Debug.LogWarning($"{name}: {items.Length} items but only {chosen.Count} spots", this);
        for (int i = 0; i < items.Length && i < chosen.Count; i++)
            items[i].SetPositionAndRotation(chosen[i].position, chosen[i].rotation);
    }

    static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    void OnDrawGizmos()
    {
        Gizmos.color = gizmoColor;
        foreach (Transform room in transform)
            if (room.gameObject.activeSelf)
                foreach (Transform spot in room)
                {
                    Gizmos.DrawWireSphere(spot.position, 0.15f);
                    Gizmos.DrawRay(spot.position, spot.forward * 0.4f);
                }
    }
}
