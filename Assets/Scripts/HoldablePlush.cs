using Oculus.Interaction;
using UnityEngine;

/// Plushes and cups. Meta's Grabbable does the holding. This lets the thing rest where it was placed until it is
/// first held, makes throwing it easy, and lets a thrown plush hurt an enemy (a cup does that itself, BreakableCup).
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Rigidbody), typeof(Grabbable))]
public class HoldablePlush : MonoBehaviour
{
    [Header("การขว้าง")]
    [Tooltip("แรงขว้าง (มากขึ้น = ไกลขึ้น 1 = สะบัดเบาๆ ราว 5 เมตร เหวี่ยงเต็มแขน 10 เมตรขึ้นไป)")]
    public float throwStrength = 1f;
    [Tooltip("ขว้างได้เร็วสุด (เมตร/วินาที)")]
    public float topSpeed = 16f;
    [Tooltip("มือช้ากว่านี้ = วางหรือปล่อยเฉยๆ (เมตร/วินาที)")]
    public float placeSpeed = 0.8f;
    [Tooltip("ช่วยเบนเข้าหาศัตรูที่อยู่ห่างจากแนวขว้างไม่เกินกี่องศา (0 = ไม่ช่วย)")]
    public float aimHelp = 15f;
    public float aimDistance = 15f;
    [Tooltip("ดาเมจของตุ๊กตาต่อการขว้างหนึ่งครั้ง (แก้วใช้ค่าของตัวเอง)")]
    public float damage = 25f;

    [Header("โดนยิงหรือโดนกระบอง (แก้วแตก)")]
    [Tooltip("กระเด็นเร็วขึ้นกี่เมตร/วินาที ต่อดาเมจ 1 หน่วยที่โดน")]
    public float knockPerDamage = 0.08f;
    [Tooltip("กระเด็นเร็วสุด (เมตร/วินาที)")]
    public float topKnock = 7f;

    // The arm is fastest a little before the hand lets go, or a little after.
    const float LookBack = 0.3f, StillThrowing = 0.08f, HitSpeed = 3f, KnockPause = 0.08f;

    /// Every one in the game now, for the hands.
    public static readonly System.Collections.Generic.List<HoldablePlush> All = new System.Collections.Generic.List<HoldablePlush>();
    static PlayerHand[] hands;

    Rigidbody body;
    Grabbable grabbable;
    PlayerHand hand;
    Vector3 inHand;
    float releasedAt = -1f, thrownSpeed;
    bool wasHeld, breaks, canHurt, report;
    Collider[] parts;
    GameRestart restart;
    Vector3 homePosition;
    Quaternion homeRotation;
    bool moved;
    float knockedAt = -1f, nextKnock;
    AlienPaths paths;
    Keycard card;

    public bool IsHeld => grabbable.SelectingPointsCount > 0;

    /// Bullets and the baton go through small things: those get knocked away, a cup breaks. False = something else, that stops them.
    public static bool IsSmall(Collider struck, out HoldablePlush thing)
    {
        thing = struck.GetComponentInParent<HoldablePlush>();
        return thing || struck.GetComponent<CupPiece>();
    }

    /// Hit by a shot or the baton. A knocked plush hurts nobody: canHurt is only for throwing.
    public void Knock(Vector3 along, float power)
    {
        if (IsHeld || Time.time < nextKnock) return;
        nextKnock = Time.time + KnockPause;
        if (breaks)
        {
            GetComponent<BreakableCup>().Break(along.normalized);
            return;
        }
        moved = true;
        canHurt = wasHeld = false;
        releasedAt = -1f;
        body.isKinematic = false;
        body.useGravity = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        float speed = Mathf.Min(topKnock, 1.5f + power * knockPerDamage);
        // A little upwards, or it only rubs along the desk.
        Vector3 push = (along.normalized + Vector3.up * 0.35f).normalized * speed;
        body.linearVelocity = Vector3.ClampMagnitude(body.linearVelocity + push, topKnock);
        body.angularVelocity = Random.insideUnitSphere * speed;
        knockedAt = Time.time;
    }

    /// Where a knocked one ended up. Out of the world, out of reach or on top of the keycard: back to its place.
    void CheckKnocked()
    {
        float since = Time.time - knockedAt;
        bool lies = body.linearVelocity.sqrMagnitude < 0.01f && since > 1f;
        if (!lies && since < 8f) return;
        knockedAt = -1f;
        if (!lies || !CanBeReached() || OnKeycard()) GoHome();
    }

    bool CanBeReached()
    {
        if (!paths) paths = FindFirstObjectByType<AlienPaths>();
        Vector3 at = body.worldCenterOfMass;
        float floor = paths.transform.position.y;
        // Carried to the vent or the boss: no walkways to compare with there.
        if (at.y < floor - 2f) return Physics.Raycast(at, Vector3.down, 2f, 1, QueryTriggerInteraction.Ignore);
        if (at.y > floor + 2f || !UnityEngine.AI.NavMesh.SamplePosition(new Vector3(at.x, floor, at.z), out var walk, 1.1f, UnityEngine.AI.NavMesh.AllAreas)) return false;
        return !Physics.Linecast(walk.position + Vector3.up * 1.4f, at + Vector3.up * 0.1f, 1, QueryTriggerInteraction.Ignore);
    }

