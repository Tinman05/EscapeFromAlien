using UnityEngine;
using UnityEngine.Events;

/// Baton in the hand. Swing it to hit, or hold the trigger, swing and let go to throw it.
/// A thrown baton cannot be picked up: it comes back to the hand by itself.
public class Baton : MonoBehaviour
{
    [System.Serializable] public class HitEvent : UnityEvent<Collider, float> { }

    public PlayerHand hand;
    public ShotEffects effects;
    [Tooltip("ตัวผู้เล่น (ไม่นับว่าโดน)")]
    public Transform player;
    [Tooltip("ปุ่มขว้าง: กดค้าง เหวี่ยง แล้วปล่อย")]
    public OVRInput.RawAxis1D throwTrigger = OVRInput.RawAxis1D.RIndexTrigger;
    [Tooltip("ปลายกระบอง")]
    public Transform tip;
    [Tooltip("ความหนาตอนเช็กว่าโดน (เมตร)")]
    public float radius = 0.05f;

    [Header("ตี")]
    [Tooltip("ปลายกระบองต้องเร็วเกินนี้จึงนับว่าตี (เมตร/วินาที)")]
    public float minSwingSpeed = 2f;
    [Tooltip("ดาเมจต่อความเร็ว 1 เมตร/วินาที")]
    public float damagePerSpeed = 3f;
    public float maxSwingDamage = 30f;
    [Tooltip("ตีซ้ำได้ทุกกี่วินาที")]
    public float swingInterval = 0.35f;

    [Header("ขว้าง")]
    public float throwDamage = 25f;
    [Tooltip("มือต้องเคยเร็วเกินนี้ก่อนปล่อยปุ่มจึงขว้าง (เมตร/วินาที)")]
    public float minThrowSpeed = 0.7f;
    [Tooltip("เหวี่ยงแล้วปล่อยปุ่มกำ (แทนปุ่มยิง) ก็ขว้าง ถ้ามือเร็วกว่านี้ (เมตร/วินาที)")]
    public float gripThrowSpeed = 2f;
    [Tooltip("นับจังหวะที่มือเร็วสุดย้อนหลังกี่วินาทีก่อนปล่อยปุ่ม")]
    public float lookBack = 0.3f;
    [Tooltip("ปล่อยปุ่มก่อนเหวี่ยงได้ไม่เกินกี่วินาที")]
    public float earlyRelease = 0.15f;
    [Tooltip("ช่วยเล็งเมื่อเบี้ยวจากเอเลี่ยนไม่เกินกี่องศา (0 = ไม่ช่วย)")]
    public float aimHelp = 20f;
    [Tooltip("ช่วยเล็งศัตรูที่ไกลไม่เกินกี่เมตร")]
    public float aimDistance = 20f;
    [Tooltip("ขว้างช้าแค่ไหนก็เร็วอย่างน้อยเท่านี้ (เมตร/วินาที)")]
    public float slowestThrow = 8f;
    [Tooltip("ความเร็วกระบอง = ความเร็วมือ x ค่านี้")]
    public float throwBoost = 5f;
    public float maxThrowSpeed = 25f;
    [Tooltip("แรงดึงลงตอนลอย (1 = ปกติ)")]
    public float throwGravity = 0.4f;
    [Tooltip("หมุนกี่องศาต่อวินาที")]
    public float spin = 900f;
    [Tooltip("กลับมาที่มือหลังขว้างกี่วินาที")]
    public float returnTime = 5f;

    [Tooltip("เรียกทุกครั้งที่กระบองตีหรือขว้างโดนอะไร (สิ่งที่โดน, ความแรง) ใช้กับตะแกรงช่องลมได้")]
    public HitEvent OnHit = new HitEvent();

    public bool IsThrown { get; private set; }

    static readonly RaycastHit[] hits = new RaycastHit[16];
    static readonly Collider[] touching = new Collider[16];
    Transform home;
    bool stored, waitForRelease;
    Vector3 gripPosition;
    Quaternion gripRotation;
    Transform space;
    Vector3 homePosition;
    Quaternion homeRotation;
    Renderer[] parts;
    Vector3 lastTip, velocity;
    TriggerPull pull, grip;
    float throwUntil = -1f;
    float nextSwing, returnAt;
    bool flying, triggerWasDown, gripWasDown, hasLast;

