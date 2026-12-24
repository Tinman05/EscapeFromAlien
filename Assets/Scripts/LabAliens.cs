using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// Aliens on the lab level: a few in every room, one guard in each side passage who runs out when the player
/// comes past, and a slow stream that arrives one at a time over the crates at the start or out of a side passage.
public class LabAliens : MonoBehaviour
{
    enum Kind { Room, Guard, Stream }

    class Place
    {
        public AlienArea area;
        public int left;      // room: aliens still to be killed
        public bool guardDead; // side passage: its guard was killed
        public readonly List<Entry> alive = new List<Entry>();
    }

    class Entry
    {
        public Alien alien;
        public Kind kind;
        public Place place;
        public float seenAt = -1f; // when the player came past or into view
    }

    public Alien alienPrefab;
    public AlienTarget target;
    public LiftSequence lift;
    public VentRoute vent;
    [Tooltip("มีพร้อมกันได้มากสุดกี่ตัวในชั้นแล็บ")]
    public int maxAlive = 8;
    [Tooltip("เกิดห่างจากผู้เล่นอย่างน้อยกี่เมตร")]
    public float minDistance = 8f;

    [Header("ในห้อง 1–6 (ลูกแต่ละตัว = หนึ่งห้อง)")]
    public Transform rooms;
    public int perRoomMin = 1;
    public int perRoomMax = 2;
    [Tooltip("ออกเมื่อผู้เล่นห่างจากประตูห้องไม่เกินกี่เมตร")]
    public float roomDistance = 16f;

    [Tooltip("ห้องที่เดินผ่านโดยไม่เข้า: รอกี่วินาทีจึงออกตาม และเว้นห่างกันอย่างน้อยเท่านี้")]
    [FormerlySerializedAs("behindWait")]
    public float roomWait = 12f;

    [Header("ตัวเฝ้าทางแยก (ลูกแต่ละตัว = หนึ่งทางแยก ย้ายจุดยืนได้ที่ลูกชื่อ Guard)")]
    public Transform outerAreas;
    [Tooltip("ผู้เล่นเดินผ่านปากทางแยก วัดจากกลางปากทางไปทางซ้าย-ขวากี่เมตร จึงวิ่งออกมา")]
    public float guardPassWidth = 5f;

    [Header("ตัวที่ตามมาเรื่อยๆ (ข้ามกล่องที่จุดเกิด หรือมาจากทางแยก)")]
    [Tooltip("ตัวแรกมาหลังเริ่มเล่นกี่วินาที")]
    public float firstArrival = 60f;
    [Tooltip("ตัวต่อไปมาห่างกันอย่างน้อยกี่วินาที")]
    public float arrivalGap = 20f;
    [Tooltip("ตัวที่ตามมายังออกได้ถ้ามีตัวไล่อยู่น้อยกว่านี้ (ห้องและตัวเฝ้าใช้ Max Chasing ของ AlienTarget)")]
    public int arrivalMaxChasing = 4;
    [Tooltip("มาจากทางแยกที่ห่างผู้เล่นไม่เกินกี่เมตร")]
    public float outerDistance = 45f;
    [Tooltip("จุดกระโดดข้ามกล่อง (ลูก = ฝั่ง, ลูกของฝั่ง = Start และ Landing)")]
    public Transform barriers;
    [Tooltip("ไม่ลงใกล้ผู้เล่นกว่านี้ (เมตร)")]
    public float barrierClearance = 5f;
    public float jumpHeight = 4.3f;
    public float jumpTime = 1.3f;

    readonly List<Place> roomPlaces = new List<Place>();
    readonly List<Place> outerPlaces = new List<Place>();
    readonly List<Entry> active = new List<Entry>();
    float playTime, nextTick, nextArrival, nextFollow;
    int barrierSide;
    bool running, releasing;

    public int Alive => active.Count;
    public float PlayTime => playTime;

    void Start()
    {
        Collect(rooms, roomPlaces);
        Collect(outerAreas, outerPlaces);
        StartOver();
    }

    static void Collect(Transform parent, List<Place> places)
    {
        foreach (var area in parent.GetComponentsInChildren<AlienArea>()) places.Add(new Place { area = area });
    }

    void OnEnable() => target.health.OnDied.AddListener(OnPlayerDied);

    void OnDisable() => target.health.OnDied.RemoveListener(OnPlayerDied);

    /// Dying on this level brings everything back, also the aliens that were killed.
    void OnPlayerDied()
    {
        if (running) StartOver();
    }

