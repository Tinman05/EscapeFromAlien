using System.Collections;
using UnityEngine;

/// Keycard on a desk. The player grips it to take it. Let go anywhere, it goes to its slot at the waist (WaistBelt).
/// Once scanned it is used up and gone until the next game.
public class Keycard : MonoBehaviour
{
    [Tooltip("มือเข้าใกล้การ์ดกี่เมตรจึงหยิบได้")]
    public float handRange = 0.2f;
    [Tooltip("ตำแหน่งการ์ดบนมือ")]
    public Vector3 carryPosition = new Vector3(0.06f, 0.02f, -0.06f);
    public Vector3 carryRotation = new Vector3(60f, 0f, 0f);
    [Tooltip("สแกนแล้วการ์ดหดหายไปในกี่วินาที")]
    public float vanishTime = 0.25f;

    /// The player has it, in a hand or at the waist.
    public bool IsCarried { get; private set; }
    /// The hand that holds it now, or null.
    public PlayerHand Holder { get; private set; }

    /// Scanned. It cannot be taken again.
    public bool IsUsed { get; private set; }
    /// Hangs in its slot, ready to be taken.
    public bool AtWaist => IsCarried && !Holder && !IsUsed;

    public bool IsNear(PlayerHand hand) => Vector3.Distance(hand.transform.position, transform.position) < handRange;

    public void PutInHand(PlayerHand hand)
    {
        Attach(hand.transform);
        Holder = hand;
        transform.SetLocalPositionAndRotation(carryPosition, Quaternion.Euler(carryRotation));
        hand.Vibrate(0.6f, 0.2f);
    }

    public void PutInSlot(Transform place)
    {
        Attach(place);
        Holder = null;
        transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    /// Shrinks away in the hand. The object stays, only hidden.
    public void UseUp()
    {
        if (IsUsed) return;
        IsUsed = true;
        Holder = null;
        StartCoroutine(Vanish());
    }

    IEnumerator Vanish()
    {
        Vector3 size = transform.localScale;
        for (float t = 0f; t < 1f;)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, vanishTime);
            transform.localScale = size * Mathf.Clamp01(1f - t);
            yield return null;
        }
        transform.localScale = size;
        gameObject.SetActive(false);
    }

    void Attach(Transform to)
    {
        IsCarried = true;
        transform.SetParent(to, false);
    }
}
