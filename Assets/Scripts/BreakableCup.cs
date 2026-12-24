using Oculus.Interaction;
using UnityEngine;

/// A thrown cup breaks on walls, floors and enemies, and hurts an enemy.
/// It comes back where it stood when the player starts the lab level again.
[RequireComponent(typeof(Rigidbody), typeof(Grabbable))]
public class BreakableCup : MonoBehaviour
{
    public GameRestart restart;
    [Tooltip("ดาเมจต่อศัตรูที่โดนแก้ว (ปืนตะปูนัดละ 5)")]
    public float damage = 30f;
    [Tooltip("แตกเมื่อกระทบกำแพงหรือศัตรูเร็วกว่านี้ (เมตร/วินาที)")]
    public float breakSpeed = 2.5f;
    [Tooltip("แตกเมื่อกระแทกพื้นหรือโต๊ะเร็วกว่านี้ (ปล่อยจากมือที่สูง 1.5 ม. ตกราว 5.4)")]
    public float floorBreakSpeed = 6.5f;

    [Header("เศษแก้ว")]
    public int pieces = 8;
    public float pieceSize = 0.035f;
    public float pieceTime = 1.5f;

    Rigidbody body;
    Grabbable grabbable;
    Vector3 homePosition, velocity;
    Quaternion homeRotation;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        grabbable = GetComponent<Grabbable>();
        restart.BackAtStart += Return;
    }

    void OnDestroy() => restart.BackAtStart -= Return;

    void FixedUpdate()
    {
        // Speed before the hit. A cup that lies still does not break when something runs into it.
        velocity = body.isKinematic ? Vector3.zero : body.linearVelocity;
        if (body.isKinematic && grabbable.SelectingPointsCount == 0)
        {
            homePosition = transform.position;
            homeRotation = transform.rotation;
        }
    }

    void OnCollisionEnter(Collision hit)
    {
        if (body.isKinematic || !gameObject.activeSelf) return;
        if (hit.collider.GetComponentInParent<OVRCameraRig>() || hit.collider.GetComponentInParent<Pickup>()) return;
        ContactPoint contact = hit.GetContact(0);
        var enemy = hit.collider.GetComponentInParent<IDamageable>();
        bool floor = enemy == null && contact.normal.y > 0.6f;
        float speed = velocity.magnitude;
        if (speed < (floor ? floorBreakSpeed : breakSpeed)) return;
        if (enemy != null) enemy.TakeDamage(damage);
        Break(contact.normal);
    }

    /// Falls to pieces that fly this way.
    public void Break(Vector3 away)
    {
        Scatter(away);
        gameObject.SetActive(false);
    }

    void Return()
    {
        if (gameObject.activeSelf) return;
        body.isKinematic = true;
        transform.SetPositionAndRotation(homePosition, homeRotation);
        gameObject.SetActive(true);
    }

    void Scatter(Vector3 away)
    {
        var material = GetComponentInChildren<Renderer>().sharedMaterial;
        for (int i = 0; i < pieces; i++)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = "CupPiece";
            piece.AddComponent<CupPiece>();
            // Same layer as the cup: never in the player's way.
            piece.layer = gameObject.layer;
            piece.transform.SetPositionAndRotation(transform.position + away * 0.04f + Random.insideUnitSphere * 0.04f, Random.rotation);
            piece.transform.localScale = new Vector3(Random.Range(0.6f, 1.3f), 0.25f, Random.Range(0.5f, 1f)) * pieceSize;
            piece.GetComponent<Renderer>().sharedMaterial = material;
            var pieceBody = piece.AddComponent<Rigidbody>();
            pieceBody.mass = 0.02f;
            pieceBody.linearVelocity = away * Random.Range(0.5f, 1.5f) + Random.insideUnitSphere * 1.5f;
            pieceBody.angularVelocity = Random.insideUnitSphere * 15f;
            Destroy(piece, pieceTime * Random.Range(0.7f, 1f));
        }
    }
}

/// Marks the pieces, so shots go through them.
public class CupPiece : MonoBehaviour { }