    void StartOver()
    {
        while (active.Count > 0) Remove(active[0]);
        foreach (var place in roomPlaces) place.left = Random.Range(perRoomMin, perRoomMax + 1);
        foreach (var place in outerPlaces) place.guardDead = false;
        playTime = nextFollow = 0f;
        nextArrival = firstArrival;
    }

    bool PlayerIsHere()
    {
        return lift.Current < LiftSequence.Step.Riding && !vent.PlayerInside && !vent.IsJumping
            && !target.health.IsDead && Mathf.Abs(target.Feet.y - transform.position.y) < 1.5f;
    }

    void Update()
    {
        bool here = PlayerIsHere();
        if (!here && running) while (active.Count > 0) Remove(active[0]);
        running = here;
        if (!running) return;
        playTime += Time.deltaTime;
        if (Time.time < nextTick) return;
        nextTick = Time.time + 0.2f;

        foreach (var place in roomPlaces) TickRoom(place);
        foreach (var place in outerPlaces) TickGuard(place);
        if (playTime < nextArrival) return;
        nextArrival = playTime + (AddArrival() ? arrivalGap : 1f);
    }

    void TickRoom(Place place)
    {
        float distance = target.Distance(place.area.entrance.position);
        if (distance > roomDistance + 25f) SendAwayWaiting(place);
        if (Entered(place)) LetGo(place);
        else FollowFrom(place);
        if (distance > roomDistance || place.alive.Count >= place.left) return;
        if (place.alive.Count >= perRoomMin && AnotherRoomNeedsMore(place)) return;
        if (!FindPoint(place, out Vector3 point)) return;
        if (active.Count >= maxAlive + Count(Kind.Guard) && !MakeRoom(place)) return;
        Add(Kind.Room, place, point);
    }

    /// The player went through the door, instead of walking past it.
    bool Entered(Place place)
    {
        Vector3 middle = place.area.transform.position, way = place.area.entrance.position - middle;
        way.y = 0f;
        return target.Distance(middle) < way.magnitude + 1f;
    }

    static void LetGo(Place place)
    {
        foreach (var entry in place.alive) entry.alien.Patient = false;
    }

    /// Every room near the player gets its smallest number before one gets more.
    bool AnotherRoomNeedsMore(Place place)
    {
        foreach (var other in roomPlaces)
            if (other != place && target.Distance(other.area.entrance.position) <= roomDistance
                && other.alive.Count < Mathf.Min(perRoomMin, other.left)) return true;
        return false;
    }

    /// One alien stands in every side passage from the start. It runs out as soon as the player comes past,
    /// also when they did not see each other. With the flashlight off they can sneak past. A killed one stays dead until the level starts again.
    void TickGuard(Place place)
    {
        if (place.alive.Count == 0)
        {
            Vector3 stand = place.area.GuardPlace;
            if (!place.guardDead && !target.CouldSeeAlienAt(stand) && target.Distance(stand) >= minDistance) Add(Kind.Guard, place, stand);
            return;
        }
        var guard = place.alive[0];
        if (guard.seenAt < 0f && target.Shows && PassingBy(place)) guard.seenAt = playTime;
        // With enough of them after the player already, it comes when one is dead.
        if (guard.seenAt >= 0f && !target.HasEnoughChasers) guard.alien.Alert();
    }

    bool PassingBy(Place place)
    {
        Vector3 entrance = place.area.entrance.position, inwards = place.area.transform.position - entrance, to = target.Feet - entrance;
        inwards.y = to.y = 0f;
        inwards.Normalize();
        float deep = Vector3.Dot(to, inwards);
        // The corridor is 9 m wide, and the far wall counts too.
        return deep > -12f && (to - inwards * deep).magnitude < guardPassWidth;
    }

    /// Those in a room the player walked past come after them, but with a head start and one at a time.
    void FollowFrom(Place place)
    {
        for (int i = 0; i < place.alive.Count; i++)
        {
            var entry = place.alive[i];
            if (!entry.alien.IsWaiting) continue;
            if (entry.seenAt < 0f && entry.alien.NoticesPlayer()) entry.seenAt = playTime;
            if (entry.seenAt < 0f || playTime < entry.seenAt + roomWait || playTime < nextFollow || target.HasEnoughChasers) continue;
            releasing = true;
            entry.alien.Patient = false;
            entry.alien.Alert();
            releasing = false;
            nextFollow = playTime + roomWait;
        }
    }

    /// The stream: one more alien, over the crates at the start or out of a side passage.
    bool AddArrival()
    {
        if (target.Chasers >= arrivalMaxChasing) return false;
        if (Count(Kind.Guard) + maxAlive <= active.Count && !MakeRoom(null)) return false;
        bool cratesFirst = Random.value < 0.5f;
        return cratesFirst ? AddOverCrates() || AddFromPassage() : AddFromPassage() || AddOverCrates();
    }

