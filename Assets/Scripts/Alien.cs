using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// Ordinary enemy. Waits until it sees the player or is hurt, runs after them and bites.
/// The model only has a walk and an attack clip: waiting holds a walk frame, dying tips over and shrinks.
[RequireComponent(typeof(NavMeshAgent))]
public class Alien : MonoBehaviour, IDamageable
{
    public enum State { Waiting, Chasing, WindUp, Biting, Recovering, Jumping, Dead }

    [Serializable]
    public struct Look
    {
        public Animator animator;
        public AnimationClip walk;
        public AnimationClip attack;
    }

    [Header("เลือดและการกัด")]
    public float maxHealth = 60f;
    public float biteDamage = 15f;
    [Tooltip("หยุดห่างจากหัวผู้เล่นกี่เมตร วัดจากปลายหัวของเอเลี่ยน (กัดถึงจากตรงนี้)")]
    public float standDistance = 2.2f;
    [Tooltip("ตอนพุ่งกัด หัวเข้าใกล้ตาผู้เล่นได้มากสุดกี่เมตร")]
    public float faceDistance = 1.35f;
    [Tooltip("ย่อตัวเตือนกี่วินาทีก่อนกัด")]
    public float windUpTime = 0.55f;
    [Tooltip("พุ่งกัดกี่วินาที")]
    public float biteTime = 0.15f;
    [Tooltip("พักหลังกัดกี่วินาทีก่อนกัดอีกครั้ง")]
    public float biteCooldown = 1.5f;

    [Header("การเดินและการมองเห็น")]
    [Tooltip("ความเร็ววิ่ง (เมตร/วินาที) ผู้เล่นเดินปกติ 3.75 ในช่องลม 2.5")]
    public float runSpeed = 3f;
    [Tooltip("เห็นผู้เล่นได้ไกลกี่เมตร (กำแพงบังได้)")]
    public float sightDistance = 25f;
    [Tooltip("ความสูงของตา (เมตร)")]
    public float eyeHeight = 0.9f;

    [Header("ตอนตาย")]
    public float deathTime = 0.7f;

    [Header("โมเดล")]
    [Tooltip("ขนาดตัวเทียบกับโมเดล (1.5 = ลำตัวสูง 1.7 เมตร) จุดโดนยิง ระยะกัด และทางเดินปรับตามให้")]
    [Range(0.3f, 2.5f)] public float size = 1f;
    [Tooltip("ส่วนที่มองเห็น (ขนาดของตัวปรับที่นี่)")]
    public Transform body;
    public Look[] looks;

    public State Current { get; private set; }
    public float Health { get; private set; }
    public bool IsDead => Current == State.Dead;
    public bool IsWaiting => Current == State.Waiting;
    /// Stays put although it sees the player, until it is let go, hurt or walked up to (LabAliens).
    public bool Patient { get; set; }
    /// Raised once, when it first notices the player.
    public event Action<Alien> Noticed;
    public event Action<Alien> Died;
    /// Every alien in the game now, for the scanner.
    public static readonly System.Collections.Generic.List<Alien> All = new System.Collections.Generic.List<Alien>();

    // Seconds inside the attack clip: crouched and ready, and at full reach.
    const float CrouchPose = 0.2f, ReachPose = 0.3f;
    const float WalkedUpTo = 4f;
    // How far the head is in front of the middle, in metres of the unscaled model: walking, and through the bite.
    const float NoseWalking = 0.92f;
    static readonly AnimationCurve NoseBiting = new AnimationCurve(new Keyframe(0f, 0.88f), new Keyframe(0.2f, 0.84f), new Keyframe(0.225f, 0.95f),
        new Keyframe(0.25f, 1.21f), new Keyframe(0.275f, 1.59f), new Keyframe(0.3f, 2.01f));
    // Bites a little further than it stands, so half a step back does not restart the chase.
    const float Slack = 0.35f;

