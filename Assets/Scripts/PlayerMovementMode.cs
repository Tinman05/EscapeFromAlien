using Oculus.Interaction.Locomotion;
using UnityEngine;
using MetaCharacter = Oculus.Interaction.Locomotion.CharacterController;

/// Decides which stick walks and which one turns, turns the view smoothly, and brings a player who falls out of the map back.
/// Walking is Meta's own (ControllerSlideInteractor). There is no teleport.
[DefaultExecutionOrder(-200)]
public class PlayerMovementMode : MonoBehaviour
{
    [Tooltip("ตัวละครของ Meta (Locomotor/PlayerController)")]
    public MetaCharacter character;

    public enum Hand { Left, Right }

    [Header("ก้านควบคุม")]
    [Tooltip("มือที่ใช้เดิน (กดก้าน = วิ่ง) อีกมือใช้หมุนตัว (กดก้าน = ย่อ)")]
    public Hand walkHand = Hand.Left;
    [Tooltip("LocomotionControllerInteractorGroup ของมือซ้ายและมือขวา")]
    public Transform leftSticks;
    public Transform rightSticks;

    [Header("หมุนตัว")]
    [Tooltip("หมุนเร็วสุดกี่องศาต่อวินาทีเมื่อโยกก้านสุด")]
    [Range(20f, 170f)] public float turnSpeed = 90f;
    [Tooltip("ช่วงกลางก้านที่ไม่นับ")]
    [Range(0.05f, 0.6f)] public float deadZone = 0.2f;

    [Header("กันตกแมพ")]
    [Tooltip("ไม่มีพื้นอยู่ข้างใต้นานกี่วินาทีจึงพากลับ")]
    public float fallTime = 0.4f;
    [Tooltip("พื้นข้างใต้ต้องไม่ไกลกว่ากี่เมตร")]
    public float floorDistance = 60f;

    /// Times the body was squeezed through a wall and put back at once.
    public int WallsBlocked { get; private set; }
    /// Times the player was brought back after falling out.
    public int Rescues { get; private set; }

    const float MarkEvery = 0.5f;
    readonly Collider[] hits = new Collider[16];
    OVRInput.RawAxis2D turnStick;
    FirstPersonLocomotor locomotor;
    Vector3 safe, recent;
    float lost, nextMark;
    Vector3 lastCentre, clear;
    float lastBlock;
    int blocksInRow;
    bool hasSafe, facingFixed, hasLast;

    void Awake()
    {
        locomotor = character.GetComponent<FirstPersonLocomotor>();
        SetHands();
    }

    /// Gives walking and running to one hand, turning and ducking to the other.
    public void SetHands()
    {
        foreach (var sticks in new[] { leftSticks, rightSticks })
        {
            bool walks = sticks == (walkHand == Hand.Left ? leftSticks : rightSticks);
            sticks.Find("ControllerSlideInteractor").gameObject.SetActive(walks);
            sticks.Find("ControllerLocomotionSlideActions/Run").gameObject.SetActive(walks);
            sticks.Find("ControllerLocomotionSlideActions/Crouch").gameObject.SetActive(!walks);
        }
        turnStick = walkHand == Hand.Left ? OVRInput.RawAxis2D.RThumbstick : OVRInput.RawAxis2D.LThumbstick;
    }


    void Update()
    {
        Turn(OVRInput.Get(turnStick));
        LimitJump();
        KeepInMap();
    }

    void LateUpdate()
    {
        BlockWalls();
        if (facingFixed) return;
        facingFixed = true;
        // Meta's FirstPersonLocomotor starts with an all-zero rotation, which would turn the rig
        // to world yaw 0 at the end of the first frame. Re-enabling it resets that value.
        locomotor.enabled = false;
        locomotor.enabled = true;
    }

    /// One frame of the turning stick. Public so it can be driven without a controller.
    public void Turn(Vector2 stick)
    {
        float amount = Mathf.InverseLerp(deadZone, 0.95f, Mathf.Abs(stick.x));
        // Pushing the stick up or down must not turn, even when it leans a little.
        if (amount <= 0f || Mathf.Abs(stick.x) < Mathf.Abs(stick.y) * 0.6f) return;
        float speed = Mathf.Sign(stick.x) * amount * turnSpeed;
        locomotor.HandleLocomotionEvent(new LocomotionEvent(0, Quaternion.AngleAxis(speed, Vector3.up), LocomotionEvent.RotationType.Velocity));
    }

    /// Meta adds up jumps pressed quickly against the slanted foot of a wall, which would carry the player up it.
    void LimitJump()
    {
        Vector3 v = locomotor.Velocity;
        if (v.y <= locomotor.JumpForce) return;
        v.y = locomotor.JumpForce;
        locomotor.Velocity = v;
    }

    /// Running and jumping into a corner can squeeze Meta's body through a wall. Its middle must never cross one.
    void BlockWalls()
    {
        Vector3 centre = character.Pose.position;
        Vector3 move = centre - lastCentre;
        bool walked = hasLast && !locomotor.IgnoringVelocity && move.sqrMagnitude < 1f;
        if (walked && Physics.Linecast(lastCentre, centre, character.LayerMask, QueryTriggerInteraction.Ignore))
        {
            WallsBlocked++;
            blocksInRow = Time.time - lastBlock < 0.2f ? blocksInRow + 1 : 1;
            lastBlock = Time.time;
            // Wedged in a corner: back to the last place with room to stand.
            if (blocksInRow > 3 && hasSafe) lastCentre = clear;
            character.SetPosition(lastCentre);
            // The head comes back with the body, or it would pull the body through again.
            locomotor.ResetPlayerToCharacter();
            locomotor.Velocity = Vector3.zero;
            return;
        }
        lastCentre = centre;
        hasLast = true;
        if (character.IsGrounded && CanStandAt(Feet)) clear = centre;
    }

    Vector3 Feet => character.Pose.position + Vector3.down * (character.Height * 0.5f + character.SkinWidth);

    void KeepInMap()
    {
        Vector3 feet = Feet;
        if (character.IsGrounded)
        {
            lost = 0f;
            if (Time.time < nextMark || !CanStandAt(feet)) return;
            nextMark = Time.time + MarkEvery;
            // The place before the last one, so it is never the edge the player went over.
            safe = hasSafe ? recent : feet;
            recent = feet;
            hasSafe = true;
            return;
        }
        bool floorBelow = Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.down, floorDistance, character.LayerMask, QueryTriggerInteraction.Ignore);
        lost = floorBelow ? 0f : lost + Time.deltaTime;
        if (lost < fallTime || !hasSafe) return;
        lost = 0f;
        Rescues++;
        Debug.Log($"[Player] fell out of the map at {feet}, back to {safe}");
        locomotor.HandleLocomotionEvent(new LocomotionEvent(0, safe + Vector3.up * 0.02f, LocomotionEvent.TranslationType.Absolute));
    }

    /// The player's body fits here.
    public bool CanStandAt(Vector3 feet)
    {
        // Lift the capsule a little so the floor itself is not counted as an obstacle.
        const float lift = 0.05f;
        float r = character.Radius;
        Vector3 bottom = feet + Vector3.up * (r + lift);
        Vector3 top = feet + Vector3.up * Mathf.Max(character.Height - r, r + lift);
        int n = Physics.OverlapCapsuleNonAlloc(bottom, top, r, hits, character.LayerMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!hits[i].transform.IsChildOf(character.transform)) return false;
        return true;
    }
}
