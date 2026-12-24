using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Events;
using UnityEngine.Playables;

/// Stationary boss: turns on the spot and fires a slow sweeping beam at the target.
[DisallowMultipleComponent]
public class BossBeamAttack : MonoBehaviour
{
    public enum State { Idle, Track, Warn, Fire, Rest }

    const string DefaultTargetPath = "OVRCameraRig/TrackingSpace/CenterEyeAnchor";

    [Header("เป้าหมาย")]
    [Tooltip("สิ่งที่บอสเล็ง ถ้าเว้นว่างจะใช้หัวของผู้เล่น (CenterEyeAnchor)")]
    public Transform target;
    [Tooltip("เล็งต่ำกว่าระดับตากี่เมตร")]
    public float aimBelowEye = 0.3f;

    [Header("พื้นที่ทำงาน")]
    [Tooltip("บอสเริ่มสู้เมื่อผู้เล่นอยู่ในรัศมีนี้ (เมตร)")]
    public float activeRadius = 33f;
    [Tooltip("ความสูงต่ำสุดของหัวผู้เล่น เทียบกับพื้นที่บอสยืน")]
    public float activeMinHeight = 0f;
    [Tooltip("ความสูงสูงสุดของหัวผู้เล่น เทียบกับพื้นที่บอสยืน")]
    public float activeMaxHeight = 13f;

    [Header("ความเร็วหัน (องศาต่อวินาที)")]
    [Tooltip("ตอนมองตามผู้เล่น")]
    public float trackTurnSpeed = 20f;
    [Tooltip("ตอนขึ้นเส้นเตือน (เกือบล็อกทิศ)")]
    public float warnTurnSpeed = 0.5f;
    [Tooltip("ตอนยิงลำแสง ยิ่งน้อยยิ่งหลบง่าย")]
    public float fireTurnSpeed = 2.5f;

    [Header("เวลา (วินาที)")]
    [Tooltip("มองตามอย่างน้อยกี่วินาทีก่อนเตือน")]
    public float minTrackTime = 1f;
    [Tooltip("เวลาขึ้นเส้นเตือน")]
    public float warnTime = 1.5f;
    [Tooltip("เวลายิงลำแสง")]
    public float fireTime = 2.5f;
    [Tooltip("เวลาพักหลังยิง")]
    public float restTime = 2f;

    [Header("ลำแสง")]
    [Tooltip("จุดปล่อยลำแสง (ปากบอส)")]
    public Transform beamOrigin;
    [Tooltip("เส้นที่ใช้วาดลำแสง")]
    public LineRenderer line;
    [Tooltip("ลำแสงหยุดที่กำแพง ห่างจากบอสกี่เมตร")]
    public float wallRadius = 32.7f;
    [Tooltip("ความกว้างเส้นเตือน")]
    public float warnWidth = 0.05f;
    [Tooltip("ความกว้างลำแสง")]
    public float fireWidth = 0.5f;
    [Tooltip("สีเส้นเตือน")]
    public Color warnColor = new Color(1f, 0.15f, 0.1f, 0.35f);
    [Tooltip("สีลำแสง")]
    public Color fireColor = new Color(1f, 0.25f, 0.15f, 1f);

    [Header("การโดนผู้เล่น")]
    [Tooltip("ผู้เล่นโดนเมื่ออยู่ห่างแกนลำแสงไม่เกินกี่เมตร")]
    public float hitRadius = 0.45f;
    [Tooltip("ความสูงลำตัวที่นับว่าโดน วัดจากตาลงมา")]
    public float bodyHeight = 1.2f;
    [Tooltip("โดนซ้ำทุกกี่วินาที")]
    public float hitInterval = 0.5f;
    [Tooltip("เรียกทุกครั้งที่ลำแสงโดนผู้เล่น")]
    public UnityEvent OnPlayerHit = new UnityEvent();

    [Header("ท่าทาง")]
    [Tooltip("คลิปโจมตี")]
    public AnimationClip attackClip;
    [Tooltip("ท่าตอนยิง คือท่าในคลิป ณ วินาทีนี้ (หลัง 0.1 ท่าจะกระโดดพุ่งไปข้างหน้า)")]
    public float attackPoseTime = 0.1f;
    [Tooltip("ใช้เวลากี่วินาทีเข้าและออกจากท่าโจมตี")]
    public float poseBlendTime = 0.3f;