    NavMeshAgent agent;
    AlienTarget target;
    PlayableGraph[] graphs;
    AnimationMixerPlayable[] mixers;
    AnimationClipPlayable[] walks, attacks;
    float stateTime, nextThink, nextBite, walkTime, attackPose, attackWeight, reach, scale;
    CapsuleCollider capsule;
    float capsuleForward;
    /// The place on the floor this one stands at or is going to, so others choose another.
    Vector3 claim;
    bool hasClaim, settled, sees;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        Grow();
        agent.speed = runSpeed;
        agent.stoppingDistance = 0.05f;
        Health = maxHealth;
        walkTime = UnityEngine.Random.value;
        nextThink = Time.time + UnityEngine.Random.value * 0.2f;
        BuildAnimation();
    }

    void Grow()
    {
        body.localScale *= size;
        scale = body.localScale.y;
        capsule = GetComponent<CapsuleCollider>();
        eyeHeight *= size;
        agent.radius *= size;
        agent.height *= size;
        foreach (var part in GetComponents<CapsuleCollider>())
        {
            part.radius *= size;
            part.height *= size;
            part.center *= size;
        }
        capsuleForward = capsule.center.z;
        reach = standDistance + Slack;
    }

    void OnEnable() => All.Add(this);

    void OnDisable() => All.Remove(this);

    void OnDestroy()
    {
        foreach (var graph in graphs) if (graph.IsValid()) graph.Destroy();
    }

    public void Begin(AlienTarget player) => target = player;

    /// Starts the chase, as if it had seen the player.
    public void Alert()
    {
        if (Current != State.Waiting || Patient) return;
        SetState(State.Chasing);
        Noticed?.Invoke(this);
    }

    /// Hurt, or a gun went off close by: it comes at once, also when it was told to wait.
    public void Startle()
    {
        Patient = false;
        Alert();
    }

    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f) return;
        Health -= amount;
        if (Health <= 0f) StartCoroutine(Die());
        else Startle();
    }

    void Update()
    {
        if (IsDead || !target) return;
        stateTime += Time.deltaTime;
        switch (Current)
        {
            case State.Waiting:
                if (!Think() || !NoticesPlayer()) break;
                if (target.Distance(transform.position) < WalkedUpTo) Patient = false;
                Alert();
                break;
            case State.Chasing:
                Chase();
                break;
            case State.WindUp:
                FacePlayer();
                attackPose = Mathf.Lerp(0f, CrouchPose, stateTime / Mathf.Max(0.01f, windUpTime));
                if (stateTime >= windUpTime) SetState(State.Biting);
                break;
            case State.Biting:
                attackPose = Mathf.Lerp(CrouchPose, ReachPose, stateTime / Mathf.Max(0.01f, biteTime));
                if (stateTime < biteTime) break;
                if (ReachesPlayer()) target.health.TakeDamage(biteDamage);
                nextBite = Time.time + biteCooldown;
                SetState(State.Recovering);
                break;
            case State.Recovering:
                attackPose = Mathf.Lerp(ReachPose, CrouchPose, stateTime / 0.3f);
                if (stateTime >= 0.3f) SetState(State.Chasing);
                break;
        }
        Animate();
    }

    void SetState(State next)
    {
        Current = next;
        stateTime = 0f;
        if (agent.isOnNavMesh) agent.isStopped = next != State.Chasing;
        if (next != State.Chasing) agent.velocity = Vector3.zero;
        if (next == State.Waiting || next == State.Dead) hasClaim = false;
    }

    bool Think()
    {
        if (Time.time < nextThink) return false;
        nextThink = Time.time + 0.2f;
        return true;
    }

    /// Walks to a free place around the player, stops there and bites. It does not back away when the player steps closer.
    void Chase()
    {
        float gap = Gap(transform.position);
        bool think = Think();
        if (think) sees = target.HasClearLine(Eyes);
        // The path can end short of a player who stands inside furniture. From there it stretches.
        bool pathEnds = agent.isOnNavMesh && !agent.pathPending && !settled && agent.velocity.sqrMagnitude < 0.01f && agent.remainingDistance < 0.3f;
        reach = standDistance + Slack + (pathEnds ? 1.2f : 0f);

        if (settled && (gap > standDistance + Slack || !sees)) settled = false;
        else if (!settled && sees && gap <= standDistance && !Crowded(transform.position)) Settle();
        else if (!settled && sees && gap < reach && pathEnds) Settle();

        if (gap < reach) FacePlayer();
        if (gap < reach && Time.time >= nextBite && !target.health.IsDead && target.HasClearLine(Eyes) && target.TakeBiteTurn())
        {
            Settle();
            SetState(State.WindUp);
            return;
        }
        if (settled || !agent.isOnNavMesh) return;
        // Too close and without a place of its own: wait here, never walk through the player.
        if (think) agent.SetDestination(ChoosePlace());
        // The way to a free place may lead past the player. It waits instead of coming closer.
        bool tooClose = sees && gap < standDistance && Vector3.Dot(agent.desiredVelocity, ToHead(transform.position)) > 0f;
        agent.isStopped = tooClose;
        if (tooClose) agent.velocity = Vector3.zero;
    }

    void Settle()
    {
        settled = hasClaim = true;
        claim = transform.position;
        if (!agent.isOnNavMesh) return;
        agent.isStopped = true;
        agent.velocity = Vector3.zero;
    }

    /// From this place to the player's head, along the floor.
    Vector3 ToHead(Vector3 from)
    {
        Vector3 to = target.eyes.position - from;
        to.y = 0f;
        return to;
    }

    /// Metres between the player's head and the front of its own.
    float Gap(Vector3 from) => ToHead(from).magnitude - NoseWalking * scale;

    Vector3 ChoosePlace()
    {
        float ring = standDistance - 0.1f + NoseWalking * scale;
        Vector3 head = target.eyes.position;
        head.y = target.Feet.y;
        // Keeps its choice while it is still good, so it does not dither.
        if (hasClaim && Mathf.Abs(ToHead(claim).magnitude - ring) < 0.3f && !Crowded(claim) && SeesHeadFrom(claim)) return claim;
        Vector3 back = -ToHead(transform.position).normalized;
        // Far away the straight way is good enough.
        if (ToHead(transform.position).magnitude < ring + 6f)
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < 13; i++)
                {
                    // 0, 15, -15, 30 ... 90 degrees round the player. Wider would lead past the face.
                    float angle = 15f * ((i + 1) / 2) * (i % 2 == 0 ? -1f : 1f);
                    Vector3 spot = head + Quaternion.Euler(0f, angle, 0f) * back * (ring + row * 3.3f * scale);
                    if (!NavMesh.SamplePosition(spot, out NavMeshHit hit, 0.4f, NavMesh.AllAreas)) continue;
                    if (Crowded(hit.position) || !SeesHeadFrom(hit.position)) continue;
                    hasClaim = true;
                    return claim = hit.position;
                }
        hasClaim = false;
        return target.Feet;
    }

    bool SeesHeadFrom(Vector3 floor) => target.HasClearLine(floor + Vector3.up * eyeHeight);

    /// Another one has its head there, or its body.
    bool Crowded(Vector3 place)
    {
        Vector3 nose = Nose(place);
        foreach (var other in All)
        {
            if (other == this || !other.hasClaim || other.IsDead) continue;
            float width = 0.55f * (scale + other.scale);
            if ((other.Nose(other.claim) - nose).sqrMagnitude < width * width) return true;
            if ((other.claim - place).sqrMagnitude < width * width) return true;
        }
        return false;
    }

    Vector3 Nose(Vector3 place)
    {
        Vector3 at = place + ToHead(place).normalized * (NoseWalking * scale);
        at.y = place.y;
        return at;
    }

    /// The bite of the model leaps much further than its stand, so the body is held back to keep the face out of the player's.
    void HoldHeadBack()
    {
        float nose = Mathf.Lerp(NoseWalking, NoseBiting.Evaluate(attackPose), attackWeight) * scale;
        float forward = nose - NoseWalking * scale;
        if (target && forward > 0f && Current != State.Jumping)
        {
            // A player who stepped closer than that is bitten without any leap.
            float room = Mathf.Max(0f, Gap(transform.position) - faceDistance);
            body.localPosition += Vector3.back * Mathf.Max(0f, forward - room);
            forward = Mathf.Min(forward, room);
        }
        // The part that can be hit goes with the body.
        Vector3 middle = capsule.center;
        middle.z = capsuleForward + Mathf.Max(0f, forward);
        capsule.center = middle;
    }

    Vector3 Eyes => transform.position + Vector3.up * eyeHeight;

    /// Sees the player, and they are not hidden by the dark.
    public bool NoticesPlayer() => !target.HasEnoughChasers && (target.Shows || target.Distance(transform.position) < target.nearDistance) && SeesPlayer();

    public bool SeesPlayer() => target.Distance(transform.position) < sightDistance && !target.health.IsDead && target.HasClearLine(Eyes);

    bool ReachesPlayer()
    {
        if (Mathf.Abs(target.Feet.y - transform.position.y) > 1.5f) return false;
        return Gap(transform.position) < reach + 0.3f && Vector3.Angle(transform.forward, ToHead(transform.position)) < 50f && target.HasClearLine(Eyes);
    }

    void FacePlayer()
    {
        Vector3 to = ToHead(transform.position);
        if (to.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 240f * Time.deltaTime);
    }

    /// Leaps in an arc to a place on the floor, then chases.
    public void JumpTo(Vector3 landing, float height, float time) => StartCoroutine(Jump(landing, height, time));

    IEnumerator Jump(Vector3 landing, float height, float time)
    {
        SetState(State.Jumping);
        agent.enabled = false;
        Vector3 from = transform.position;
        Vector3 flat = landing - from;
        flat.y = 0f;
        for (float t = 0f; t < 1f && !IsDead;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.1f, time));
            Vector3 at = Vector3.Lerp(from, landing, t);
            at.y += 4f * height * t * (1f - t);
            transform.position = at;
            float rise = 4f * height * (1f - 2f * t) + landing.y - from.y;
            transform.rotation = Quaternion.LookRotation(flat) * Quaternion.Euler(-0.6f * Mathf.Atan2(rise, flat.magnitude) * Mathf.Rad2Deg, 0f, 0f);
            attackPose = Mathf.Lerp(CrouchPose, 0f, t);
            yield return null;
        }
        if (IsDead) yield break;
        transform.rotation = Quaternion.LookRotation(flat);
        agent.enabled = true;
        agent.Warp(landing);
        SetState(State.Chasing);
        Noticed?.Invoke(this);
    }

    IEnumerator Die()
    {
        Current = State.Dead;
        agent.enabled = false;
        foreach (var part in GetComponentsInChildren<Collider>()) part.enabled = false;
        Died?.Invoke(this);
        Vector3 size = body.localScale;
        Quaternion upright = body.localRotation;
        for (float t = 0f; t < 1f;)
        {
            t += Time.deltaTime / Mathf.Max(0.1f, deathTime);
            body.localRotation = upright * Quaternion.Euler(0f, 0f, 90f * Mathf.SmoothStep(0f, 1f, t * 2.5f));
            body.localScale = size * Mathf.Lerp(1f, 0.02f, Mathf.InverseLerp(0.45f, 1f, t));
            yield return null;
        }
        Destroy(gameObject);
    }

    void BuildAnimation()
    {
        int n = looks.Length;
        graphs = new PlayableGraph[n];
        mixers = new AnimationMixerPlayable[n];
        walks = new AnimationClipPlayable[n];
        attacks = new AnimationClipPlayable[n];
        for (int i = 0; i < n; i++)
        {
            graphs[i] = PlayableGraph.Create("Alien");
            mixers[i] = AnimationMixerPlayable.Create(graphs[i], 2);
            walks[i] = AnimationClipPlayable.Create(graphs[i], looks[i].walk);
            attacks[i] = AnimationClipPlayable.Create(graphs[i], looks[i].attack);
            walks[i].SetSpeed(0f);
            attacks[i].SetSpeed(0f);
            graphs[i].Connect(walks[i], 0, mixers[i], 0);
            graphs[i].Connect(attacks[i], 0, mixers[i], 1);
            AnimationPlayableOutput.Create(graphs[i], "Pose", looks[i].animator).SetSourcePlayable(mixers[i]);
            graphs[i].Play();
        }
        Animate();
    }

    void Animate()
    {
        bool attacking = Current == State.WindUp || Current == State.Biting || Current == State.Recovering || Current == State.Jumping;
        attackWeight = Mathf.MoveTowards(attackWeight, attacking ? 1f : 0f, Time.deltaTime / 0.1f);
        float size = Mathf.Max(0.1f, scale);
        // One walk cycle covers about 1.2 m at full size.
        if (Current == State.Chasing) walkTime = Mathf.Repeat(walkTime + agent.velocity.magnitude * Time.deltaTime / (1.2f * size), 1f);
        // The walk clip lets the feet dip 0.2 m twice per cycle, so the body is lifted by that much.
        float dip = Mathf.Sin(walkTime * 2f * Mathf.PI);
        body.localPosition = Vector3.up * (0.2f * dip * dip * (1f - attackWeight) * size);
        HoldHeadBack();
        for (int i = 0; i < looks.Length; i++)
        {
            walks[i].SetTime(walkTime * looks[i].walk.length);
            attacks[i].SetTime(attackPose);
            mixers[i].SetInputWeight(0, 1f - attackWeight);
            mixers[i].SetInputWeight(1, attackWeight);
        }
    }
}
