using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using UnityEngine;

/// What a weapon needs to know about the hand that carries it: vibration, speed, and whether it is holding something.
[DefaultExecutionOrder(-50)]
public class PlayerHand : MonoBehaviour, IGameObjectFilter
{
    [Tooltip("RTouch = มือขวา, LTouch = มือซ้าย")]
    public OVRInput.Controller controller = OVRInput.Controller.RTouch;
    [Tooltip("กล้องกลางหัว (เว้นว่าง = หาเอง) ใช้ช่วยเล็งตอนขว้าง")]
    public Transform eyes;
    [Tooltip("ชุดตัวจับของ Meta ฝั่งมือนี้ (ComprehensiveInteractorsLeft/Right)")]
    public Transform interactors;

    [Header("การหยิบตุ๊กตาและแก้ว")]
    [Tooltip("มือห่างจากของไม่เกินกี่เมตรจึงหยิบได้")]
    public float grabReach = 0.08f;
    [Tooltip("กำค้างอยู่แล้ว (เช่น ถือปืน) เอามือจุ่มในของนิ่งๆ กี่วินาทีจึงหยิบ")]
    public float touchTime = 0.35f;
    [Tooltip("ปุ่มกำคลายลงเท่านี้จากที่กำแน่นสุด = ปล่อยของ (น้อยลง = หลุดมือไวขึ้น)")]
    [Range(0.1f, 0.5f)] public float letGoDrop = 0.2f;

    const float Squeezed = 0.5f, Opened = 0.4f;
    HoldablePlush near;
    float low, peak, openingAt, noTouchUntil, wantUntil = -1f, touchedFor;
    int wantFrame;
    IInteractorView forced;
    int forcedFrame;

    /// Metres to the nearest plush or cup this hand can take now, infinite when there is none.
    public float NearestThing { get; private set; } = float.PositiveInfinity;

    /// Meta's grab only reacts to the moment the grip closes. A hand that already squeezes a gun never has that moment,
    /// so this one also reacts to squeezing again without letting go completely, and to holding the hand in the thing.
    /// Public so it can be driven without a controller.
    public void Squeeze(float grip, bool trigger)
    {
        if (IsGrabbing)
        {
            forced = null;
            low = grip;
            peak = Mathf.Max(grip, peak - 0.5f * Time.deltaTime);
            if (grip > peak - 0.05f) openingAt = Time.time;
            // Fingers open slowly compared to an arm that throws, so a clear drop is enough.
            if (grip < Opened || grip < peak - letGoDrop) LetGo();
            return;
        }
        peak = 0f;
        if (forced != null)
        {
            // Meta takes a frame or two.
            if (grip >= Opened && Time.frameCount < forcedFrame + 6) return;
            Force(forced, null);
            forced = null;
        }
        if (grip > Squeezed && grip - low > 0.2f)
        {
            wantUntil = Time.time + 0.25f;
            wantFrame = Time.frameCount;
            low = grip;
        }
        low = Mathf.Min(low, grip);

        FindThing();
        bool free = near && !GrabBlocked && grip > Squeezed && !IsGrabbing;
        // Something passing through the hand in a fight is not meant to be taken.
        bool still = free && Time.time > noTouchUntil && NearestThing < 0.02f && !trigger && Speed() < 0.6f;
        touchedFor = still ? touchedFor + Time.deltaTime : 0f;
        // Two frames later, so Meta's own grab goes first.
        bool again = Time.time < wantUntil && Time.frameCount > wantFrame + 2;
        if (!free || !(again || touchedFor > touchTime)) return;
        foreach (var grabber in grabbers)
        {
            if (!(grabber is GrabInteractor || grabber is HandGrabInteractor) || grabber.State == InteractorState.Disabled || !((MonoBehaviour)grabber).isActiveAndEnabled) continue;
            if (grabber.State == InteractorState.Select)
            {
                // Closed on nothing: open it first, and take the thing in the next frame.
                Force(grabber, null);
                return;
            }
            if (!Force(grabber, near)) continue;
            forced = grabber;
            forcedFrame = Time.frameCount;
            wantUntil = -1f;
            touchedFor = 0f;
            return;
        }
    }

    void LetGo()
    {
        foreach (var grabber in grabbers)
            if (Holds(grabber)) Force(grabber, null);
        wantUntil = -1f;
        noTouchUntil = Time.time + 0.5f;
    }

    /// Seconds since the fingers began to open.
    public float Opening => Time.time - openingAt;
    public float Grip => low;

    /// Makes Meta's grab take the thing, or let go when there is none.
    static bool Force(IInteractorView grabber, HoldablePlush thing)
    {
        if (grabber is GrabInteractor plain)
        {
            var to = thing ? thing.GetComponentInChildren<GrabInteractable>() : null;
            if (to) plain.ForceSelect(to);
            else if (!thing) plain.ForceRelease();
            return to;
        }
        if (grabber is HandGrabInteractor hand)
        {
            var to = thing ? thing.GetComponentInChildren<HandGrabInteractable>() : null;
            if (to) hand.ForceSelect(to);
            else if (!thing) hand.ForceRelease();
            return to;
        }
        return false;
    }