    public State Current { get; private set; } = State.Idle;
    public bool IsStopped { get; private set; }
    public bool IsSuspended { get; private set; }
    public Vector3 BeamDirection => Quaternion.Euler(-pitch, transform.eulerAngles.y, 0f) * Vector3.forward;

    float stateTime, hitTimer, pitch, poseWeight;
    PlayableGraph graph;
    AnimationMixerPlayable poseMixer;

    void OnEnable()
    {
        FindTarget();
        SetState(State.Idle);
    }

    void OnDisable()
    {
        if (line) line.enabled = false;
        if (graph.IsValid()) graph.Destroy();
    }

    void Update() => Tick(Time.deltaTime);

    /// Stops the attack for good (used on death).
    public void StopAttack()
    {
        IsStopped = true;
        SetState(State.Idle);
        if (line) line.enabled = false;
    }

    /// Hands the body over to another attack: beam off, pose released. ResetAttack gives it back.
    public void Suspend()
    {
        IsSuspended = true;
        ClearAttack();
    }

    /// Starts the attack loop again from the beginning. Does nothing after StopAttack.
    public void ResetAttack()
    {
        IsSuspended = false;
        ClearAttack();
    }

    void ClearAttack()
    {
        SetState(State.Idle);
        pitch = poseWeight = 0f;
        if (line) line.enabled = false;
        if (graph.IsValid()) graph.Destroy();
    }

    /// Advances the attack by dt seconds. Public so it can be simulated without Play mode.
    public void Tick(float dt)
    {
        if (IsStopped || IsSuspended || !beamOrigin) return;
        if (!target) FindTarget();
        if (!TargetInArena())
        {
            if (Current != State.Idle) SetState(State.Idle);
            UpdatePose(dt);
            UpdateLine();
            return;
        }

        stateTime += dt;
        switch (Current)
        {
            case State.Idle:
                SetState(State.Track);
                break;
            case State.Track:
                bool aligned = TurnTowardsTarget(trackTurnSpeed * dt);
                if (aligned && stateTime >= minTrackTime) SetState(State.Warn);
                break;
            case State.Warn:
                TurnTowardsTarget(warnTurnSpeed * dt);
                if (stateTime >= warnTime) SetState(State.Fire);
                break;
            case State.Fire:
                TurnTowardsTarget(fireTurnSpeed * dt);
                break;
            case State.Rest:
                if (stateTime >= restTime) SetState(State.Track);
                break;
        }

        UpdatePose(dt);
        if (Current == State.Fire)
        {
            CheckHit(dt);
            // A hit listener may have stopped the attack.
            if (Current == State.Fire && stateTime >= fireTime) SetState(State.Rest);
        }
        UpdateLine();
    }

    void SetState(State next)
    {
        Current = next;
        stateTime = 0f;
        hitTimer = 0f;
    }

    void FindTarget()
    {
        if (target) return;
        var found = GameObject.Find(DefaultTargetPath);
        if (found) target = found.transform;
    }

    bool TargetInArena()
    {
        if (!target) return false;
        Vector3 offset = target.position - transform.position;
        float height = offset.y;
        offset.y = 0f;
        return offset.magnitude <= activeRadius && height >= activeMinHeight && height <= activeMaxHeight;
    }

    /// Yaws the body and pitches the beam by at most maxDegrees. Returns true when lined up.
    bool TurnTowardsTarget(float maxDegrees)
    {
        Vector3 flat = target.position - transform.position;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.01f) return false;

        float yaw = transform.eulerAngles.y;
        float wantedYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        float newYaw = Mathf.MoveTowardsAngle(yaw, wantedYaw, maxDegrees);
        transform.rotation = Quaternion.Euler(0f, newYaw, 0f);

        Vector3 toAim = target.position + Vector3.down * aimBelowEye - beamOrigin.position;
        float wantedPitch = Mathf.Atan2(toAim.y, new Vector2(toAim.x, toAim.z).magnitude) * Mathf.Rad2Deg;
        pitch = Mathf.MoveTowards(pitch, wantedPitch, maxDegrees);

