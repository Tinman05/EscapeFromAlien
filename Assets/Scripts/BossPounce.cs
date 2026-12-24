using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using MetaCharacter = Oculus.Interaction.Locomotion.CharacterController;

/// Pounces on a player who stands on the lower arena floor and kills on contact.
/// The attack clip leaps much further than the arena, so its travel is rescaled to the player's distance.
[RequireComponent(typeof(BossBeamAttack), typeof(BossHealth))]
public class BossPounce : MonoBehaviour
{
    public enum State { Waiting, Turning, Leaping, Landed, Returning }

    [Header("ผู้เล่น")]
    [Tooltip("ตัวละครของ Meta (Locomotor/PlayerController)")]
    public MetaCharacter character;
    public PlayerHealth playerHealth;

    [Header("จังหวะ")]
    [Tooltip("หลังผู้เล่นเหยียบพื้นชั้นล่าง บอสหันหาอย่างน้อยกี่วินาทีก่อนกระโจน")]
    public float windUpTime = 1f;
    [Tooltip("ความเร็วหัน (องศาต่อวินาที)")]
    public float turnSpeed = 180f;
    [Tooltip("ท่ากระโจนใช้เวลากี่วินาที (คลิปจริงยาว 0.4)")]
    public float leapTime = 0.9f;

    [Header("พื้นที่")]
    [Tooltip("รัศมีพื้นชั้นล่าง วัดจากกลางห้อง (เมตร)")]
    public float floorRadius = 29f;
    [Tooltip("จมูกบอสไปได้ไกลสุดกี่เมตรจากกลางห้อง (กำแพงอยู่ที่ 25.8)")]
    public float noseLimit = 25.2f;
    [Tooltip("ระยะจากหัวบอสที่นับว่าโดนตัว (เมตร)")]
    public float contactRadius = 3f;

    [Header("ค่าที่วัดจากคลิปโจมตี (แกนนอน = ช่วงเวลากระโจน 0 ถึง 1)")]
    [Tooltip("ลอยจากพื้นตอนไหน")]
    [Range(0f, 0.9f)] public float takeOff = 0.4f;
    [Tooltip("ใช้ท่าในคลิป ณ วินาทีไหน (ย่อ พุ่ง แล้วกลับมาท่าก้มหัวตอนลงพื้น)")]
    public AnimationCurve clipTime;
    [Tooltip("คลิปพาตัวไปข้างหน้ากี่เมตร")]
    public AnimationCurve clipForward;
    [Tooltip("จมูกอยู่หน้าจุดกลางตัวกี่เมตร ไม่นับระยะที่คลิปพาไป")]
    public AnimationCurve clipNose;
    [Tooltip("ต้องขยับตัวขึ้นลงกี่เมตรให้เท้าอยู่ตามที่ต้องการ")]
    public AnimationCurve clipLift;

    public State Current { get; private set; }

    BossBeamAttack beam;
    BossHealth health;
    Vector3 home, leapDirection;
    Quaternion homeRotation;
    float stateTime, travel;
    bool hit;
    Vector3 landedAt;
    Quaternion landedRotation;
    PlayableGraph graph;
    AnimationClipPlayable clip;

    void Awake()
    {
        beam = GetComponent<BossBeamAttack>();
        health = GetComponent<BossHealth>();
        home = transform.position;
        homeRotation = transform.rotation;
    }

    void OnDisable() => ReleasePose();

    void Update() => Tick(Time.deltaTime);

    /// Advances the pounce by dt seconds.
    public void Tick(float dt)
    {
        if (health.IsDead || !character || !playerHealth) return;
        stateTime += dt;
        switch (Current)
        {
            case State.Waiting:
                if (playerHealth.IsDead || !PlayerOnFloor()) return;
                beam.Suspend();
                SetState(State.Turning);
                break;
            case State.Turning:
                if (TurnToPlayer(dt) && stateTime >= windUpTime) BeginLeap();
                break;
            case State.Leaping:
                Leap(Mathf.Clamp01(stateTime / Mathf.Max(0.01f, leapTime)));
                break;
            case State.Landed:
                // The player lives on (god mode), so nobody else puts the boss back.
                if (playerHealth.godMode && !playerHealth.IsDead && stateTime >= 1f) BeginReturn();
                break;
            case State.Returning:
                Return(Mathf.Clamp01(stateTime / 1.5f));
                break;
        }
    }

    /// Puts the boss back in the middle with its attack loop restarted. A dead boss stays dead.
    public void ResetBoss()
    {
        if (health.IsDead) return;
        ReleasePose();
        transform.SetPositionAndRotation(home, homeRotation);
        SetState(State.Waiting);
        health.ResetHealth();
        beam.ResetAttack();
    }

    void SetState(State next)
    {
        Current = next;
        stateTime = 0f;
    }

    Vector3 PlayerOffset()
    {
        Vector3 offset = character.Pose.position - home;
        offset.y = 0f;
        return offset;
    }

    bool PlayerOnFloor()
    {
        float feet = character.Pose.position.y - character.Height * 0.5f;
        return character.IsGrounded && Mathf.Abs(feet - home.y) < 0.5f && PlayerOffset().magnitude < floorRadius;
    }

    bool TurnToPlayer(float dt)
    {
        Vector3 to = PlayerOffset();
        if (to.sqrMagnitude < 0.04f) return true;
        Quaternion wanted = Quaternion.LookRotation(to);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, wanted, turnSpeed * dt);
        return Quaternion.Angle(transform.rotation, wanted) < 2f;
    }

    void BeginLeap()
    {
        leapDirection = transform.forward;
        // Land with the nose on the player, never past the wall. Somebody under the body is landed on in place.
        float landingNose = clipNose.Evaluate(1f);
        travel = Mathf.Clamp(Vector3.Dot(PlayerOffset(), leapDirection) + 1f, landingNose, noseLimit) - landingNose;

        graph = PlayableGraph.Create("BossPounce");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        clip = AnimationClipPlayable.Create(graph, beam.attackClip);
        clip.SetSpeed(0f);
        AnimationPlayableOutput.Create(graph, "Pounce", GetComponent<Animator>()).SetSourcePlayable(clip);
        hit = false;
        SetState(State.Leaping);
        Leap(0f);
    }

    void Leap(float t)
    {
        clip.SetTime(clipTime.Evaluate(t));
        graph.Evaluate(0f);

        float progress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(takeOff, 1f, t));
        float nose = Mathf.Min(progress * travel + clipNose.Evaluate(t), noseLimit);
        float forward = nose - clipNose.Evaluate(t) - clipForward.Evaluate(t);
        transform.position = home + leapDirection * forward + Vector3.up * clipLift.Evaluate(t);

        bool landed = t >= 1f;
        if (!hit && (landed || TouchesPlayer()))
        {
            hit = true;
            playerHealth.Kill();
        }
        if (landed) SetState(State.Landed);
    }

    void BeginReturn()
    {
        landedAt = transform.position;
        landedRotation = transform.rotation;
        ReleasePose();
        SetState(State.Returning);
    }

    void Return(float t)
    {
        float eased = Mathf.SmoothStep(0f, 1f, t);
        transform.SetPositionAndRotation(Vector3.Lerp(landedAt, home, eased), Quaternion.Slerp(landedRotation, homeRotation, eased));
        if (t < 1f) return;
        SetState(State.Waiting);
        beam.ResetAttack();
    }

    bool TouchesPlayer()
    {
        Vector3 toHead = character.Pose.position - beam.beamOrigin.position;
        return toHead.magnitude < contactRadius;
    }

    void ReleasePose()
    {
        if (graph.IsValid()) graph.Destroy();
    }
}
