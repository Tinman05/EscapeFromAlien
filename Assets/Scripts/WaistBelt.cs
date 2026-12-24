using System;
using UnityEngine;
using UnityEngine.Serialization;

/// Belt around the player's waist. The right hand takes and stores the guns, the left hand the scanner
/// and magazines (MagazinePouch), either hand the keycard. B brings the baton into the right hand, Y the scanner into the left.
public class WaistBelt : MonoBehaviour
{
    [Serializable]
    public class Slot
    {
        [Tooltip("ปืนของช่องนี้ (เว้นว่าง = ช่องของมือซ้าย)")]
        public Gun gun;
        [Tooltip("ที่แขวน")]
        public Transform place;
        [Tooltip("ซองที่เรืองแสงเมื่อมืออยู่ใกล้")]
        public Renderer holder;
        [NonSerialized] public Color shown;
    }

    [Header("ตำแหน่งเข็มขัด")]
    [Tooltip("ความสูงของเอว เทียบกับความสูงของตา (0.6 = ตาสูง 1.6 เมตร เอวสูง 0.96)")]
    [Range(0.4f, 0.8f)] public float heightRatio = 0.6f;
    [Tooltip("ก้มมองแล้วหันหน้าได้กี่องศา เข็มขัดจึงหมุนตาม")]
    public float turnFree = 40f;
    [Tooltip("มือเข้าใกล้ช่องกี่เมตรจึงหยิบหรือเก็บได้")]
    public float reach = 0.15f;

    [Header("การหยิบ")]
    [Tooltip("ติ๊ก = ปล่อยปุ่มกำแล้วของกลับไปที่เอวเอง ไม่ติ๊ก = ของค้างในมือโดยไม่ต้องกำ")]
    public bool letGoStores;
    [Tooltip("ปุ่มเรียกกระบองมามือขวา (B = มือขวา)")]
    public OVRInput.RawButton batonButton = OVRInput.RawButton.B;
    [Tooltip("ปุ่มเรียกและเก็บเครื่องสแกนในมือซ้าย (Y = มือซ้าย)")]
    public OVRInput.RawButton scannerButton = OVRInput.RawButton.Y;

    [Header("เครื่องสแกน")]
    [Tooltip("ติ๊ก = ติดบนแขนซ้ายตลอดแบบเดิม ไม่ใช้ช่องที่เอว")]
    public bool scannerOnForearm;
    [Tooltip("ติ๊ก = เริ่มเกมโดยถือเครื่องสแกนในมือ")]
    public bool scannerStartsInHand;
    public Vector3 scannerHandPosition = new Vector3(0f, 0.06f, 0.03f);
    public Vector3 scannerHandRotation = new Vector3(305f, 180f, 0f);

    [Header("ช่อง")]
    public Slot[] gunSlots;
    public Slot scannerSlot;
    [Tooltip("ช่องแมกกาซีน (เดิมเป็นช่องกระบอง)")]
    [FormerlySerializedAs("batonSlot")]
    public Slot magazineSlot;
    public Slot cardSlot;
    public Color glow = new Color(0.2f, 1.6f, 2f);
    [Tooltip("สีไฟบนช่องการ์ดเมื่อมีการ์ดอยู่")]
    public Color cardGlow = new Color(0.1f, 1.2f, 0.3f);

    [Header("อ้างอิง")]
    public WeaponBelt guns;
    public Baton baton;
    public ArmScanner scanner;
    public Keycard card;
    public MagazinePouch magazines;
    public PlayerHand leftHand;
    public PlayerHand rightHand;
    public Transform eyes;

