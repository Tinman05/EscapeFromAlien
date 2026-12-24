using UnityEngine;
using MetaCharacter = Oculus.Interaction.Locomotion.CharacterController;

/// Boss room help: when the player on the ring is low on health, a heal box and an ammo box appear nearby.
public class LowHealthDrop : MonoBehaviour
{
    public PlayerHealth playerHealth;
    public BossHealth bossHealth;
    [Tooltip("ตัวละครของ Meta (Locomotor/PlayerController)")]
    public MetaCharacter character;
    public GameObject healBox;
    public GameObject ammoBox;
    [Tooltip("เลือดเท่านี้หรือต่ำกว่าจึงมีกล่องออกมา")]
    public float healthLimit = 50f;
    [Tooltip("รอกี่วินาทีก่อนกล่องคู่ถัดไป")]
    public float waitTime = 30f;
    [Tooltip("รัศมีกลางทางเดินวงแหวน (เมตรจากกลางห้อง)")]
    public float ringRadius = 29f;
    [Tooltip("ความสูงวงแหวนจากพื้นชั้นล่าง (เมตร)")]
    public float ringHeight = 7.98f;
    [Tooltip("กล่องออกห่างจากผู้เล่นตามแนววงแหวนกี่เมตร")]
    public float distance = 5f;

    Vector3 centre;
    float nextAt;

    void Awake()
    {
        centre = bossHealth.transform.position;
        Hide();
    }

    void OnEnable() => playerHealth.OnDied.AddListener(ResetDrop);

    void OnDisable() => playerHealth.OnDied.RemoveListener(ResetDrop);

    void ResetDrop()
    {
        Hide();
        nextAt = 0f;
    }

    void Hide()
    {
        healBox.SetActive(false);
        ammoBox.SetActive(false);
    }

    void Update()
    {
        if (playerHealth.IsDead || playerHealth.CurrentHealth > healthLimit) return;
        if (Time.time < nextAt || bossHealth.IsDead) return;
        Vector3 feet = character.Pose.position + Vector3.down * (character.Height * 0.5f);
        Vector3 offset = feet - centre;
        float height = offset.y - ringHeight;
        offset.y = 0f;
        if (Mathf.Abs(height) > 1.5f || offset.magnitude > ringRadius + 5f) return;

        float angle = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
        bool heal = PutNear(healBox, angle, 1f);
        bool ammo = PutNear(ammoBox, angle, -1f);
        if (heal || ammo) nextAt = Time.time + waitTime;
    }

    /// One box to each side of the player along the ring, moved on if that place is blocked.
    bool PutNear(GameObject box, float angle, float side)
    {
        for (float d = distance; d < distance + 6f; d += 1f)
        {
            float a = angle + side * d / ringRadius * Mathf.Rad2Deg;
            Vector3 spot = centre + Quaternion.Euler(0f, a, 0f) * Vector3.forward * ringRadius + Vector3.up * ringHeight;
            if (!Physics.Raycast(spot + Vector3.up, Vector3.down, out RaycastHit floor, 1.5f, PropSurfaces.WeaponMask, QueryTriggerInteraction.Ignore)) continue;
            Vector3 above = floor.point + Vector3.up * 0.7f;
            if (Physics.CheckCapsule(above, above + Vector3.up * 0.7f, 0.4f, PropSurfaces.WeaponMask, QueryTriggerInteraction.Ignore)) continue;
            box.transform.SetPositionAndRotation(floor.point, Quaternion.Euler(0f, a, 0f));
            box.SetActive(true);
            return true;
        }
        return false;
    }
}
