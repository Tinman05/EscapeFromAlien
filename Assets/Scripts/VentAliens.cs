using System.Collections.Generic;
using UnityEngine;

/// Aliens in the vent. They only appear while the player is inside, so never before the hall grate is off.
/// Spawn points are the children of this object and can be moved.
public class VentAliens : MonoBehaviour
{
    public Alien alienPrefab;
    public AlienTarget target;
    public VentRoute vent;
    [Tooltip("ตัวแรกออกหลังเข้าช่องลมกี่วินาที")]
    public float firstDelay = 4f;
    [Tooltip("ออกหนึ่งตัวทุกกี่วินาที")]
    public float interval = 15f;
    [Tooltip("อยู่พร้อมกันได้มากสุดกี่ตัว")]
    public int maxAlive = 2;
    [Tooltip("เกิดห่างจากผู้เล่นตามทางเดินอย่างน้อย และไม่เกิน กี่เมตร")]
    public float minDistance = 8f;
    public float maxDistance = 40f;

    readonly List<Alien> alive = new List<Alien>();
    readonly List<Vector3> points = new List<Vector3>();
    float nextAt;
    bool running;

    public int Alive => alive.Count;
    public int Spawned { get; private set; }

    void Update()
    {
        bool inside = vent.hallGrate.IsOff && vent.PlayerInside && !vent.IsJumping && !target.health.IsDead;
        if (inside != running)
        {
            running = inside;
            if (running) nextAt = Time.time + firstDelay;
            else Clear();
        }
        if (!running || Time.time < nextAt) return;
        // With no free slot or no hidden place, look again shortly.
        nextAt = Time.time + (alive.Count < maxAlive && Spawn() ? interval : 0.5f);
    }

    bool Spawn()
    {
        points.Clear();
        foreach (Transform point in transform)
        {
            Vector3 at = point.position;
            if (!point.gameObject.activeSelf || target.CouldSeeAlienAt(at)) continue;
            float length = AlienArea.PathLength(at, target.Feet);
            if (length >= minDistance && length <= maxDistance) points.Add(at);
        }
        if (points.Count == 0) return false;
        var alien = Instantiate(alienPrefab, points[Random.Range(0, points.Count)], Quaternion.Euler(0f, Random.value * 360f, 0f));
        alien.Begin(target);
        alien.Died += a => alive.Remove(a);
        alive.Add(alien);
        alien.Alert();
        Spawned++;
        return true;
    }

    void Clear()
    {
        foreach (var alien in alive) if (alien) Destroy(alien.gameObject);
        alive.Clear();
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        foreach (Transform point in transform) Gizmos.DrawWireSphere(point.position + Vector3.up * 0.3f, 0.3f);
    }
}
