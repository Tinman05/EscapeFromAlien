using System.Collections.Generic;
using UnityEngine;

/// Every sound in the game. It only listens: it watches the guns, the aliens and the boss, and changes nothing about them.
/// Any clip can be swapped in the Inspector. With more than one clip in a slot, one is picked at random.
[DefaultExecutionOrder(200)]
public class GameAudio : MonoBehaviour
{
    [System.Serializable]
    public class GunSound
    {
        public Gun gun;
        public AudioClip[] shot;
        [Range(0f, 1f)] public float volume = 0.8f;
    }

    [Header("ความดัง")]
    [Range(0f, 1f)] public float master = 1f;
    [Range(0f, 1f)] public float guns = 0.7f;
    [Range(0f, 1f)] public float enemies = 0.8f;
    [Range(0f, 1f)] public float bossVolume = 0.9f;
    [Tooltip("เสียงสูงต่ำต่างกันได้เท่าไร (0.06 = 6%)")]
    [Range(0f, 0.3f)] public float pitchChange = 0.06f;

    [Header("ปืน")]
    public GunSound[] gunSounds;
    public AudioClip[] empty, reload, refilled;

    [Header("เอเลี่ยน")]
    public AudioClip[] growl;
    public AudioClip[] notice, bite, hurt, death;
    [Tooltip("ได้ยินเอเลี่ยนไกลสุดกี่เมตร")]
    public float enemyDistance = 24f;
    [Tooltip("คำรามทุกกี่วินาที (สุ่มระหว่างสองค่า)")]
    public float growlMin = 4f, growlMax = 9f;
    [Tooltip("เสียงเอเลี่ยนพร้อมกันได้มากสุด")]
    public int enemyVoices = 7;

    [Header("บอส")]
    public AudioClip[] bossRoar;
    public AudioClip[] bossCharge, bossBeam, bossHurt, bossPounce, bossDeath;
    public float bossDistance = 110f;

    [Header("ในฉาก")]
    public WeaponBelt belt;
    public BossHealth boss;
    public BossBeamAttack beam;
    public BossPounce pounce;

    class Voice
    {
        public AudioSource source;
        public Transform follow;
        public float volume;
    }

    class Seen
    {
        public Alien.State state;
        public float health, nextGrowl;
    }

    Voice[] gunVoices, enemyPool, bossPool;
    Voice beamVoice;
    int nextGun;
    readonly Dictionary<Alien, Seen> known = new Dictionary<Alien, Seen>();
    readonly List<Alien> gone = new List<Alien>();
    float nextNotice, nextHurt, nextBossHurt, nextRoar;
    BossBeamAttack.State beamState;
    BossPounce.State pounceState;
    Gun lastGun;
    int lastSpare;
    bool wasRefilling, triggerWasDown;
    AudioListener ears;

    void Awake()
    {
        gunVoices = Make("Gun", 6, 3f, 60f);
        enemyPool = Make("Alien", Mathf.Max(1, enemyVoices), 1.5f, enemyDistance);
        bossPool = Make("Boss", 4, 14f, bossDistance);
        nextRoar = float.PositiveInfinity;
    }

    Voice[] Make(string part, int count, float near, float far)
    {
        var made = new Voice[count];
        for (int i = 0; i < count; i++)
        {
            var source = new GameObject(part + "Voice").AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = near;
            source.maxDistance = far;
            made[i] = new Voice { source = source };
        }
        return made;
    }

    void OnEnable()
    {
        Gun.Fired += OnShot;
        boss.OnDamaged.AddListener(OnBossHurt);
        boss.OnDied.AddListener(OnBossDied);
    }

    void OnDisable()
    {
        Gun.Fired -= OnShot;
        boss.OnDamaged.RemoveListener(OnBossHurt);
        boss.OnDied.RemoveListener(OnBossDied);
    }

    void Update()
    {
        if (!ears) ears = FindFirstObjectByType<AudioListener>();
        WatchGun();
        WatchAliens();
        WatchBoss();
        foreach (var voice in gunVoices) Follow(voice);
        foreach (var voice in enemyPool) Follow(voice);
        foreach (var voice in bossPool) Follow(voice);
    }

    static void Follow(Voice voice)
    {
        if (voice.source.isPlaying && voice.follow) voice.source.transform.position = voice.follow.position;
    }

    void Play(Voice voice, AudioClip[] clips, Transform at, float volume, float pitch, float spread)
    {
        if (clips == null || clips.Length == 0) return;
        var clip = clips[Random.Range(0, clips.Length)];
        if (!clip) return;
        voice.follow = at;
        voice.source.transform.position = at.position;
        voice.source.clip = clip;
        voice.volume = volume;
        voice.source.volume = volume * master;
        voice.source.pitch = pitch * Random.Range(1f - spread, 1f + spread);
        voice.source.Play();
    }

    // ---- guns

    void PlayGun(AudioClip[] clips, Transform at, float volume)
    {
        Play(gunVoices[nextGun], clips, at, volume * guns, 1f, pitchChange);
        nextGun = (nextGun + 1) % gunVoices.Length;
    }

    void OnShot()
    {
        var gun = belt.Current;
        if (!gun) return;
        foreach (var sound in gunSounds)
            if (sound.gun == gun) PlayGun(sound.shot, gun.muzzle, sound.volume);
    }

