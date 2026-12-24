using System.Collections;
using Oculus.Interaction.Locomotion;
using UnityEngine;
using MetaCharacter = Oculus.Interaction.Locomotion.CharacterController;

/// The two warp gates. Pressing the laptop next to either one opens both for the rest of the game.
/// Walking up the stairs and into one comes out of the other.
/// The gate model has no colliders, so the stairs, platform and side walls are built here when the game starts.
[DefaultExecutionOrder(-60)]
public class WarpGates : MonoBehaviour
{
    [System.Serializable]
    public class Gate
    {
        [Tooltip("โมเดลประตู (ลูกศรน้ำเงินชี้ออกมาทางบันได)")]
        public Transform model;
        [Tooltip("โน้ตบุ๊กที่กดเพื่อเปิด")]
        public Renderer laptop;
        [System.NonSerialized] public Transform frame;
        [System.NonSerialized] public MeshRenderer surface;
        [System.NonSerialized] public Light light;
    }

    public Gate[] gates = new Gate[2];
    public Material surfaceMaterial;
    public PlayerHand[] hands;

    [Header("การเปิด")]
    [Tooltip("แตะโน้ตบุ๊กใกล้กว่านี้ = เปิด (เมตร)")]
    public float touchDistance = 0.06f;
    [Tooltip("กดปุ่มกำหรือปุ่มยิงใกล้กว่านี้ = เปิด (เมตร)")]
    public float pressDistance = 0.25f;
    [Tooltip("ประตูค่อยๆ เปิดในกี่วินาที")]
    public float openTime = 1.2f;

    [Header("แสง")]
    public Color lightColor = new Color(0.25f, 0.6f, 1f);
    public float lightStrength = 3f;

    [Header("การวาร์ป")]
    [Tooltip("จอเป็นสีฟ้าเข้าและออก อย่างละกี่วินาที")]
    public float fadeTime = 0.2f;
    public Color fadeColor = new Color(0.35f, 0.65f, 1f);

    [Header("ผู้เล่น")]
    public FirstPersonLocomotor locomotor;
    public MetaCharacter character;
    public ScreenOverlay overlay;
    public GameRestart restart;
    public AlienPaths paths;

    public bool IsOpen { get; private set; }
    public bool IsWarping { get; private set; }

    // Measured on the model at the size it was made for (0.85), in metres in front of its middle and above the floor.
    const float ModelSize = 0.85f, StairsStart = 2.75f, StairsEnd = 1.65f, Top = 0.78f, HalfWidth = 0.68f, RingHalf = 1.95f, RingFront = 0.7f;
    const float RingMiddle = 2.2f, RingRadius = 1.74f, Enter = 0.45f, ArriveAt = 1.05f, StepAway = 1.5f, WallHeight = 3.8f;