    public bool ScannerInHand { get; private set; }
    public bool BatonInRightHand { get; private set; }

    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    MaterialPropertyBlock block;
    Slot leftNear, rightNear;
    Gun gunBefore, gunBeforeCard;
    Transform forearm;
    Vector3 forearmPosition;
    Quaternion forearmRotation;
    float yaw;
    bool leftWas, rightWas;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        forearm = scanner.transform.parent;
        forearmPosition = scanner.transform.localPosition;
        forearmRotation = scanner.transform.localRotation;
        foreach (var slot in gunSlots) guns.SetSlot(slot.gun, slot.place);
    }

    void Start()
    {
        yaw = HeadYaw(out _);
        Follow();
        ScannerInHand = scannerStartsInHand;
        scannerSlot.place.gameObject.SetActive(!scannerOnForearm);
        PlaceScanner();
        PlaceBaton();
    }

    void Update()
    {
        bool left = OVRInput.Get(OVRInput.RawAxis1D.LHandTrigger) > (leftWas ? 0.35f : 0.55f);
        bool right = OVRInput.Get(OVRInput.RawAxis1D.RHandTrigger) > (rightWas ? 0.35f : 0.55f);
        Tick(left, right, OVRInput.GetDown(batonButton), OVRInput.GetDown(scannerButton));
    }

    void LateUpdate() => Follow();

    /// One frame of buttons. Public so it can be driven without controllers.
    public void Tick(bool leftGrip, bool rightGrip, bool batonPressed, bool scannerPressed = false)
    {
        FindNearSlots();
        if (leftGrip != leftWas) LeftGrip(leftGrip);
        if (rightGrip != rightWas) RightGrip(rightGrip);
        leftWas = leftGrip;
        rightWas = rightGrip;
        if (batonPressed && !guns.buttonCyclesGuns) SwitchBaton();
        if (scannerPressed) SwitchScanner();
        magazines.Tick();
        // Something in the hand of Meta's grab hides the device.
        scanner.ShowDevice(!ScannerInHand || !leftHand.IsGrabbing);
        Light(scannerSlot, leftNear == scannerSlot ? glow : Color.black);
        Light(magazineSlot, leftNear == magazineSlot ? glow : Color.black);
        foreach (var slot in gunSlots) Light(slot, rightNear == slot ? glow : Color.black);
        Light(cardSlot, leftNear == cardSlot || rightNear == cardSlot ? glow : card.AtWaist ? cardGlow : Color.black);
    }

    // ---- Hands at the belt

    void FindNearSlots()
    {
        Slot left = null, right = null;
        bool cardOnBelt = card.AtWaist;
        if (!leftHand.IsGrabbing && card.Holder != leftHand && !magazines.Held)
        {
            float best = Mathf.Min(reach, leftHand.NearestThing);
            if (cardOnBelt) Nearer(leftHand, cardSlot, ref left, ref best);
            if (!scannerOnForearm) Nearer(leftHand, scannerSlot, ref left, ref best);
            if (magazines.CanTake) Nearer(leftHand, magazineSlot, ref left, ref best);
        }
        if (!rightHand.IsGrabbing && card.Holder != rightHand)
        {
            // A plush or cup nearer to the hand than the slot goes first.
            float best = Mathf.Min(reach, rightHand.NearestThing);
            if (cardOnBelt) Nearer(rightHand, cardSlot, ref right, ref best);
            foreach (var slot in gunSlots)
                if (guns.Has(slot.gun)) Nearer(rightHand, slot, ref right, ref best);
        }
        if (left != null && left != leftNear) leftHand.Vibrate(0.2f, 0.04f);
        if (right != null && right != rightNear) rightHand.Vibrate(0.2f, 0.04f);
        leftNear = left;
        rightNear = right;
        // At the belt the grip belongs to the belt, everywhere else to Meta's grab.
        leftHand.GrabBlocked = left != null || magazines.Held || card.Holder == leftHand || CardInReach(leftHand);
        rightHand.GrabBlocked = right != null || card.Holder == rightHand || CardInReach(rightHand);
    }

    /// The card still lies where it was found, and this hand can take it.
    bool CardInReach(PlayerHand hand) => !card.IsCarried && !hand.IsGrabbing && card.IsNear(hand);

    void Nearer(PlayerHand hand, Slot slot, ref Slot nearest, ref float best)
    {
        float distance = Vector3.Distance(hand.transform.position, slot.place.position);
        if (distance >= best) return;
        best = distance;
        nearest = slot;
    }

    /// The card stays in the hand only while the grip is held. Returns true when the grip was about the card.
    bool CardGrip(PlayerHand hand, Slot near, bool down)
    {
        if (!down)
        {
            if (card.Holder != hand) return false;
            StoreCard();
            return true;
        }
        if (near != cardSlot && !CardInReach(hand)) return false;
        // What the hand held waits in its own slot.
        if (hand == rightHand)
        {
            gunBeforeCard = guns.Current;
            guns.PutAway();
        }
        card.PutInHand(hand);
        PlaceScanner();
        PlaceBaton();
        return true;
    }

    /// Puts the card at the waist and gives the hand back what it held before.
    public void StoreCard()
    {
        PlayerHand hand = card.Holder;
        card.PutInSlot(cardSlot.place);
        GiveBack(hand);
    }

    /// The card was scanned: it is gone, and the hand gets back what it held before.
    public void UseCard()
    {
        PlayerHand hand = card.Holder;
        card.UseUp();
        GiveBack(hand);
    }

    void GiveBack(PlayerHand hand)
    {
        if (!hand) return;
        hand.Vibrate(0.4f, 0.08f);
        PlaceScanner();
        PlaceBaton();
        if (hand != rightHand || !gunBeforeCard) return;
        guns.Take(gunBeforeCard);
        gunBeforeCard = null;
    }

    void LeftGrip(bool down)
    {
        if (!down) magazines.PutBack();
        if (CardGrip(leftHand, leftNear, down)) return;
        if (down && leftNear == magazineSlot)
        {
            // The hand has to be empty, so the scanner goes to the waist first.
            HoldScanner(false);
            magazines.Take();
            leftHand.Vibrate(0.5f, 0.08f);
            return;
        }
        if (down && leftNear != null)
        {
            HoldScanner(!ScannerInHand);
            leftHand.Vibrate(0.5f, 0.08f);
        }
        else if (!down && letGoStores && ScannerInHand && !scannerOnForearm) HoldScanner(false);
    }

    void RightGrip(bool down)
    {
        if (CardGrip(rightHand, rightNear, down)) return;
        if (down && rightNear != null)
        {
            if (guns.Current == rightNear.gun) guns.PutAway();
            else
            {
                // Any gun in the hand goes to its own slot first.
                ReturnBaton();
                guns.Take(rightNear.gun);
            }
            rightHand.Vibrate(0.5f, 0.08f);
        }
        else if (!down && letGoStores && guns.Current && !rightHand.IsGrabbing) guns.PutAway();
    }

    public void HoldScanner(bool inHand)
    {
        if (scannerOnForearm || ScannerInHand == inHand) return;
        ScannerInHand = inHand;
        PlaceScanner();
    }

    /// Calls the scanner into the left hand, or stores it. A hand that holds something else keeps it.
    public void SwitchScanner()
    {
        if (scannerOnForearm) return;
        if (leftHand.IsGrabbing || magazines.Held || card.Holder == leftHand)
        {
            leftHand.Vibrate(0.3f, 0.25f);
            return;
        }
        HoldScanner(!ScannerInHand);
        leftHand.Vibrate(0.5f, 0.08f);
    }

    /// The gun goes to the belt and the baton comes to the right hand, or both go back.
    public void SwitchBaton()
    {
        if (BatonInRightHand && card.Holder != rightHand)
        {
            ReturnBaton();
            if (gunBefore) guns.Take(gunBefore);
        }
        else if (baton.IsThrown || card.Holder == rightHand)
        {
            // It still has to come back by itself, or the button would be a way round the wait.
            rightHand.Vibrate(0.3f, 0.25f);
            return;
        }
        else
        {
            gunBefore = guns.Current;
            guns.PutAway();
            BatonInRightHand = true;
            PlaceBaton();
        }
        rightHand.Vibrate(0.5f, 0.08f);
    }

    void ReturnBaton()
    {
        if (!BatonInRightHand) return;
        BatonInRightHand = false;
        PlaceBaton();
    }

    /// Out of sight until the button calls it.
    void PlaceBaton()
    {
        if (BatonInRightHand && card.Holder != rightHand) baton.SetHand(rightHand, OVRInput.RawAxis1D.RIndexTrigger);
        else baton.Hide(magazineSlot.place);
    }

    bool InLeftHand => ScannerInHand && card.Holder != leftHand;

    void PlaceScanner()
    {
        Transform device = scanner.transform;
        if (scannerOnForearm)
        {
            device.SetParent(forearm, false);
            device.SetLocalPositionAndRotation(forearmPosition, forearmRotation);
        }
        else if (InLeftHand)
        {
            device.SetParent(leftHand.transform, false);
            device.SetLocalPositionAndRotation(scannerHandPosition, Quaternion.Euler(scannerHandRotation));
        }
        else
        {
            device.SetParent(scannerSlot.place, false);
            device.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }
    }

    void Light(Slot slot, Color color)
    {
        if (slot.shown == color || !slot.holder) return;
        slot.shown = color;
        block.SetColor(EmissionId, color);
        slot.holder.SetPropertyBlock(block);
    }

    // ---- Following the body

    /// Moves the belt to the waist. It sits in the tracking space, so ducking in the vent lowers it with the view.
    public void Follow()
    {
        Transform space = transform.parent;
        float head = HeadYaw(out float down);
        float off = Mathf.DeltaAngle(yaw, head);
        bool atBelt = leftNear != null || rightNear != null;
        // Looking down to find a slot must not turn the slot away.
        if (down < 0.45f && !atBelt) yaw += off * (1f - Mathf.Exp(-6f * Time.deltaTime));
        else if (Mathf.Abs(off) > turnFree) yaw = head - Mathf.Sign(off) * turnFree;

        Vector3 eye = space.InverseTransformPoint(eyes.position);
        // The body is behind the eyes, and more so when the head leans forward.
        Vector3 back = Quaternion.Euler(0f, head, 0f) * Vector3.back * (0.08f + 0.1f * Mathf.Clamp01(down));
        transform.localPosition = new Vector3(eye.x + back.x, eye.y * heightRatio, eye.z + back.z);
        transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    /// Which way the head points, also when it looks straight down. down: 0 = level, 1 = straight down.
    float HeadYaw(out float down)
    {
        Transform space = transform.parent;
        Vector3 forward = space.InverseTransformDirection(eyes.forward);
        Vector3 up = space.InverseTransformDirection(eyes.up);
        down = -forward.y;
        Vector3 flat = forward - up * forward.y;
        return Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
    }
}
