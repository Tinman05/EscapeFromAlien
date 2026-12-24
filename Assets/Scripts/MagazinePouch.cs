using UnityEngine;

/// The magazine slot at the left hip. The left hand takes a magazine for the gun in the right hand
/// and touches the gun with it. WaistBelt decides when the hand is at the slot.
public class MagazinePouch : MonoBehaviour
{
    public WeaponBelt guns;
    public PlayerHand leftHand;
    public GameRestart restart;
    public Transform eyes;

    [Header("แมกกาซีน")]
    [Tooltip("โมเดลแมกกาซีน (ชิ้นเดียว ใช้ซ้ำกับปืนทุกกระบอก)")]
    public Transform magazine;
    [Tooltip("ชิ้นที่เปลี่ยนสีตามปืน")]
    public Renderer tinted;
    public Vector3 handPosition = new Vector3(0f, 0.02f, 0.05f);
    public Vector3 handRotation = new Vector3(20f, 0f, 0f);
    [Tooltip("แมกกาซีนห่างจากตัวปืนไม่เกินกี่เมตรจึงใส่ (มากขึ้น = ง่ายขึ้น)")]
    public float touchRange = 0.07f;

    [Header("ตัวเลขแมกกาซีนที่เหลือ")]
    public TextMesh count;
    public float countHeight = 0.12f;

    static readonly int ColorId = Shader.PropertyToID("_BaseColor"), EmissionId = Shader.PropertyToID("_EmissionColor");
    MaterialPropertyBlock block;
    Vector3 homePosition;
    Quaternion homeRotation;
    Gun heldFor, shownFor;
    int shownCount = -1;
    Bounds gunBox;

    public bool Held => heldFor;

    /// The gun in the right hand, when there are magazines for it.
    Gun Usable
    {
        get
        {
            Gun gun = guns.Current;
            return gun && gun.gameObject.activeSelf && guns.useAmmoBoxes && gun.ammoSource == Gun.AmmoSource.AmmoBoxes && gun.Spare > 0 ? gun : null;
        }
    }

    public bool CanTake => !Held && Usable;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        homePosition = magazine.localPosition;
        homeRotation = magazine.localRotation;
        Show();
    }

    void OnEnable() => restart.Restarted += StartAgain;

    void OnDisable() => restart.Restarted -= StartAgain;

    void StartAgain()
    {
        PutBack();
        guns.Restock();
    }

    public void Take()
    {
        if (!CanTake) return;
        heldFor = Usable;
        gunBox = BoxOf(heldFor.transform);
        magazine.SetParent(leftHand.transform, false);
        magazine.SetLocalPositionAndRotation(handPosition, Quaternion.Euler(handRotation));
    }

    /// Back to the slot, nothing used.
    public void PutBack()
    {
        if (!Held) return;
        heldFor = null;
        magazine.SetParent(transform, false);
        magazine.SetLocalPositionAndRotation(homePosition, homeRotation);
    }

    /// Once per frame, from WaistBelt.
    public void Tick()
    {
        if (Held)
        {
            if (Usable != heldFor) PutBack();
            else if (Touches(heldFor) && heldFor.Reload())
            {
                leftHand.Vibrate(0.7f, 0.1f);
                guns.hand.Vibrate(0.7f, 0.1f);
                PutBack();
            }
        }
        Show();
    }

    bool Touches(Gun gun)
    {
        Vector3 at = gunBox.ClosestPoint(gun.transform.InverseTransformPoint(magazine.position));
        return Vector3.Distance(gun.transform.TransformPoint(at), magazine.position) < touchRange;
    }

    static Bounds BoxOf(Transform gun)
    {
        var box = new Bounds();
        bool first = true;
        foreach (var part in gun.GetComponentsInChildren<MeshFilter>())
        {
            if (!part.sharedMesh) continue;
            Bounds mesh = part.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mesh.center + Vector3.Scale(mesh.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                corner = gun.InverseTransformPoint(part.transform.TransformPoint(corner));
                if (first) box = new Bounds(corner, Vector3.zero);
                else box.Encapsulate(corner);
                first = false;
            }
        }
        return box;
    }

    void Show()
    {
        Gun gun = Usable;
        if (gun != shownFor)
        {
            shownFor = gun;
            if (gun)
            {
                block.SetColor(ColorId, gun.magazineColor);
                block.SetColor(EmissionId, gun.magazineColor * 0.35f);
                tinted.SetPropertyBlock(block);
                count.color = Color.Lerp(gun.magazineColor, Color.white, 0.5f);
            }
        }
        if (magazine.gameObject.activeSelf != (bool)gun) magazine.gameObject.SetActive(gun);
        int left = gun ? gun.Magazines : 0;
        if (left == shownCount) return;
        shownCount = left;
        count.text = left > 0 ? left.ToString() : "";
    }

    void LateUpdate()
    {
        // Upright and readable from above, whichever way the belt is turned.
        count.transform.position = transform.position + Vector3.up * countHeight;
        Vector3 away = count.transform.position - eyes.position;
        if (away.sqrMagnitude > 0.001f) count.transform.rotation = Quaternion.LookRotation(away, eyes.up);
    }
}
