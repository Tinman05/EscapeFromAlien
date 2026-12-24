using Oculus.Interaction;
using UnityEngine;

/// Grate over a vent opening. It blocks the way until the baton (and the player's hand) takes it off.
[RequireComponent(typeof(Rigidbody))]
public class VentGrate : MonoBehaviour
{
    public enum State { Fixed, Loose, Off }

    public Baton baton;
    [Tooltip("เปิด = ตีครั้งเดียวหล่นเอง, ปิด = ตีให้หลวมแล้วดึงออก")]
    public bool fallsOnFirstHit;
    [Tooltip("ตีซ้ำตอนหลวมแล้วก็หล่น (เผื่อดึงไม่ออก)")]
    public bool secondHitKnocksOff = true;
    [Tooltip("ต้องรอกี่วินาทีหลังหลวมจึงตีให้หล่นได้")]
    public float secondHitDelay = 1f;
    [Tooltip("ตอนหลวม เอียงออกกี่องศา")]
    public float looseTilt = 5f;
    [Tooltip("ความเร็วตอนหล่น (เมตร/วินาที) ออกไปทางด้านหน้าตะแกรง")]
    public float fallSpeed = 1.2f;
    [Tooltip("เลเยอร์ตอนหลุดแล้ว ผู้เล่นเดินผ่านได้")]
    public int offLayer = 8;
    [Tooltip("ตัวจับของ Meta ใช้ได้เมื่อตะแกรงหลวมแล้ว")]
    public Grabbable grabbable;
    public MonoBehaviour[] grabParts;

    public State Current { get; private set; }
    public bool IsOff => Current == State.Off;

    Rigidbody body;
    float looseAt;
    bool wasHeld;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        foreach (var part in grabParts) part.enabled = false;
    }

    void OnEnable() => baton.OnHit.AddListener(OnBatonHit);

    void OnDisable()
    {
        if (baton) baton.OnHit.RemoveListener(OnBatonHit);
    }

    void OnBatonHit(Collider struck, float power)
    {
        if (!struck.transform.IsChildOf(transform)) return;
        if (Current == State.Fixed)
        {
            if (fallsOnFirstHit) Fall();
            else Loosen();
        }
        else if (Current == State.Loose && secondHitKnocksOff && Time.time - looseAt >= secondHitDelay) Fall();
    }

    void Loosen()
    {
        Current = State.Loose;
        looseAt = Time.time;
        // Tips outwards around the bottom edge.
        Vector3 bottom = GetComponent<Collider>().bounds.min;
        Vector3 pivot = new Vector3(transform.position.x, bottom.y, transform.position.z);
        transform.RotateAround(pivot, transform.right, looseTilt);
        foreach (var part in grabParts) part.enabled = true;
    }

    void Fall()
    {
        TakeOff();
        body.isKinematic = false;
        body.linearVelocity = transform.forward * fallSpeed;
        body.angularVelocity = transform.right * fallSpeed;
    }

    void TakeOff()
    {
        Current = State.Off;
        foreach (var t in GetComponentsInChildren<Transform>()) t.gameObject.layer = offLayer;
    }

    void FixedUpdate()
    {
        if (!grabbable) return;
        bool held = grabbable.SelectingPointsCount > 0;
        if (held && Current == State.Loose) TakeOff();
        if (wasHeld && !held)
        {
            body.isKinematic = false;
            body.useGravity = true;
            // A flat sheet can balance on its edge, so it always gets a push.
            body.AddTorque(transform.right * fallSpeed, ForceMode.VelocityChange);
        }
        wasHeld = held;
    }
}