    static readonly int OpenId = Shader.PropertyToID("_Open");
    MaterialPropertyBlock block;
    float open;
    // The gate the player just came out of. It takes them again only after they stepped away.
    Gate cameFrom;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        foreach (var gate in gates) Build(gate);
    }

    void Build(Gate gate)
    {
        gate.frame = new GameObject(gate.model.name + "_Solid").transform;
        gate.frame.SetParent(transform, false);
        Vector3 forward = Vector3.ProjectOnPlane(gate.model.forward, Vector3.up);
        gate.frame.SetPositionAndRotation(new Vector3(gate.model.position.x, paths.transform.position.y, gate.model.position.z), Quaternion.LookRotation(forward));
        gate.frame.localScale = Vector3.one * (gate.model.lossyScale.x / ModelSize);

        // One smooth slope over the steps, so the view does not shake.
        float run = StairsStart - StairsEnd, length = Mathf.Sqrt(run * run + Top * Top), angle = Mathf.Atan2(Top, run) * Mathf.Rad2Deg;
        const float thick = 0.2f;
        var slope = Box(gate, "Stairs", Vector3.zero, new Vector3(HalfWidth * 2f, thick, length), false);
        slope.localRotation = Quaternion.Euler(angle, 0f, 0f);
        slope.localPosition = new Vector3(0f, Top * 0.5f, StairsEnd + run * 0.5f) - slope.localRotation * Vector3.up * (thick * 0.5f);
        Box(gate, "Platform", new Vector3(0f, Top * 0.5f, (StairsEnd - 0.6f) * 0.5f), new Vector3(HalfWidth * 2f, Top, StairsEnd + 0.6f), false);
        // Solid sides, too high to jump over. The end just behind the surface also stops thrown things, so none is lost behind the gate.
        foreach (int side in new[] { -1, 1 })
        {
            Box(gate, "Side", new Vector3(side * (HalfWidth + 0.05f), WallHeight * 0.5f, (StairsStart - 0.6f) * 0.5f), new Vector3(0.1f, WallHeight, StairsStart + 0.6f), true);
            Box(gate, "Ring", new Vector3(side * (HalfWidth + RingHalf) * 0.5f, WallHeight * 0.5f, (RingFront - 0.9f) * 0.5f), new Vector3(RingHalf - HalfWidth, WallHeight, RingFront + 0.9f), true);
        }
        Box(gate, "End", new Vector3(0f, WallHeight * 0.5f, -0.35f), new Vector3(HalfWidth * 2f, WallHeight, 0.5f), false);

        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(quad.GetComponent<Collider>());
        quad.name = "Surface";
        quad.transform.SetParent(gate.frame, false);
        quad.transform.localPosition = new Vector3(0f, RingMiddle, 0f);
        quad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        quad.transform.localScale = Vector3.one * (RingRadius * 2f);
        gate.surface = quad.GetComponent<MeshRenderer>();
        gate.surface.sharedMaterial = surfaceMaterial;
        gate.surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        gate.surface.receiveShadows = false;
        gate.surface.enabled = false;

        gate.light = new GameObject("Glow").AddComponent<Light>();
        gate.light.transform.SetParent(gate.frame, false);
        gate.light.transform.localPosition = new Vector3(0f, RingMiddle, 1.2f);
        gate.light.type = LightType.Point;
        gate.light.range = 7f;
        gate.light.shadows = LightShadows.None;
        gate.light.enabled = false;
    }

    /// Only the player feels these. Things that are thrown land on the stairs but fly through the walls, like shots do.
    Transform Box(Gate gate, string part, Vector3 middle, Vector3 size, bool wall)
    {
        var made = new GameObject(part) { layer = PropSurfaces.SolidLayer };
        made.transform.SetParent(gate.frame, false);
        made.transform.localPosition = middle;
        var box = made.AddComponent<BoxCollider>();
        box.size = size;
        if (wall) box.excludeLayers = ~0;
        return made.transform;
    }

    void Start() => character.LayerMask |= 1 << PropSurfaces.SolidLayer;

    void Update()
    {
        if (!IsOpen) LookForPress();
        else if (open < 1f) open = Mathf.MoveTowards(open, 1f, Time.deltaTime / Mathf.Max(0.01f, openTime));
        if (!IsOpen) return;
        Show();
        if (IsWarping || restart.IsRestarting || restart.playerHealth.IsDead) return;
        for (int i = 0; i < gates.Length; i++)
        {
            Vector3 at = gates[i].frame.InverseTransformPoint(Feet());
            bool near = Mathf.Abs(at.x) < HalfWidth + 0.1f && at.y > Top - 0.35f && at.y < Top + 1.5f;
            if (cameFrom == gates[i])
            {
                if (!near || at.z > StepAway) cameFrom = null;
            }
            else if (near && at.z < Enter && open >= 1f) StartCoroutine(Warp(gates[i], gates[1 - i]));
        }
    }

    void LookForPress()
    {
        foreach (var hand in hands)
        {
            bool pressed = OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, hand.controller) > 0.5f || OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, hand.controller) > 0.5f;
            if (Press(hand, pressed)) return;
        }
    }

    /// A hand at a laptop. Public so it can be driven without a controller.
    public bool Press(PlayerHand hand, bool button)
    {
        if (IsOpen) return false;
        foreach (var gate in gates)
        {
            Vector3 place = hand.transform.position;
            float away = Vector3.Distance(place, gate.laptop.bounds.ClosestPoint(place));
            if (away > (button ? pressDistance : touchDistance)) continue;
            IsOpen = true;
            hand.Vibrate(0.7f, 0.25f);
            return true;
        }
        return false;
    }

    void Show()
    {
        block.SetFloat(OpenId, Mathf.SmoothStep(0f, 1f, open));
        foreach (var gate in gates)
        {
            gate.surface.enabled = true;
            gate.surface.SetPropertyBlock(block);
            // The other gate is a room away, no need to light that one too.
            bool near = (gate.frame.position - Feet()).sqrMagnitude < 25f * 25f;
            gate.light.enabled = near;
            gate.light.color = lightColor;
            gate.light.intensity = lightStrength * open * (0.92f + 0.08f * Mathf.Sin(Time.time * 1.3f));
        }
    }

    IEnumerator Warp(Gate from, Gate to)
    {
        IsWarping = true;
        overlay.FadeColor = fadeColor;
        yield return FadeTo(1f);
        if (!restart.IsRestarting && !restart.playerHealth.IsDead)
        {
            cameFrom = to;
            Vector3 at = to.frame.TransformPoint(new Vector3(0f, Top + 0.02f, ArriveAt));
            // Walking into one gate becomes walking out of the other, whichever way they stand.
            Quaternion turn = to.frame.rotation * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Inverse(from.frame.rotation);
            locomotor.HandleLocomotionEvent(new LocomotionEvent(0, new Pose(at, turn), LocomotionEvent.TranslationType.Absolute, LocomotionEvent.RotationType.Relative));
            foreach (var hand in hands) hand.Vibrate(0.3f, 0.15f);
            yield return null;
            yield return FadeTo(0f);
        }
        // Died in that moment: the restart has the screen now, and it fades to black.
        overlay.FadeColor = Color.black;
        IsWarping = false;
    }

    IEnumerator FadeTo(float target)
    {
        while (!restart.IsRestarting && !Mathf.Approximately(overlay.Fade, target))
        {
            overlay.Fade = Mathf.MoveTowards(overlay.Fade, target, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
            yield return null;
        }
    }

    Vector3 Feet() => character.Pose.position + Vector3.down * (character.Height * 0.5f + character.SkinWidth);
}
