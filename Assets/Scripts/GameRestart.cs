using System.Collections;
using Oculus.Interaction.Locomotion;
using UnityEngine;

/// After the player dies: fade to black, put the player and the boss back, fade in.
public class GameRestart : MonoBehaviour
{
    public PlayerHealth playerHealth;
    public ScreenOverlay overlay;
    public BossPounce boss;
    [Tooltip("ตัวเดินของ Meta (Locomotor/PlayerController)")]
    public FirstPersonLocomotor locomotor;
    [Tooltip("จุดเริ่มใหม่เมื่อตายในห้องบอส (ย้ายได้ ลูกศรสีน้ำเงินคือทิศที่หัน)")]
    public Transform arenaRespawn;
    [Tooltip("จุดเริ่มใหม่เมื่อตายที่อื่น")]
    public Transform startRespawn;
    [Tooltip("ตายห่างจากกลางห้องบอสไม่เกินกี่เมตรจึงเริ่มใหม่ในห้องบอส")]
    public float arenaRadius = 36f;
    [Tooltip("และต้องอยู่ต่ำกว่าความสูงนี้จากพื้นชั้นล่าง (เมตร)")]
    public float arenaHeight = 13f;
    [Tooltip("จอมืดลงในกี่วินาที")]
    public float fadeOutTime = 0.5f;
    [Tooltip("ค้างจอมืดกี่วินาที")]
    public float blackTime = 0.5f;
    [Tooltip("จอสว่างขึ้นในกี่วินาที")]
    public float fadeInTime = 0.6f;

    public bool IsRestarting { get; private set; }
    /// Raised while the screen is black, when the player goes back to the start of the lab level.
    public event System.Action BackAtStart;
    /// Raised while the screen is black, wherever the player goes back to.
    public event System.Action Restarted;

    Vector3 arenaCentre;

    void Awake() => arenaCentre = boss.transform.position;

    void OnEnable() => playerHealth.OnDied.AddListener(Restart);

    void OnDisable() => playerHealth.OnDied.RemoveListener(Restart);

    public void Restart()
    {
        if (!IsRestarting) StartCoroutine(RestartRoutine());
    }

    IEnumerator RestartRoutine()
    {
        IsRestarting = true;
        Transform respawn = PlayerInArena ? arenaRespawn : startRespawn;
        locomotor.DisableMovement();
        yield return FadeTo(1f, fadeOutTime);

        locomotor.HandleLocomotionEvent(new LocomotionEvent(0, new Pose(respawn.position, respawn.rotation),
            LocomotionEvent.TranslationType.Absolute, LocomotionEvent.RotationType.Absolute));
        boss.ResetBoss();
        if (respawn == startRespawn) BackAtStart?.Invoke();
        Restarted?.Invoke();
        overlay.Clear();
        yield return new WaitForSeconds(blackTime);

        locomotor.EnableMovement();
        playerHealth.Restore();
        yield return FadeTo(0f, fadeInTime);
        IsRestarting = false;
        // Hit again while the view was still coming back.
        if (playerHealth.IsDead) Restart();
    }

    /// On the floor of the boss room or on its ring.
    public bool PlayerInArena => InArena(locomotor.transform.position);

    bool InArena(Vector3 position)
    {
        Vector3 offset = position - arenaCentre;
        float height = offset.y;
        offset.y = 0f;
        return offset.magnitude < arenaRadius && height < arenaHeight;
    }

    IEnumerator FadeTo(float target, float time)
    {
        while (!Mathf.Approximately(overlay.Fade, target))
        {
            overlay.Fade = Mathf.MoveTowards(overlay.Fade, target, Time.deltaTime / Mathf.Max(0.01f, time));
            yield return null;
        }
    }
}
