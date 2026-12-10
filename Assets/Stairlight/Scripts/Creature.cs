using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// The thing from below. No body in the prototype: a hidden floor value that grows while
    /// every lamp is off, and a 3D sound source that always tells the truth about where it is.
    /// Rule that never breaks: while any light is on, it does not move.
    /// It starts asleep in the basement and wakes at the first light, the first noise, or after WakeSeconds: a player
    /// still looking for the first button is not caught before the game has started for them.
    /// Later levels: noises make it hurry, a doorbell turns it back a floor, a hidden player keeps it two
    /// floors off, a latched gate holds it while it breaks it (then it lunges after the player, making up GateRage of
    /// that time), and in the last house it repeats the player's own sounds, from where it really is.
    /// Its pace in the dark is uneven (<see cref="Gait"/>): it walks, creeps, stops to sniff and lunges, but never
    /// strays more than GaitLead floors from its level's average, so over a floor or two it keeps the same time.
    /// Every gait sounds like itself, so only a listener knows whether the next seconds are safe: after a lunge it
    /// is ahead of itself and slows; when it stops to sniff, it is falling behind, and a lunge is coming.
    /// </summary>
    public class Creature : MonoBehaviour
    {
        [Tooltip("Ускорение от шума бега")] public float NoiseSpeedMultiplier = 1.3f;
        [Tooltip("Сколько секунд после бега оно ещё идёт быстрее")] public float NoiseMemory = 2.5f;
        [Tooltip("Во сколько раз быстрее, пока выбиты пробки: оно знает, что свет не включится")]
        public float BlackoutSpeedMultiplier = 2.5f;
        public float StepInterval = 0.6f;
        [Tooltip("Насколько близко (в этажах) — уже поймало")] public float CatchMargin = 0.12f;
        [Tooltip("Сколько секунд попытки оно спит в подвале, если раньше его не разбудили первый свет или шум")]
        public float WakeSeconds = 10f;

        [Header("Неровный шаг")]
        [Tooltip("На сколько этажей рывки и замирания уводят его вперёд или назад от среднего темпа подъезда; 0 — ровный шаг")]
        public float GaitLead = 0.3f;
        [Tooltip("Во сколько раз быстрее среднего в рывке")] public float RushMultiplier = 2.4f;
        [Tooltip("Во сколько раз медленнее среднего, когда крадётся")] public float CreepMultiplier = 0.5f;
        [Tooltip("Секунд темноты в начале попытки, когда оно идёт ровно: не бросается на того, кто ещё ищет кнопку")]
        public float SteadyStart = 4f;

        [Header("Решётки")]
        [Tooltip("Какую долю времени, потраченного на решётку, оно нагоняет рывком после взлома: 0,5 — половину, 0 — не нагоняет")]
        public float GateRage = 0.5f;

        const float GateGap = 0.02f; // how close to a latched gate it gets, in floors

        /// <summary>How it moves in the dark: Walk at the level's pace, Creep slower and quieter, Pause still (it sniffs), Rush fast and loud.</summary>
        public enum Gait { Walk, Creep, Pause, Rush }

        /// <summary>The one in this attempt, for the sounds the player makes.</summary>
        public static Creature Current { get; private set; }

        public float Floor { get; private set; }
        public float FloorsPerSecond { get; private set; }
        public bool Active { get; set; }
        public bool IsMoving { get; private set; }
        public bool IsBoosted => noiseTimer > 0f;
        /// <summary>Hidden distance in floors from the creature up to the player.</summary>
        public float Distance { get; private set; }
        /// <summary>Repeats what it hears the player do (Свой дом).</summary>
        public bool Mimic { get; set; }
        /// <summary>Floors it still has to walk back down (a doorbell).</summary>
        public float Retreating => retreat;
        /// <summary>Out of its sleep in the basement: the first light, a noise, or WakeSeconds into the attempt.</summary>
        public bool IsAwake { get; private set; }
        public Gait Pace { get; private set; } = Gait.Walk;
        /// <summary>Floors it is ahead (+) or behind (−) its level's average pace; never past ±GaitLead.</summary>
        public float Lead { get; private set; }
        /// <summary>
        /// Floors it may still gain on its average pace: what a perfect listener allows for. Its gait, its rage after
        /// a gate, and the rage still to come from the gate it is breaking, less the seconds that gate will still hold it.
        /// </summary>
        public float CanGain => Mathf.Max(0f, GaitLead - Lead) + Rage + PendingRage;
        /// <summary>Floors it still has to make up after breaking a gate, lunging past its average pace.</summary>
        public float Rage { get; private set; }
        float PendingRage => holding == null || !holding.IsLatched ? 0f
            : Mathf.Max(0f, holding.HoldSeconds * GateRage - (holding.HoldSeconds - holding.Held)) * FloorsPerSecond;
        /// <summary>Lunges and stops in this attempt (telemetry).</summary>
        public int Rushes { get; private set; }
        public int Pauses { get; private set; }

        Stairwell stairwell;
        PlayerController player;
        AudioSource src;
        AudioLowPassFilter lowpass;
        AudioReverbFilter reverb;
        Transform hand;
        readonly List<(float at, AudioClip clip, float volume)> echoes = new();
        float stepTimer, idleTimer = 4f, noiseTimer, retreat, startFloor, gaitTimer, asleep;
        float? ceiling;
        Grate holding; // the gate it is breaking now
        int listenCue, lastStep = -1, lastCreak = -1;
        bool finale;

        public void Init(Stairwell building, PlayerController target, float startFloor, float secondsPerFloor)
        {
            Current = this;
            stairwell = building;
            player = target;
            Floor = this.startFloor = startFloor;
            FloorsPerSecond = 1f / secondsPerFloor;

            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.dopplerLevel = 0f;
            src.maxDistance = 100f;
            // Distance is handled in UpdateMix() by floors, not by Unity's metres.
            src.rolloffMode = AudioRolloffMode.Custom;
            src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
            Mix.Route(src, Bus.Creature); // its own bus: listening ducks everything else, never the creature

            lowpass = gameObject.AddComponent<AudioLowPassFilter>();
            reverb = gameObject.AddComponent<AudioReverbFilter>();
            reverb.reverbPreset = AudioReverbPreset.User;
            reverb.room = 0f;
            reverb.roomHF = -800f;
            reverb.decayTime = 2.2f;
            reverb.decayHFRatio = 0.6f;
            reverb.reflectionsLevel = -600f;
            reverb.reverbDelay = 0.03f;
            reverb.diffusion = 100f;
            reverb.density = 100f;

            transform.position = stairwell.PathPoint(Floor);
            hand = BuildHand(stairwell);
            gaitTimer = SteadyStart;
        }

        /// <summary>
        /// The only part of it the player can see: long pale fingers on the handrail, hanging over the
        /// stairwell gap. Dim unlit, so the fog hides it beyond a floor or two.
        /// </summary>
        static Transform BuildHand(Stairwell s)
        {
            var root = new GameObject("CreatureHand").transform;
            var skin = s.Unlit(new Color(0.12f, 0.115f, 0.105f));
            Stairwell.Shape(PrimitiveType.Cube, root, new(0f, 0.037f, -0.04f), new(0.085f, 0.025f, 0.08f), skin); // back of the hand
            float[] xs = { -0.033f, -0.011f, 0.011f, 0.033f }, lengths = { 0.08f, 0.11f, 0.12f, 0.1f };
            for (int i = 0; i < xs.Length; i++)
            {
                Stairwell.Shape(PrimitiveType.Cube, root, new(xs[i], 0.035f, 0.012f), new(0.016f, 0.018f, 0.06f), skin);
                Stairwell.Shape(PrimitiveType.Cube, root, new(xs[i], 0.035f - lengths[i] * 0.5f, 0.04f), new(0.015f, lengths[i], 0.016f), skin);
            }
            Stairwell.Shape(PrimitiveType.Cube, root, new(0.05f, 0f, -0.035f), new(0.017f, 0.07f, 0.017f), skin); // thumb
            Stairwell.Shape(PrimitiveType.Cube, root, new(0f, -0.04f, -0.2f), new(0.055f, 0.05f, 0.26f), s.Unlit(new Color(0.08f, 0.077f, 0.07f)))
                .localRotation = Quaternion.Euler(-25f, 0f, 0f); // forearm, back into the dark
            root.localScale = Vector3.one * 1.3f; // a little too big for a person
            root.gameObject.SetActive(false);
            return root;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Debug/tuning helper.</summary>
        public void Teleport(float floor) => Floor = floor;

        /// <summary>It heard something (a match, rubbish, a bell): it hurries for `seconds`, as after running.</summary>
        public void Alert(float seconds)
        {
            noiseTimer = Mathf.Max(noiseTimer, seconds);
            Wake();
        }

        /// <summary>
        /// Up from the basement: something heavy shifts down there and breathes. From now on it climbs whenever
        /// every light is off.
        /// </summary>
        public void Wake()
        {
            if (IsAwake) return;
            IsAwake = true;
            Sfx.PlayVaried(src, Sfx.Creaks, ref lastCreak, 1f, 0.75f);
            src.pitch = Random.Range(0.9f, 0.98f);
            src.PlayOneShot(Sfx.Breath, 0.7f);
        }

        /// <summary>Distracted: it walks `floors` back down before it climbs again. Only in the dark, like any move.</summary>
        public void Retreat(float floors) => retreat = Mathf.Max(0f, retreat + floors);

        /// <summary>The player hides behind a door on `floor`: it comes no closer than two floors below, and goes back down to there.</summary>
        public void KeepAway(float floor) => ceiling = floor - 2f;

        public void Release() => ceiling = null;

        /// <summary>
        /// A sound the player just made. In the last house it plays it back a moment later from where it is:
        /// the echo is never where the player is, so it still tells the truth about the creature.
        /// </summary>
        public static void Heard(AudioClip clip, float volume)
        {
            var c = Current;
            if (c == null || !c.Mimic || !c.Active || c.echoes.Count >= 6) return;
            c.echoes.Add((Time.time + Random.Range(1.2f, 3.2f), clip, volume));
        }

        void Update()
        {
            if (stairwell == null || finale) return;
            float dt = Time.deltaTime;
            float playerFloor = stairwell.FloorAt(player.transform.position.y);

            if (player.IsRunning || player.IsTripped) // a fall is as loud as a run
            {
                noiseTimer = Mathf.Max(noiseTimer, NoiseMemory);
                if (Active) Wake();
            }
            else noiseTimer -= dt;
            if (Active && !IsAwake && (asleep += dt) >= WakeSeconds) Wake();
            float pace = (IsBoosted ? NoiseSpeedMultiplier : 1f) * (Breaker.IsOut ? BlackoutSpeedMultiplier : 1f);

            IsMoving = Active && IsAwake && !TimedLamp.AnyLit;
            if (IsMoving)
            {
                float step = FloorsPerSecond * pace * dt;
                float cadence = 1f;     // how fast its feet go, against its walk
                var heard = Gait.Walk;  // and how they sound: its gait only while the gait is what moves it
                if (retreat > 0f)
                {
                    float back = Mathf.Min(retreat, step, Mathf.Max(0f, Floor - startFloor)); // never below where it started
                    Floor -= back;
                    retreat = back > 0f ? retreat - back : 0f;
                }
                else if (ceiling is float top && Floor > top) Floor = Mathf.Max(top, Floor - step);
                else
                {
                    bool raging = Rage > 0f;
                    float m = raging ? RushMultiplier : Multiplier(Pace);
                    float wanted = Floor + step * m;
                    float next = ceiling is float limit ? Mathf.Min(limit, wanted) : wanted;
                    bool held = next < wanted;
                    holding = null;
                    foreach (var gate in Grate.All)
                        if (gate.IsLatched && Floor < gate.Barrier && next > gate.Barrier - GateGap)
                        {
                            next = Mathf.Max(Floor, gate.Barrier - GateGap); // up against the bars
                            gate.Shake(dt); // its full 10–15 s however hurried: noise and a blackout don't break a bolt faster
                            held = true;
                            if (gate.IsLatched) holding = gate;
                            else Enrage(gate.HoldSeconds);
                            break;
                        }
                    Floor = next;
                    // At a gate or under a hidden player its gait waits: it neither falls behind nor saves up a lunge.
                    if (!held)
                    {
                        cadence = m;
                        heard = raging ? Gait.Rush : Pace;
                        if (!raging) AdvanceGait(dt, step);
                        else if ((Rage -= step * (m - 1f)) <= 0f)
                        {
                            Rage = 0f;
                            Change(Next()); // spent: it slows, like after any lunge
                        }
                    }
                }
                stepTimer -= dt * pace * cadence;
                if (stepTimer <= 0f)
                {
                    stepTimer = StepInterval * Random.Range(0.85f, 1.2f);
                    Step(heard);
                }
            }
            else if (Active)
            {
                // Standing still in the light. Listening always pays off: a cue at 1 s and at 3 s.
                if (player.IsListening)
                {
                    if (listenCue == 0 && player.ListenSeconds >= 1f) { listenCue = 1; Idle(); }
                    else if (listenCue == 1 && player.ListenSeconds >= player.ListenFullSeconds) { listenCue = 2; Idle(); }
                }
                idleTimer -= dt;
                if (idleTimer <= 0f)
                {
                    idleTimer = Random.Range(5f, 9f);
                    Idle();
                }
            }
            if (!player.IsListening) listenCue = 0;
            Echo();

            transform.position = stairwell.PathPoint(Floor);
            // Frozen at light, it holds the rail: a look down the stairwell trades time for its exact floor.
            bool onRail = stairwell.RailGrip(Floor, out var gripAt, out var gripRot);
            bool grip = Active && IsAwake && !IsMoving && onRail;
            if (grip) hand.SetPositionAndRotation(gripAt, gripRot);
            if (hand.gameObject.activeSelf != grip) hand.gameObject.SetActive(grip);

            Distance = playerFloor - Floor;
            UpdateMix(Mathf.Max(0f, Distance));

            if (Active && Distance <= CatchMargin && GameDirector.Instance != null)
                GameDirector.Instance.OnCaught();
        }

        void Echo()
        {
            for (int i = echoes.Count - 1; i >= 0; i--)
            {
                if (Time.time < echoes[i].at) continue;
                src.pitch = Random.Range(0.88f, 0.96f); // almost right
                src.PlayOneShot(echoes[i].clip, echoes[i].volume);
                echoes.RemoveAt(i);
            }
        }

        /// <summary>
        /// Through a gate after `heldSeconds` at it: it lunges at once and keeps lunging, past its gait's bound, until
        /// it has made up GateRage of that time. The crash and the quick hard steps after it tell the player so.
        /// </summary>
        void Enrage(float heldSeconds)
        {
            if (GateRage <= 0f) return;
            Rage += heldSeconds * GateRage * FloorsPerSecond;
            Pace = Gait.Rush;
            stepTimer = 0f;
            Sfx.PlayVaried(src, Sfx.Creaks, ref lastCreak, 0.8f, 1.15f);
        }

        float Multiplier(Gait g) => g switch
        {
            Gait.Creep => CreepMultiplier,
            Gait.Pause => 0f,
            Gait.Rush => RushMultiplier,
            _ => 1f,
        };

        /// <summary>
        /// Its gait for `dt` seconds of climbing, `step` floors being the level's average for them: the lead moves
        /// by what it gains or loses on that, and the gait changes when its time is up or the lead hits its bound.
        /// A creep stops halfway down, so a stop after it still has room to fall behind before the lunge.
        /// </summary>
        void AdvanceGait(float dt, float step)
        {
            if (GaitLead <= 0f)
            {
                Pace = Gait.Walk;
                return;
            }
            Lead += step * (Multiplier(Pace) - 1f);
            gaitTimer -= dt;
            bool spent = Pace switch
            {
                Gait.Rush => Lead >= GaitLead,
                Gait.Pause => Lead <= -GaitLead,
                Gait.Creep => Lead <= -GaitLead * 0.5f,
                _ => false,
            };
            if (gaitTimer > 0f && !spent) return;
            Lead = Mathf.Clamp(Lead, -GaitLead, GaitLead);
            Change(Next());
        }

        /// <summary>
        /// After a stop it always lunges; after a lunge it slows. Otherwise it stops to sniff about one time in three
        /// (more often the further ahead of itself it is), so most lunges come after a sniff; now and then, when it
        /// has fallen behind, it lunges straight from a walk, without one.
        /// </summary>
        Gait Next()
        {
            if (Pace == Gait.Pause) return Gait.Rush;
            bool canCreep = Lead > -GaitLead * 0.5f; // a creep that would end at once is no creep
            if (Pace == Gait.Rush) return canCreep && Random.value < 0.5f ? Gait.Creep : Gait.Walk;
            float t = Lead / GaitLead; // −1 behind … +1 ahead
            float pause = 0.3f + 0.15f * t, rush = 0.04f * (1f - t), walk = 0.35f;
            float creep = !canCreep ? 0f : Pace == Gait.Creep ? 0.1f : 0.25f;
            float r = Random.value * (pause + rush + creep + walk);
            if ((r -= pause) < 0f) return Gait.Pause;
            if ((r -= rush) < 0f) return Gait.Rush;
            if ((r -= creep) < 0f) return Gait.Creep;
            return Gait.Walk;
        }

        /// <summary>A new gait, and how it sounds when it starts: a sniff when it stops, a step at once when it lunges.</summary>
        void Change(Gait next)
        {
            Pace = next;
            switch (next)
            {
                case Gait.Pause:
                    gaitTimer = Random.Range(1f, 2.2f);
                    Pauses++;
                    src.pitch = Random.Range(0.92f, 1.05f);
                    src.PlayOneShot(Sfx.Sniff, 0.75f);
                    break;
                case Gait.Rush:
                    gaitTimer = Random.Range(1.2f, 2.6f);
                    Rushes++;
                    stepTimer = 0f;
                    Sfx.PlayVaried(src, Sfx.Creaks, ref lastCreak, 0.7f, 1.15f);
                    break;
                case Gait.Creep: gaitTimer = Random.Range(2f, 4f); break;
                default: gaitTimer = Random.Range(2.5f, 5f); break;
            }
        }

        /// <summary>A step as it goes: heavy and dragged at a walk, soft when it creeps, quick and hard when it lunges.</summary>
        void Step(Gait gait)
        {
            switch (gait)
            {
                case Gait.Rush:
                    Sfx.PlayVaried(src, Sfx.CreatureRush, ref lastStep, 1f, 1f);
                    break;
                case Gait.Creep:
                    Sfx.PlayVaried(src, Sfx.CreatureSteps, ref lastStep, 0.45f, 0.93f);
                    break;
                default:
                    Sfx.PlayVaried(src, Sfx.CreatureSteps, ref lastStep, 1f, 0.97f);
                    if (Random.value < 0.18f) Sfx.PlayVaried(src, Sfx.Creaks, ref lastCreak, 0.6f);
                    break;
            }
        }

        void Idle()
        {
            if (Distance < 1.5f && Random.value < 0.7f)
            {
                src.pitch = Random.Range(0.92f, 1.04f);
                src.PlayOneShot(Sfx.Breath, 0.9f);
            }
            else Sfx.PlayVaried(src, Sfx.Creaks, ref lastCreak, 0.8f);
        }

        /// <summary>Farther = quieter, duller, more echo. Listening clears it up; running or rummaging drowns it out.</summary>
        void UpdateMix(float floorsAway)
        {
            float far = Mathf.Clamp01(floorsAway / 4f);
            float focus = player.ListenFocus;
            float volume = 0.65f / (1f + 0.5f * floorsAway * floorsAway);
            volume *= Mathf.Lerp(1f, 2.2f, focus);
            if (player.IsRunning || player.IsRummaging) volume *= 0.3f; // your own noise covers it
            src.volume = Mathf.Clamp01(volume);
            lowpass.cutoffFrequency = Mathf.Lerp(Mathf.Lerp(7000f, 650f, far), 12000f, focus * 0.6f);
            reverb.dryLevel = Mathf.Lerp(0f, -2200f, far);
            reverb.reverbLevel = Mathf.Lerp(-1600f, 300f, far);
        }

        /// <summary>Caught: no screamer. The light is gone, and something breathes right behind you.</summary>
        public void Finale()
        {
            finale = true;
            Active = false;
            IsMoving = false;
            hand.gameObject.SetActive(false);
            StartCoroutine(FinaleRoutine());
        }

        IEnumerator FinaleRoutine()
        {
            yield return new WaitForSeconds(1.2f);
            var cam = player.Cam.transform;
            transform.position = cam.position - cam.forward * 0.5f + cam.right * 0.15f;
            src.volume = 1f;
            src.pitch = 0.85f;
            lowpass.cutoffFrequency = 15000f;
            reverb.dryLevel = 0f;
            reverb.reverbLevel = -2500f;
            src.PlayOneShot(Sfx.Breath, 1f);
            yield return new WaitForSeconds(2.3f);
            src.PlayOneShot(Sfx.Breath, 1f);
        }
    }
}