    void WatchGun()
    {
        var gun = belt.Current;
        bool down = OVRInput.Get(OVRInput.RawAxis1D.RIndexTrigger) > 0.5f, pressed = down && !triggerWasDown;
        triggerWasDown = down;
        if (gun && gun == lastGun && gun.gameObject.activeInHierarchy)
        {
            if (wasRefilling && !gun.IsRefilling) PlayGun(refilled, gun.transform, 0.5f);
            else if (gun.Spare < lastSpare) PlayGun(reload, gun.transform, 0.7f);
            else if (pressed && gun.Ammo <= 0) PlayGun(empty, gun.transform, 0.5f);
        }
        lastGun = gun;
        if (!gun) return;
        lastSpare = gun.Spare;
        wasRefilling = gun.IsRefilling;
    }

    // ---- aliens

    void WatchAliens()
    {
        foreach (var alien in Alien.All)
        {
            if (!known.TryGetValue(alien, out var seen))
            {
                known.Add(alien, new Seen { state = alien.Current, health = alien.Health, nextGrowl = Time.time + Random.Range(0.5f, growlMax) });
                continue;
            }
            // The small ones in the vent sound higher.
            float pitch = alien.size > 1.2f ? 1f : 1.25f;
            if (alien.Current != seen.state)
            {
                if (alien.IsDead) PlayEnemy(death, alien, 1f, pitch, true);
                else if (alien.Current == Alien.State.Biting) PlayEnemy(bite, alien, 0.9f, pitch, true);
                else if (seen.state == Alien.State.Waiting && Time.time >= nextNotice)
                {
                    PlayEnemy(notice, alien, 0.9f, pitch, true);
                    nextNotice = Time.time + 0.6f;
                    seen.nextGrowl = Time.time + Random.Range(growlMin, growlMax);
                }
            }
            else if (alien.Health < seen.health && Time.time >= nextHurt)
            {
                PlayEnemy(hurt, alien, 0.8f, pitch, false);
                nextHurt = Time.time + 0.12f;
            }
            else if (Time.time >= seen.nextGrowl && !alien.IsDead)
            {
                PlayEnemy(growl, alien, 0.75f, pitch, false);
                seen.nextGrowl = Time.time + Random.Range(growlMin, growlMax);
            }
            seen.state = alien.Current;
            seen.health = alien.Health;
        }
        foreach (var alien in known.Keys) if (!alien) gone.Add(alien);
        foreach (var alien in gone) known.Remove(alien);
        gone.Clear();
    }

    void PlayEnemy(AudioClip[] clips, Alien alien, float volume, float pitch, bool important)
    {
        if (ears && (ears.transform.position - alien.transform.position).sqrMagnitude > enemyDistance * enemyDistance) return;
        Voice free = null;
        foreach (var voice in enemyPool)
            if (!voice.source.isPlaying) { free = voice; break; }
        if (free == null)
        {
            if (!important) return;
            // The one that has played longest gives way.
            free = enemyPool[0];
            foreach (var voice in enemyPool) if (voice.source.time > free.source.time) free = voice;
        }
        Play(free, clips, alien.transform, volume * enemies, pitch, pitchChange * 1.5f);
    }

    // ---- boss

    Voice PlayBoss(AudioClip[] clips, float volume, float pitch, float spread)
    {
        Voice free = null;
        foreach (var voice in bossPool)
            if (!voice.source.isPlaying) { free = voice; break; }
        if (free == null)
        {
            free = bossPool[0];
            foreach (var voice in bossPool) if (voice != beamVoice && voice.source.time > free.source.time) free = voice;
        }
        Play(free, clips, beam.beamOrigin, volume * bossVolume, pitch, spread);
        return free;
    }

    void WatchBoss()
    {
        if (boss.IsDead) return;
        var now = beam.Current;
        if (now != beamState)
        {
            StopBeam();
            if (now == BossBeamAttack.State.Warn) beamVoice = PlayTimed(bossCharge, 0.85f, beam.warnTime);
            else if (now == BossBeamAttack.State.Fire) beamVoice = PlayTimed(bossBeam, 0.9f, beam.fireTime);
            else if (beamState == BossBeamAttack.State.Idle)
            {
                PlayBoss(bossRoar, 1f, 1f, pitchChange);
                nextRoar = Time.time + Random.Range(9f, 16f);
            }
            if (now == BossBeamAttack.State.Idle) nextRoar = float.PositiveInfinity;
            beamState = now;
        }
        // Between attacks only, so it never covers the charge.
        if (now == BossBeamAttack.State.Rest && Time.time >= nextRoar)
        {
            PlayBoss(bossRoar, 0.8f, 1f, pitchChange);
            nextRoar = Time.time + Random.Range(9f, 16f);
        }
        if (pounce.Current == pounceState) return;
        pounceState = pounce.Current;
        if (pounceState == BossPounce.State.Turning) PlayBoss(bossRoar, 1f, 1.1f, 0f);
        else if (pounceState == BossPounce.State.Leaping) PlayBoss(bossPounce, 1f, 1f, 0f);
    }

    /// As long as the attack it belongs to, so the rising charge ends when the beam starts.
    Voice PlayTimed(AudioClip[] clips, float volume, float seconds)
    {
        if (clips == null || clips.Length == 0 || !clips[0]) return null;
        return PlayBoss(clips, volume, clips[0].length / Mathf.Max(0.1f, seconds), 0f);
    }

    void StopBeam()
    {
        if (beamVoice != null) beamVoice.source.Stop();
        beamVoice = null;
    }

    void OnBossHurt()
    {
        if (boss.IsDead || Time.time < nextBossHurt) return;
        nextBossHurt = Time.time + 0.35f;
        PlayBoss(bossHurt, 0.6f, 1f, pitchChange);
    }

    void OnBossDied()
    {
        foreach (var voice in bossPool) voice.source.Stop();
        beamVoice = null;
        // The boss sinks away and is switched off, the sound stays where it was.
        PlayBoss(bossDeath, 1f, 1f, 0f);
    }
}