    bool OnKeycard()
    {
        if (!card) card = FindFirstObjectByType<Keycard>();
        return card && !card.IsCarried && !card.IsUsed && Distance(card.transform.position) < 0.12f;
    }

    /// Metres from this place to the surface of the thing, 0 inside it.
    public float Distance(Vector3 from)
    {
        float best = float.PositiveInfinity;
        foreach (var part in parts)
            if (part.enabled && !part.isTrigger) best = Mathf.Min(best, Vector3.Distance(from, part.ClosestPoint(from)));
        return best;
    }

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        grabbable = GetComponent<Grabbable>();
        breaks = GetComponent<BreakableCup>();
        parts = GetComponentsInChildren<Collider>();
        restart = FindFirstObjectByType<GameRestart>();
        if (restart) restart.BackAtStart += GoHome;
        body.isKinematic = true;
        // Let go inside a desk, it slides out instead of shooting out.
        body.maxDepenetrationVelocity = 1f;
    }

    void OnEnable() => All.Add(this);

    void OnDisable() => All.Remove(this);

    void Start()
    {
        // Or it bumps into the player's own body as it leaves the hand.
        var locomotor = FindFirstObjectByType<Oculus.Interaction.Locomotion.CharacterController>();
        if (!locomotor) return;
        foreach (var own in locomotor.GetComponentsInChildren<Collider>())
            foreach (var part in parts) Physics.IgnoreCollision(part, own);
    }

    void Update()
    {
        bool held = IsHeld;
        if (held) moved = true;
        else if (!moved)
        {
            homePosition = transform.position;
            homeRotation = transform.rotation;
        }
        if (held) FollowHand();
        if (wasHeld && !held)
        {
            body.isKinematic = false;
            body.useGravity = true;
            // Physics runs slower than the display.
            body.interpolation = RigidbodyInterpolation.Interpolate;
            releasedAt = Time.time;
            thrownSpeed = 0f;
            report = true;
        }
        wasHeld = held;
        if (!held && releasedAt >= 0f) Throw();
        if (held) knockedAt = -1f;
        else if (knockedAt >= 0f) CheckKnocked();
    }

    void OnDestroy()
    {
        if (restart) restart.BackAtStart -= GoHome;
    }

    /// Dying on the lab level puts it back where it stood when the run began, a broken cup too.
    void GoHome()
    {
        if (!moved || IsHeld) return;
        moved = wasHeld = canHurt = false;
        releasedAt = knockedAt = -1f;
        body.isKinematic = true;
        transform.SetPositionAndRotation(homePosition, homeRotation);
        gameObject.SetActive(true);
    }

    void FollowHand()
    {
        if (hands == null || hands.Length == 0 || !hands[0]) hands = FindObjectsByType<PlayerHand>(FindObjectsSortMode.None);
        hand = null;
        float best = float.PositiveInfinity;
        foreach (var one in hands)
        {
            float distance = (one.transform.position - transform.position).sqrMagnitude;
            if (distance >= best) continue;
            best = distance;
            hand = one;
        }
        if (hand) inHand = Quaternion.Inverse(hand.transform.localRotation) * (hand.transform.parent.InverseTransformPoint(transform.position) - hand.transform.localPosition);
        releasedAt = -1f;
        canHurt = false;
        body.interpolation = RigidbodyInterpolation.None;
    }

    void Throw()
    {
        if (!hand || body.isKinematic || Time.time - releasedAt > StillThrowing)
        {
            releasedAt = -1f;
            return;
        }
        Vector3 moved = hand.ThrowVelocity(inHand, LookBack, out _);
        float speed = moved.magnitude;
        Vector3 velocity = ThrowFeel.Boost(moved, hand.Looks, throwStrength, placeSpeed, topSpeed);
        float faster = velocity.magnitude;
        if (report)
        {
            report = false;
            Debug.Log($"[Throw] {name}: hand {speed:F2} m/s, flies {faster:F1} m/s, grip {hand.Grip:F2}, {hand.Opening * 1000f:F0} ms after the fingers began to open");
        }
        if (speed < placeSpeed || faster < thrownSpeed + 0.2f) return;
        thrownSpeed = faster;
        canHurt = faster > HitSpeed;
        body.linearVelocity = canHurt ? ThrowAim.Help(transform.position, velocity, aimHelp, aimDistance, 1f) : velocity;
    }

    void OnCollisionEnter(Collision hit)
    {
        if (breaks || !canHurt || IsHeld || hit.relativeVelocity.magnitude < HitSpeed) return;
        var enemy = hit.collider.GetComponentInParent<IDamageable>();
        if (enemy == null) return;
        canHurt = false;
        enemy.TakeDamage(damage);
    }
}