    bool AddFromPassage()
    {
        int first = Random.Range(0, outerPlaces.Count);
        for (int i = 0; i < outerPlaces.Count; i++)
        {
            var place = outerPlaces[(first + i) % outerPlaces.Count];
            if (target.Distance(place.area.entrance.position) > outerDistance || !FindPoint(place, out Vector3 point)) continue;
            Add(Kind.Stream, null, point).Alert();
            nextFollow = playTime + roomWait;
            return true;
        }
        return false;
    }

    bool AddOverCrates()
    {
        for (int i = 0; i < barriers.childCount; i++)
        {
            Transform side = barriers.GetChild((barrierSide + i) % barriers.childCount);
            if (!side.gameObject.activeSelf) continue;
            Vector3 landing = side.GetChild(1).position;
            if (target.Distance(landing) < barrierClearance || !IsFree(landing, 2f)) continue;
            Add(Kind.Stream, null, side.GetChild(0).position).JumpTo(landing, jumpHeight, jumpTime);
            nextFollow = playTime + roomWait;
            barrierSide = (barrierSide + i + 1) % barriers.childCount;
            return true;
        }
        return false;
    }

    /// Frees one slot by taking away an alien the player cannot see: the least important one, farthest first.
    bool MakeRoom(Place wanting)
    {
        Entry best = null;
        float bestScore = 0f;
        foreach (var entry in active)
        {
            if (entry.place != null && entry.place == wanting) continue;
            if (entry.kind == Kind.Guard) continue;
            // Two rooms facing each other must not keep taking each other's slots.
            if (entry.kind == Kind.Room && target.Distance(entry.place.area.entrance.position) <= roomDistance) continue;
            Vector3 at = entry.alien.transform.position;
            float distance = target.Distance(at);
            if (distance < minDistance || target.CouldSeeAlienAt(at)) continue;
            float score = distance + (entry.alien.IsWaiting ? 1000f : 0f);
            if (score <= bestScore) continue;
            best = entry;
            bestScore = score;
        }
        if (best == null) return false;
        Remove(best);
        return true;
    }

    void SendAwayWaiting(Place place)
    {
        for (int i = place.alive.Count - 1; i >= 0; i--)
            if (place.alive[i].alien.IsWaiting && !target.CouldSeeAlienAt(place.alive[i].alien.transform.position)) Remove(place.alive[i]);
    }

    bool FindPoint(Place place, out Vector3 point)
    {
        for (int i = 0; i < 12; i++)
            if (place.area.TryPoint(out point) && target.Distance(point) >= minDistance && !target.CouldSeeAlienAt(point) && IsFree(point, 2f))
                return true;
        point = default;
        return false;
    }

    bool IsFree(Vector3 point, float space)
    {
        foreach (var entry in active)
            if ((entry.alien.transform.position - point).sqrMagnitude < space * space) return false;
        return true;
    }

    Alien Add(Kind kind, Place place, Vector3 point)
    {
        // Waiting aliens look towards the way the player will come from, give or take.
        Vector3 to = place != null ? place.area.entrance.position - point : Vector3.forward;
        to.y = 0f;
        var facing = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to : Vector3.forward) * Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f);
        var entry = new Entry { alien = Instantiate(alienPrefab, point, facing), kind = kind, place = place };
        entry.alien.Begin(target);
        entry.alien.Patient = kind == Kind.Room;
        entry.alien.Died += _ =>
        {
            if (kind == Kind.Room) place.left--;
            if (kind == Kind.Guard) place.guardDead = true;
            Forget(entry);
        };
        if (kind == Kind.Room) entry.alien.Noticed += _ => { if (!releasing && target.Shows) AlertAll(place); };
        active.Add(entry);
        place?.alive.Add(entry);
        return entry.alien;
    }

    void AlertAll(Place place)
    {
        foreach (var entry in place.alive)
        {
            if (entry.alien.IsWaiting && target.HasEnoughChasers) return;
            entry.alien.Patient = false;
            entry.alien.Alert();
        }
    }

    void Remove(Entry entry)
    {
        Forget(entry);
        if (entry.alien) Destroy(entry.alien.gameObject);
    }

    void Forget(Entry entry)
    {
        active.Remove(entry);
        entry.place?.alive.Remove(entry);
    }

    int Count(Kind kind)
    {
        int n = 0;
        foreach (var entry in active) if (entry.kind == kind) n++;
        return n;
    }
}
