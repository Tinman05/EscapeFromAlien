using UnityEngine;
using UnityEngine.Events;
using MetaCharacter = Oculus.Interaction.Locomotion.CharacterController;

/// Something the player collects by walking into it or touching it with a hand.
public abstract class Pickup : MonoBehaviour
{
    [Tooltip("ตัวผู้เล่นเข้าใกล้กี่เมตรจึงเก็บได้")]
    public float bodyRange = 0.6f;
    [Tooltip("มือเข้าใกล้กี่เมตรจึงเก็บได้")]
    public float handRange = 0.3f;
    [Tooltip("เรียกตอนเก็บได้")]
    public UnityEvent OnCollected = new UnityEvent();

    static MetaCharacter character;
    static OVRCameraRig rig;

    /// Gives the reward. Returns false when the player cannot use it now, so it stays.
    protected abstract bool Collect();

    void Update()
    {
        if (!PlayerInRange() || !Collect()) return;
        OnCollected.Invoke();
        gameObject.SetActive(false);
    }

    bool PlayerInRange()
    {
        if (!character) character = FindFirstObjectByType<MetaCharacter>();
        if (!rig) rig = FindFirstObjectByType<OVRCameraRig>();
        Vector3 spot = transform.position;
        if (character)
        {
            Vector3 middle = character.Pose.position;
            float half = character.Height * 0.5f;
            Vector3 nearest = new Vector3(middle.x, Mathf.Clamp(spot.y, middle.y - half, middle.y + half), middle.z);
            if (Vector3.Distance(nearest, spot) < bodyRange) return true;
        }
        return rig && (Vector3.Distance(rig.leftHandAnchor.position, spot) < handRange
            || Vector3.Distance(rig.rightHandAnchor.position, spot) < handRange);
    }
}