        return Mathf.Abs(Mathf.DeltaAngle(newYaw, wantedYaw)) < 1f && Mathf.Abs(pitch - wantedPitch) < 1f;
    }

    /// Distance from the mouth to the round arena wall along the beam.
    float BeamLength()
    {
        Vector3 dir = BeamDirection;
        Vector2 p = new Vector2(beamOrigin.position.x - transform.position.x, beamOrigin.position.z - transform.position.z);
        Vector2 d = new Vector2(dir.x, dir.z);
        float a = d.sqrMagnitude;
        if (a < 0.0001f) return wallRadius;
        float b = Vector2.Dot(p, d);
        float c = p.sqrMagnitude - wallRadius * wallRadius;
        return (-b + Mathf.Sqrt(Mathf.Max(0f, b * b - a * c))) / a;
    }

    /// Shortest distance between the beam and the player's body.
    public float DistanceToBeam()
    {
        if (!target || !beamOrigin) return float.PositiveInfinity;
        const int Samples = 8;
        Vector3 start = beamOrigin.position, dir = BeamDirection;
        float length = BeamLength(), best = float.PositiveInfinity;
        for (int i = 0; i <= Samples; i++)
        {
            Vector3 body = target.position + Vector3.down * (bodyHeight * i / Samples);
            float along = Mathf.Clamp(Vector3.Dot(body - start, dir), 0f, length);
            best = Mathf.Min(best, Vector3.Distance(body, start + dir * along));
        }
        return best;
    }

    void CheckHit(float dt)
    {
        hitTimer -= dt;
        if (hitTimer > 0f || DistanceToBeam() > hitRadius) return;
        hitTimer = hitInterval;
        OnPlayerHit.Invoke();
    }

    void UpdateLine()
    {
        if (!line) return;
        bool warn = Current == State.Warn, fire = Current == State.Fire;
        line.enabled = warn || fire;
        if (!line.enabled) return;
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.SetPosition(0, beamOrigin.position);
        line.SetPosition(1, beamOrigin.position + BeamDirection * BeamLength());
        line.startWidth = line.endWidth = fire ? fireWidth : warnWidth;
        line.startColor = line.endColor = fire ? fireColor : warnColor;
    }

    /// Blends straight between the resting and firing poses. Playing the clip through would dip the feet into the floor.
    void UpdatePose(float dt)
    {
        if (!attackClip || (!graph.IsValid() && !CreatePoseGraph())) return;
        float wanted = Current == State.Fire ? 1f : 0f;
        poseWeight = Mathf.MoveTowards(poseWeight, wanted, dt / Mathf.Max(0.01f, poseBlendTime));

        // The pose moves the mouth, so re-pitch the beam to keep it on the same spot at the target's distance.
        bool keepAim = target && beamOrigin;
        float aimHeight = keepAim ? beamOrigin.position.y + Mathf.Tan(pitch * Mathf.Deg2Rad) * FlatDistanceToTarget() : 0f;

        poseMixer.SetInputWeight(0, 1f - poseWeight);
        poseMixer.SetInputWeight(1, poseWeight);
        graph.Evaluate(0f);

        if (keepAim) pitch = Mathf.Atan2(aimHeight - beamOrigin.position.y, FlatDistanceToTarget()) * Mathf.Rad2Deg;
    }

    bool CreatePoseGraph()
    {
        if (!TryGetComponent(out Animator animator)) return false;
        graph = PlayableGraph.Create("BossPose");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        poseMixer = AnimationMixerPlayable.Create(graph, 2);
        for (int i = 0; i < 2; i++)
        {
            var pose = AnimationClipPlayable.Create(graph, attackClip);
            pose.SetTime(i == 0 ? 0f : attackPoseTime);
            pose.SetSpeed(0f);
            graph.Connect(pose, 0, poseMixer, i);
        }
        AnimationPlayableOutput.Create(graph, "Pose", animator).SetSourcePlayable(poseMixer);
        return true;
    }

    float FlatDistanceToTarget()
    {
        Vector3 offset = target.position - beamOrigin.position;
        return Mathf.Max(1f, new Vector2(offset.x, offset.z).magnitude);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        DrawCircle(activeMinHeight);
        DrawCircle(activeMaxHeight);
    }

    void DrawCircle(float height)
    {
        const int Steps = 48;
        Vector3 centre = transform.position + Vector3.up * height;
        Vector3 last = centre + Vector3.right * activeRadius;
        for (int i = 1; i <= Steps; i++)
        {
            float angle = i * Mathf.PI * 2f / Steps;
            Vector3 next = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * activeRadius;
            Gizmos.DrawLine(last, next);
            last = next;
        }
    }
}