    void Awake()
    {
        home = transform.parent;
        space = home.parent;
        homePosition = gripPosition = transform.localPosition;
        homeRotation = gripRotation = transform.localRotation;
        parts = GetComponentsInChildren<Renderer>();
    }

    /// Moves the baton to a hand. In the air it only changes where it comes back to.
    public void SetHand(PlayerHand newHand, OVRInput.RawAxis1D trigger)
    {
        if (!stored && hand == newHand && home == newHand.transform) return;
        hand = newHand;
        throwTrigger = trigger;
        stored = false;
        homePosition = gripPosition;
        homeRotation = gripRotation;
        SetHome(newHand.transform);
    }

    /// Puts the baton away, out of sight. In the air it finishes its flight first.
    public void Hide(Transform place)
    {
        stored = true;
        homePosition = Vector3.zero;
        homeRotation = Quaternion.identity;
        SetHome(place);
    }

    void SetHome(Transform place)
    {
        home = place;
        hasLast = false;
        // A trigger already held down belonged to something else.
        waitForRelease = true;
        throwUntil = -1f;
        if (IsThrown) return;
        transform.SetParent(home, false);
        transform.localPosition = homePosition;
        transform.localRotation = homeRotation;
        Show(!stored);
    }

    void Update()
    {
        Tick(pull.Read(OVRInput.Get(throwTrigger)));
        GripTick(grip.Read(OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, hand.controller)));
    }

    /// One frame of trigger input. Public so it can be driven without a controller.
    public void Tick(bool triggerDown)
    {
        bool released = triggerWasDown && !triggerDown;
        triggerWasDown = triggerDown;
        if (waitForRelease)
        {
            released = false;
            waitForRelease = triggerDown;
        }
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (IsThrown)
        {
            if (Time.time >= returnAt) ReturnToHand();
            else if (flying) Fly(dt);
            return;
        }
        if (stored) return;
        bool free = !hand.IsGrabbing;
        Show(free);
        if (free) Swing(dt);
        else hasLast = false;
        if (triggerDown || !free) throwUntil = -1f;
        if (released && free) throwUntil = Time.time + earlyRelease;
        if (throwUntil >= 0f) TryThrow();
    }

    /// Swinging and opening the whole hand throws it too, when the trigger was not used. A slow hand keeps it.
    public void GripTick(bool gripDown)
    {
        bool opened = gripWasDown && !gripDown;
        gripWasDown = gripDown;
        if (!opened || stored || IsThrown || triggerWasDown || throwUntil >= 0f || hand.IsGrabbing || hand.GrabBlocked) return;
        if (hand.ThrowVelocity(gripPosition, lookBack, out _).magnitude > gripThrowSpeed) throwUntil = Time.time + earlyRelease;
    }

    void Show(bool visible)
    {
        foreach (var part in parts) part.enabled = visible;
    }

    /// The trigger was let go: flies as soon as the swing is past its fastest moment.
    void TryThrow()
    {
        Vector3 swing = hand.ThrowVelocity(gripPosition + gripRotation * transform.InverseTransformPoint(tip.position) * 0.3f, lookBack, out float now);
        float best = swing.magnitude;
        bool lastChance = Time.time >= throwUntil;
        if (!lastChance && (best < minThrowSpeed || now > best * 0.95f)) return;
        throwUntil = -1f;
        if (best < minThrowSpeed)
        {
            Debug.Log($"[Baton] not thrown: hand {best:F2} m/s, needs {minThrowSpeed:F2}");
            return;
        }
        float speed = Mathf.Clamp(best * throwBoost, slowestThrow, maxThrowSpeed);
        Debug.Log($"[Baton] thrown: hand {best:F2} m/s, baton {speed:F1} m/s");
        Throw(ThrowAim.Help(transform.position, ThrowFeel.Aim(swing.normalized, hand.Looks, 0.3f) * speed, aimHelp, aimDistance, throwGravity));
    }

    void Swing(float dt)
    {
        Vector3 tipNow = space.InverseTransformPoint(tip.position);
        float speed = hasLast ? space.TransformVector(tipNow - lastTip).magnitude / dt : 0f;
        Vector3 tipBefore = space.TransformPoint(lastTip);
        lastTip = tipNow;
        bool measured = hasLast;
        hasLast = true;
        if (!measured || speed < minSwingSpeed || Time.time < nextSwing) return;

        int count = Physics.OverlapCapsuleNonAlloc(transform.position, tip.position, radius, touching, PropSurfaces.WeaponMask, QueryTriggerInteraction.Ignore);
        Collider struck = null;
        for (int i = 0; i < count && !struck; i++)
            if (!touching[i].transform.IsChildOf(player) && !Knock(touching[i], tip.position - tipBefore, speed * damagePerSpeed)) struck = touching[i];
        Vector3 point = tip.position;
        Vector3 normal = (tipBefore - tip.position).normalized;
        if (!struck && FirstHit(tipBefore, tip.position - tipBefore, out RaycastHit hit))
        {
            struck = hit.collider;
            point = hit.point;
            normal = hit.normal;
        }
        if (!struck) return;
        nextSwing = Time.time + swingInterval;
        Strike(struck, Mathf.Min(maxSwingDamage, speed * damagePerSpeed), point, normal);
    }

    /// Plushes fly off and cups break, and the baton goes on.
    bool Knock(Collider struck, Vector3 along, float power)
    {
        if (!HoldablePlush.IsSmall(struck, out var thing)) return false;
        if (thing) thing.Knock(along, Mathf.Min(maxSwingDamage, power));
        return true;
    }

    public void Throw(Vector3 startVelocity)
    {
        if (IsThrown) return;
        velocity = Vector3.ClampMagnitude(startVelocity, maxThrowSpeed);
        transform.SetParent(null, true);
        IsThrown = flying = true;
        returnAt = Time.time + returnTime;
        hand.Vibrate(0.4f, 0.08f);
    }

    void Fly(float dt)
    {
        velocity += Physics.gravity * (throwGravity * dt);
        Vector3 step = velocity * dt;
        if (FirstHit(transform.position, step, out RaycastHit hit))
        {
            transform.position = hit.point + hit.normal * radius;
            Strike(hit.collider, throwDamage, hit.point, hit.normal);
            // Drops where it hit and lies there until it comes back.
            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit floor, 40f, PropSurfaces.WeaponMask, QueryTriggerInteraction.Ignore))
                transform.position = floor.point + Vector3.up * radius;
            Vector3 flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (flat.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(flat);
            flying = false;
            return;
        }
        transform.position += step;
        transform.Rotate(Vector3.right, spin * dt, Space.Self);
    }

    public void ReturnToHand()
    {
        IsThrown = flying = false;
        transform.SetParent(home, false);
        transform.localPosition = homePosition;
        transform.localRotation = homeRotation;
        hasLast = false;
        Show(!stored);
        if (!stored) hand.Vibrate(0.3f, 0.08f);
    }

    void Strike(Collider struck, float power, Vector3 point, Vector3 normal)
    {
        var target = struck.GetComponentInParent<IDamageable>();
        if (target != null) target.TakeDamage(power);
        if (effects) effects.Mark(point, normal, target != null);
        if (!IsThrown) hand.Vibrate(Mathf.Clamp01(power / maxSwingDamage), 0.1f);
        OnHit.Invoke(struck, power);
    }

    bool FirstHit(Vector3 from, Vector3 move, out RaycastHit best)
    {
        best = default;
        float distance = move.magnitude;
        if (distance < 1e-5f) return false;
        int count = Physics.SphereCastNonAlloc(from, radius, move / distance, hits, distance, PropSurfaces.WeaponMask, QueryTriggerInteraction.Ignore);
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            // Distance 0 means it already overlapped at the start and has no hit point.
            if (hits[i].distance <= 0f || hits[i].transform.IsChildOf(player)) continue;
            if (Knock(hits[i].collider, move, IsThrown ? throwDamage : distance / Time.deltaTime * damagePerSpeed)) continue;
            if (found && hits[i].distance >= best.distance) continue;
            best = hits[i];
            found = true;
        }
        return found;
    }
}
