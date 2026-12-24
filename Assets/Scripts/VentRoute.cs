using System.Collections;
using Oculus.Interaction.Locomotion;
using UnityEngine;
using MetaCharacter = Oculus.Interaction.Locomotion.CharacterController;

/// Vent between the hall and the boss room: lowers the view at the open mouth, slows the player down
/// and jumps down to the ring at the far end.
public class VentRoute : MonoBehaviour
{
    [Header("ปากช่องลม (จุดกลางพื้นช่อง ลูกศรน้ำเงินชี้ออก)")]
    public Transform hallMouth;
    public Transform bossMouth;
    public VentGrate hallGrate;
    public VentGrate bossGrate;
    [Tooltip("ครึ่งความกว้างของปากช่อง (เมตร)")]
    public float halfWidth = 1.35f;

    [Header("ย่อตัว")]
    [Tooltip("ความสูงของผู้เล่นในช่องลม (เมตร)")]
    public float crawlHeight = 1.25f;
    [Tooltip("เริ่มย่อเมื่อห่างจากปากช่องฝั่งโถงกี่เมตร")]
    public float duckDistance = 2f;
    [Tooltip("ยิ่งมาก ยิ่งย่อช้า (วินาที)")]
    public float duckTime = 0.25f;
    [Tooltip("ความเร็วในช่องลม (เดินปกติ 30)")]
    public float crawlSpeed = 20f;

    [Header("กระโดดลงห้องบอส")]
    [Tooltip("จุดลงบนวงแหวน")]
    public Transform landing;
    [Tooltip("ใช้เวลากี่วินาที")]
    public float jumpTime = 1.25f;

    [Header("ผู้เล่นและบอส")]
    public FirstPersonLocomotor locomotor;
    public MetaCharacter character;
    public Transform playerOrigin;
    public Transform playerEyes;
    public BossBeamAttack bossAttack;

    /// True while the player is ducked at the open mouth or inside the vent.
    public bool IsActive { get; private set; }
    public bool IsJumping { get; private set; }

    /// Player is in the passage itself, not just ducked in front of it.
    public bool PlayerInside => IsInside(Feet());

    const float EyesToHeadTop = 0.11f;
    float offset, offsetSpeed, normalSpeed, runningSpeed;

    void Update()
    {
        if (IsJumping) return;
        Vector3 feet = Feet();
        bool active = IsInside(feet) || AtHallMouth(feet);
        if (active && !IsActive) Enter();
        else if (!active && IsActive) Leave();

        float wanted = 0f;
        if (IsActive)
        {
            // What the player's own height would be, with Meta's crouch button if it is on.
            float own = playerEyes.position.y - playerOrigin.position.y + EyesToHeadTop
                + (locomotor.IsCrouching ? locomotor.CrouchHeightOffset : 0f);
            wanted = Mathf.Min(0f, crawlHeight - own);
        }
        offset = Mathf.SmoothDamp(offset, wanted, ref offsetSpeed, duckTime);
        if (!IsActive && Mathf.Abs(offset) < 0.002f) offset = offsetSpeed = 0f;
        locomotor.HeightOffset = offset;

        if (bossGrate.IsOff && IsInside(feet) && Mathf.Abs(feet.x - bossMouth.position.x) < halfWidth)
        {
            float toEdge = bossMouth.position.z - feet.z;
            // Stick pushed forward at the opening, or really walked up to the edge.
            if ((toEdge < 0.35f && locomotor.Velocity.z > 0.3f) || toEdge < 0.05f) StartCoroutine(JumpDown());
        }
    }

    void Enter()
    {
        IsActive = true;
        normalSpeed = locomotor.SpeedFactor;
        runningSpeed = locomotor.RunningSpeedFactor;
        locomotor.SpeedFactor = Mathf.Min(crawlSpeed, normalSpeed);
        locomotor.RunningSpeedFactor = Mathf.Min(crawlSpeed, runningSpeed);
    }

    void Leave()
    {
        IsActive = false;
        locomotor.SpeedFactor = normalSpeed;
        locomotor.RunningSpeedFactor = runningSpeed;
    }

    IEnumerator JumpDown()
    {
        IsJumping = true;
        if (bossAttack) bossAttack.Suspend();
        locomotor.DisableMovement();
        // Keeps the character from snapping to the floor on the way.
        float step = character.MaxStep;
        character.MaxStep = 0f;

        Vector3 from = Feet();
        Vector3 to = new Vector3(from.x, landing.position.y + 0.02f, landing.position.z);
        float startOffset = offset;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.1f, jumpTime));
            // Leaves at walking speed, and only drops once the body has cleared the edge of the opening.
            float forward = t + t * t - t * t * t;
            float down = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 1f, t));
            Vector3 at = Vector3.Lerp(from, to, forward);
            at.y = Mathf.Lerp(from.y, to.y, down);
            offset = Mathf.Lerp(startOffset, 0f, Mathf.SmoothStep(0f, 1f, t));
            locomotor.HeightOffset = offset;
            locomotor.HandleLocomotionEvent(new LocomotionEvent(0, at, LocomotionEvent.TranslationType.Absolute));
            yield return null;
        }

        offsetSpeed = 0f;
        character.MaxStep = step;
        locomotor.EnableMovement();
        Leave();
        while (!character.IsGrounded) yield return null;
        if (bossAttack) bossAttack.ResetAttack();
        IsJumping = false;
    }

    /// Feet inside the passage itself.
    bool IsInside(Vector3 feet)
    {
        return feet.y > bossMouth.position.y - 0.5f && feet.z < hallMouth.position.z
            && feet.x > bossMouth.position.x - 2f && feet.x < hallMouth.position.x + 2f;
    }

    bool AtHallMouth(Vector3 feet)
    {
        if (!hallGrate.IsOff) return false;
        // A little further out once ducked, so standing on the border does not flicker.
        float reach = duckDistance + (IsActive ? 0.2f : 0f);
        Vector3 p = feet - hallMouth.position;
        return p.z >= 0f && p.z < reach && Mathf.Abs(p.x) < halfWidth && Mathf.Abs(p.y) < 1f;
    }

    Vector3 Feet() => character.Pose.position + Vector3.down * (character.Height * 0.5f + character.SkinWidth);
}
