using System.Collections.Generic;
using UnityEngine;

/// The guns the player owns. At most one is in the right hand, the others hang at the waist (WaistBelt).
/// Guns are never dropped.
public class WeaponBelt : MonoBehaviour
{
    [Tooltip("มือที่ถือปืน")]
    public PlayerHand hand;
    public ShotEffects effects;
    [Tooltip("ตัวผู้เล่น (กระสุนจะไม่โดนตัวเอง)")]
    public Transform player;
    [Tooltip("ปืนที่มีตั้งแต่เริ่มเกม")]
    public Gun startGun;
    [Tooltip("ปุ่มยิง")]
    public OVRInput.RawAxis1D fireTrigger = OVRInput.RawAxis1D.RIndexTrigger;
    [Tooltip("ติ๊ก = ปุ่มด้านล่างเปลี่ยนปืนวนไปแบบเดิม (แทนการเรียกกระบอง)")]
    public bool buttonCyclesGuns;
    [Tooltip("ปุ่มเปลี่ยนปืน (B = มือขวา) ใช้เมื่อติ๊กช่องบน")]
    public OVRInput.RawButton switchButton = OVRInput.RawButton.B;
    [Tooltip("ติ๊ก = เก็บปืนในห้องแล้วมาอยู่ในมือเลย ไม่ติ๊ก = ไปอยู่ที่เอว")]
    public bool pickupGoesToHand;
    [Tooltip("ติ๊ก = ปืนที่เก็บตามห้องต้องใช้กล่องกระสุน ไม่ติ๊ก = กระสุนไม่จำกัด")]
    public bool useAmmoBoxes = true;
    [Tooltip("ตัวเลขกระสุนบนปืน")]
    public TextMesh ammoLabel;
    [Tooltip("สีตัวเลขตอนกระสุนหมด")]
    public Color emptyColor = new Color(1f, 0.15f, 0.1f);

    readonly List<Gun> owned = new List<Gun>();
    readonly Dictionary<Gun, Transform> slots = new Dictionary<Gun, Transform>();
    Gun[] all;
    bool triggerWasDown, waitForRelease;
    string shownText;
    Color labelColor;

    /// The gun in the hand, or null.
    public Gun Current { get; private set; }
    public IReadOnlyList<Gun> Owned => owned;
    public bool Has(Gun gun) => owned.Contains(gun);

    void Awake()
    {
        all = GetComponentsInChildren<Gun>(true);
        foreach (var gun in all) gun.gameObject.SetActive(false);
        if (ammoLabel) labelColor = ammoLabel.color;
        owned.Add(startGun);
        Take(startGun);
    }

    /// Where a gun hangs while it is not in the hand. Without a slot it is hidden instead.
    public void SetSlot(Gun gun, Transform place) => slots[gun] = place;

    void Update()
    {
        if (buttonCyclesGuns && OVRInput.GetDown(switchButton)) Next();
        float pull = OVRInput.Get(fireTrigger);
        // Two different limits, so a half-pressed trigger does not flicker.
        Tick(pull > (triggerWasDown ? 0.35f : 0.55f));
    }

    /// One frame of trigger input. Public so it can be driven without a controller.
    public void Tick(bool triggerDown)
    {
        foreach (var gun in owned) gun.Tick();
        if (!triggerDown) waitForRelease = false;
        bool pressed = triggerDown && !triggerWasDown;
        triggerWasDown = triggerDown;
        bool free = !hand.IsGrabbing;
        if (Current)
        {
            if (Current.gameObject.activeSelf != free) Current.gameObject.SetActive(free);
            if (free && triggerDown && !waitForRelease && (pressed || Current.automatic))
            {
                if (Current.TryFire(!useAmmoBoxes, player, effects)) hand.Vibrate(Current.vibration, 0.06f);
                else if (pressed && IsEmpty) hand.Vibrate(0.15f, 0.03f);
            }
        }
        ShowAmmo(free && Current);
    }

    bool IsEmpty => Current.Ammo <= 0 && (useAmmoBoxes || Current.ammoSource == Gun.AmmoSource.RefillsItself);

    public void Next() => Take(owned[(owned.IndexOf(Current) + 1) % owned.Count]);

    /// Takes a gun the player owns. The one in the hand goes back to its slot.
    public void Take(Gun gun)
    {
        if (gun == Current || !Has(gun)) return;
        PutAway();
        Current = gun;
        // A trigger already held down belonged to something else.
        waitForRelease = true;
        Attach(gun, transform);
        gun.gameObject.SetActive(true);
    }

    /// Puts the gun in the hand back on the belt.
    public void PutAway()
    {
        if (!Current) return;
        Hang(Current);
        Current = null;
    }

    void Hang(Gun gun)
    {
        bool hasSlot = slots.TryGetValue(gun, out Transform place) && place;
        if (hasSlot) Attach(gun, place);
        gun.gameObject.SetActive(hasSlot);
    }

    static void Attach(Gun gun, Transform to)
    {
        gun.transform.SetParent(to, false);
        gun.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    /// Adds a gun to the belt. Returns false when the player already has it.
    public bool Collect(Gun gun)
    {
        if (Has(gun)) return false;
        owned.Add(gun);
        if (pickupGoesToHand) Take(gun);
        else Hang(gun);
        hand.Vibrate(0.6f, 0.15f);
        return true;
    }

    /// One ammo box gives magazines to every gun that uses them, also to those not found yet.
    public bool AddAmmoBox()
    {
        bool added = false;
        foreach (var gun in all) added |= gun.AddBox();
        return added;
    }

    /// After dying (MagazinePouch).
    public void Restock()
    {
        foreach (var gun in all) gun.Restock();
    }

    void ShowAmmo(bool visible)
    {
        if (!ammoLabel) return;
        string text = "";
        if (visible)
        {
            if (Current.IsRefilling) text = "...";
            else if (Current.ammoSource == Gun.AmmoSource.RefillsItself || useAmmoBoxes) text = Current.Ammo.ToString();
        }
        if (text == shownText) return;
        shownText = text;
        ammoLabel.text = text;
        ammoLabel.color = text == "0" ? emptyColor : labelColor;
    }
}
