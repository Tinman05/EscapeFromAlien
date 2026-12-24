using System.Collections;
using Oculus.Interaction.Locomotion;
using UnityEngine;
using MetaCharacter = Oculus.Interaction.Locomotion.CharacterController;

/// Scan the card in the hall, ride the lift, walk out to the boss.
public class LiftSequence : MonoBehaviour
{
    public enum Step { WaitingForCard, HallOpen, Riding, BossOpen, Done }

    [Header("คีย์การ์ด")]
    public Keycard card;
    public WaistBelt belt;
    [Tooltip("โมเดลที่สแกนบนกำแพง")]
    public Transform scanner;
    public PlayerHand leftHand;
    public PlayerHand rightHand;
    [Tooltip("มือที่มีการ์ดเข้าใกล้ที่สแกนกี่เมตรจึงสแกน")]
    public float scanRange = 0.5f;

    [Header("ประตู")]
    public SlidingDoor hallWhiteDoor;
    public SlidingDoor hallLiftDoor;
    public SlidingDoor bossWhiteDoor;
    public SlidingDoor bossLiftDoor;

    [Header("ลิฟต์")]
    [Tooltip("ตัวลิฟต์ฝั่งโถงและฝั่งบอส ผู้เล่นถูกย้ายไปที่เดียวกันของอีกตัว")]
    public Transform hallLift;
    public Transform bossLift;
    [Tooltip("ต้องเดินพ้นประตูลิฟต์เข้าไปกี่เมตรประตูจึงปิด")]
    public float insideDepth = 0.7f;
    [Tooltip("ลิฟต์วิ่งกี่วินาที")]
    public float rideTime = 2f;
    [Tooltip("ปิดประตูตามหลังเมื่อผู้เล่นออกไปหาบอสแล้ว")]
    public bool closeBehindPlayer = true;
    [Tooltip("ต้องห่างจากประตูขาวฝั่งบอสกี่เมตรจึงปิดตามหลัง")]
    public float leaveDistance = 1.5f;

    [Header("ผู้เล่นและบอส")]
    public FirstPersonLocomotor locomotor;
    public MetaCharacter character;
    public BossBeamAttack bossAttack;

    public Step Current { get; private set; }

    PlayerHealth health;
    float hallDoorZ, bossDoorZ, bossWhiteZ;

    void Awake()
    {
        health = FindFirstObjectByType<PlayerHealth>();
        hallDoorZ = hallLiftDoor.parts[0].transform.GetComponentInChildren<Renderer>().bounds.center.z;
        bossDoorZ = bossLiftDoor.parts[0].transform.GetComponentInChildren<Renderer>().bounds.center.z;
        bossWhiteZ = bossWhiteDoor.parts[0].transform.GetComponentInChildren<Renderer>().bounds.center.z;
    }

    IEnumerator Start()
    {
        while (!CardAtScanner()) yield return null;
        belt.UseCard();
        leftHand.Vibrate(0.8f, 0.25f);
        rightHand.Vibrate(0.8f, 0.25f);

        // The card is used up now, so from here on the hall doors never lock again.
        Current = Step.HallOpen;
        yield return hallWhiteDoor.Open();
        while (true)
        {
            yield return hallLiftDoor.Open();
            while (!InLift(hallLift, hallDoorZ, insideDepth)) yield return null;
            yield return hallLiftDoor.Close();
            // The player may have slipped back out while the door was closing.
            if (!InLift(hallLift, hallDoorZ, 0f)) continue;

            Current = Step.Riding;
            yield return hallWhiteDoor.Close();
            yield return new WaitForSeconds(rideTime * 0.5f);
            // Dying in the lift puts the player back at the start, so the way in opens again.
            while (health.IsDead) yield return null;
            if (InLift(hallLift, hallDoorZ, 0f)) break;
            Current = Step.HallOpen;
            yield return hallWhiteDoor.Open();
        }

        bossAttack.Suspend();
        Vector3 move = bossLift.position - hallLift.position;
        locomotor.HandleLocomotionEvent(new LocomotionEvent(0, Feet() + move + Vector3.up * 0.03f,
            LocomotionEvent.TranslationType.Absolute));
        yield return new WaitForSeconds(rideTime * 0.5f);

        Current = Step.BossOpen;
        yield return bossWhiteDoor.Open();
        yield return bossLiftDoor.Open();
        while (Feet().z > bossWhiteZ - leaveDistance) yield return null;

        Current = Step.Done;
        bossAttack.ResetAttack();
        if (!closeBehindPlayer) yield break;
        yield return bossWhiteDoor.Close();
        yield return bossLiftDoor.Close();
    }

    bool CardAtScanner()
    {
        return card.Holder && Vector3.Distance(card.Holder.transform.position, scanner.position) < scanRange;
    }

    Vector3 Feet() => character.Pose.position + Vector3.down * (character.Height * 0.5f + character.SkinWidth);

    bool InLift(Transform lift, float doorZ, float depth)
    {
        Vector3 p = Feet() - lift.position;
        return Mathf.Abs(p.x) < 2.8f && Mathf.Abs(p.y) < 1f && Feet().z > doorZ + depth && p.z < 3f;
    }
}
