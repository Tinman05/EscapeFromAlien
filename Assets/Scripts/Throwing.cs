using UnityEngine;
using UnityEngine.AI;

/// Trigger as an on/off button that notices letting go early, before the finger has left it completely.
public struct TriggerPull
{
    const float Press = 0.55f, Release = 0.35f, LetGo = 0.3f, PullAgain = 0.2f;
    bool down;
    float edge;

    public bool Read(float pull)
    {
        if (down)
        {
            edge = Mathf.Max(edge, pull);
            if (pull < Release || pull < edge - LetGo)
            {
                down = false;
                edge = pull;
            }
        }
        else
        {
            edge = Mathf.Min(edge, pull);
            if (pull > Press && pull > edge + PullAgain)
            {
                down = true;
                edge = pull;
            }
        }
        return down;
    }
}

/// Bends a throw a little towards the enemy it was meant for.
public static class ThrowAim
{
    /// velocity: the throw as the hand made it. angle: how far off it may be. gravity: pull while it flies, 1 = normal.
    public static Vector3 Help(Vector3 from, Vector3 velocity, float angle, float distance, float gravity)
    {
        float speed = velocity.magnitude;
        if (angle <= 0f || speed < 0.1f) return velocity;
        Vector3 best = velocity;
        float bestOff = angle;
        foreach (var alien in Alien.All)
            if (!alien.IsDead) Consider(alien, alien.GetComponent<NavMeshAgent>(), from, velocity, distance, gravity, ref best, ref bestOff);
        var boss = Object.FindFirstObjectByType<BossHealth>();
        if (boss && !boss.IsDead) Consider(boss, null, from, velocity, distance, gravity, ref best, ref bestOff);
        // Full help when nearly right, less the further off it is.
        float help = Mathf.InverseLerp(angle, angle * 0.75f, bestOff);
        return Vector3.Slerp(velocity, best, help).normalized * speed;
    }

    static void Consider(Component enemy, NavMeshAgent agent, Vector3 from, Vector3 velocity, float distance, float gravity, ref Vector3 best, ref float bestOff)
    {
        var body = enemy.GetComponentInChildren<Collider>();
        if (!body || !body.enabled) return;
        Vector3 at = body.bounds.center;
        if ((at - from).sqrMagnitude > distance * distance) return;
        // Sideways is what the player aims with. Up and down is hard to judge, so it counts for less.
        Vector3 to = at - from;
        float side = Vector2.Angle(new Vector2(velocity.x, velocity.z), new Vector2(to.x, to.z));
        float height = Mathf.Abs(Vector3.Angle(velocity, Vector3.up) - Vector3.Angle(to, Vector3.up));
        float off = Mathf.Max(side, height * 0.4f);
        if (off >= bestOff) return;
        if (Physics.Linecast(from, at, out RaycastHit wall, 1, QueryTriggerInteraction.Ignore) && !wall.transform.IsChildOf(enemy.transform)) return;
        float speed = velocity.magnitude;
        if (agent && agent.enabled) at += agent.velocity * ((at - from).magnitude / speed);
        float time = (at - from).magnitude / speed;
        // Too slow to get there at all.
        if (time > 1.5f) return;
        bestOff = off;
        best = ((at - from) / time - Physics.gravity * (gravity * 0.5f * time)).normalized * speed;
    }
}

/// The same feel for everything that is thrown.
public static class ThrowFeel
{
    /// hand: how the hand moved. look: where the player looks. Below gentle it is only let go.
    public static Vector3 Boost(Vector3 hand, Vector3 look, float strength, float gentle, float top)
    {
        float speed = hand.magnitude;
        if (speed <= gentle) return hand;
        // A flick already flies about 5 metres, a full swing 10 and more.
        float full = Mathf.Min(top, (5f + 1.8f * speed) * strength);
        float real = Mathf.InverseLerp(gentle, gentle + 0.4f, speed);
        return Vector3.Slerp(hand / speed, Aim(hand / speed, look, 0.35f), real) * Mathf.Lerp(speed, Mathf.Max(speed, full), real);
    }

    /// The hand decides, but where the player looks is mixed in. Mostly up and down: an arm that swings over the
    /// shoulder already points at the floor when the fingers open, though the throw was meant to go ahead.
    public static Vector3 Aim(Vector3 direction, Vector3 look, float share)
    {
        Vector3 flat = new Vector3(direction.x, 0f, direction.z), ahead = new Vector3(look.x, 0f, look.z);
        // Thrown to the side or back over the shoulder on purpose, or straight up or down.
        if (flat.sqrMagnitude < 0.03f || ahead.sqrMagnitude < 0.0001f || Vector3.Angle(flat, ahead) > 100f) return direction;
        float side = Mathf.InverseLerp(100f, 60f, Vector3.Angle(flat, ahead));
        Vector3 heading = Vector3.Slerp(flat.normalized, ahead.normalized, share * side);
        float up = Mathf.Asin(Mathf.Clamp(direction.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        float wanted = Mathf.Asin(Mathf.Clamp(look.normalized.y, -1f, 1f)) * Mathf.Rad2Deg + 13f;
        up = Mathf.Lerp(up, wanted, up < wanted ? 0.9f : share) * Mathf.Deg2Rad;
        return heading * Mathf.Cos(up) + Vector3.up * Mathf.Sin(up);
    }
}