    void FindThing()
    {
        near = null;
        NearestThing = float.PositiveInfinity;
        if (IsGrabbing) return;
        Vector3 palm = palmPoint ? palmPoint.position : transform.position;
        foreach (var thing in HoldablePlush.All)
        {
            if ((thing.transform.position - palm).sqrMagnitude > 1f || thing.IsHeld) continue;
            float distance = thing.Distance(palm);
            if (distance > grabReach || distance >= NearestThing) continue;
            NearestThing = distance;
            near = thing;
        }
    }

    float Speed()
    {
        int last = samples - 1, before = Mathf.Max(0, samples - 5);
        if (last <= before) return 0f;
        float time = times[last % Kept] - times[before % Kept];
        return time > 0f ? (places[last % Kept] - places[before % Kept]).magnitude / time : 0f;
    }

    readonly List<IInteractorView> grabbers = new List<IInteractorView>();
    const int Kept = 64;
    readonly float[] times = new float[Kept];
    readonly Vector3[] places = new Vector3[Kept];
    readonly Quaternion[] turns = new Quaternion[Kept];
    int samples;
    float vibrateUntil;
    bool vibrating;
    Transform palmPoint;

    /// While true Meta's grab finds nothing new (the hand is at the belt).
    public bool GrabBlocked { get; set; }

    /// Asked by Meta's grab for everything it could take.
    public bool Filter(GameObject thing) => !GrabBlocked;

    /// Meta's grab also goes to "Select" when the grip closes on nothing, and then takes nothing until it opens.
    static bool Holds(IInteractorView grabber) => grabber is IInteractor real && real.HasSelectedInteractable;

    /// True while this hand holds an object with Meta's grab.
    public bool IsGrabbing
    {
        get
        {
            foreach (var grabber in grabbers)
                if (Holds(grabber)) return true;
            return false;
        }
    }

    /// Where the player looks.
    public Vector3 Looks
    {
        get
        {
            // The rig only knows its anchors after its own Awake.
            if (!eyes) eyes = GetComponentInParent<OVRCameraRig>().centerEyeAnchor;
            return eyes ? eyes.forward : transform.forward;
        }
    }

    void Awake()
    {
        foreach (var behaviour in interactors.GetComponentsInChildren<MonoBehaviour>(true))
            if (behaviour is IInteractorView view && behaviour.GetType().Name.EndsWith("GrabInteractor"))
            {
                grabbers.Add(view);
                if (view is GrabInteractor plain) palmPoint = plain.Rigidbody.transform;
                behaviour.GetType().GetMethod("InjectOptionalInteractableFilters")?.Invoke(behaviour, new object[] { new List<IGameObjectFilter> { this } });
            }
    }

    public void Vibrate(float strength, float time)
    {
        OVRInput.SetControllerVibration(1f, strength, controller);
        vibrateUntil = Time.time + time;
        vibrating = true;
    }

    /// How fast the hand moved (world, walking and turning not counted) at the best moment of the last few tenths of a second.
    /// An arm slows down before the finger lets go, so the speed at the release itself is far too low.
    /// localPoint: what is thrown, as seen from the hand, so a flick of the wrist counts too. now: speed at this moment.
    public Vector3 ThrowVelocity(Vector3 localPoint, float lookBack, out float now)
    {
        const float span = 0.045f;
        now = 0f;
        Vector3 best = Vector3.zero;
        float bestScore = 0f;
        int oldest = Mathf.Max(0, samples - Kept);
        for (int end = samples - 1; end > oldest; end--)
        {
            float age = Time.time - times[end % Kept];
            if (age > lookBack) break;
            int start = end - 1;
            while (start > oldest && times[end % Kept] - times[start % Kept] < span) start--;
            float time = times[end % Kept] - times[start % Kept];
            if (time < span * 0.5f || time > 0.2f) continue;
            Vector3 v = (Point(end, localPoint) - Point(start, localPoint)) / time;
            float speed = v.magnitude;
            // No arm is this fast: the controller was lost for a moment.
            if (speed > 15f) continue;
            if (end == samples - 1) now = speed;
            float score = speed * Mathf.Lerp(1f, 0.6f, age / lookBack);
            if (score <= bestScore) continue;
            bestScore = score;
            best = v;
        }
        return transform.parent.TransformVector(best);
    }

    Vector3 Point(int i, Vector3 localPoint) => places[i % Kept] + turns[i % Kept] * localPoint;

    void Remember()
    {
        if (samples > 0 && Time.time <= times[(samples - 1) % Kept]) return;
        times[samples % Kept] = Time.time;
        places[samples % Kept] = transform.localPosition;
        turns[samples % Kept] = transform.localRotation;
        samples++;
    }

    void Update()
    {
        Remember();
        Squeeze(OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, controller), OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, controller) > 0.3f);
        if (!vibrating || Time.time < vibrateUntil) return;
        vibrating = false;
        OVRInput.SetControllerVibration(0f, 0f, controller);
    }

    void OnDisable()
    {
        if (vibrating) OVRInput.SetControllerVibration(0f, 0f, controller);
        vibrating = false;
    }
}
