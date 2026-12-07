using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// The thing from below. No body in the prototype: a hidden floor value that grows while
    /// every lamp is off, and a 3D sound source that always tells the truth about where it is.
    /// Rule that never breaks: while any light is on, it does not move.
    /// Later levels: noises make it hurry, a doorbell turns it back a floor, a hidden player keeps it two
    /// floors off, a latched gate holds it while it shakes it, and in the last house it repeats the player's own
    /// sounds, from where it really is.
    /// </summary>
    public class Creature : MonoBehaviour
    {
        [Tooltip("Ускорение от шума бега")] public float NoiseSpeedMultiplier = 1.3f;
        [Tooltip("Сколько секунд после бега оно ещё идёт быстрее")] public float NoiseMemory = 2.5f;
        [Tooltip("Во сколько раз быстрее, пока выбиты пробки: оно знает, что свет не включится")]
        public float BlackoutSpeedMultiplier = 2.5f;
        public float StepInterval = 0.6f;
        [Tooltip("Насколько близко (в этажах) — уже поймало")] public float CatchMargin = 0.12f;

        const float GateGap = 0.02f; // how close to a latched gate it gets, in floors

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

        Stairwell stairwell;
        PlayerController player;
        AudioSource src;
        AudioLowPassFilter lowpass;
        AudioReverbFilter reverb;
        Transform hand;
        readonly List<(float at, AudioClip clip, float volume)> echoes = new();
        float stepTimer, idleTimer = 4f, noiseTimer, retreat, startFloor;
        float? ceiling;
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
        public void Alert(float seconds) => noiseTimer = Mathf.Max(noiseTimer, seconds);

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

            if (player.IsRunning || player.IsTripped) noiseTimer = Mathf.Max(noiseTimer, NoiseMemory); // a fall is as loud as a run
            else noiseTimer -= dt;
            float pace = (IsBoosted ? NoiseSpeedMultiplier : 1f) * (Breaker.IsOut ? BlackoutSpeedMultiplier : 1f);

            IsMoving = Active && !TimedLamp.AnyLit;
            if (IsMoving)
            {
                float step = FloorsPerSecond * pace * dt;
                if (retreat > 0f)
                {
                    float back = Mathf.Min(retreat, step, Mathf.Max(0f, Floor - startFloor)); // never below where it started
                    Floor -= back;
                    retreat = back > 0f ? retreat - back : 0f;
                }
                else if (ceiling is float top && Floor > top) Floor = Mathf.Max(top, Floor - step);
                else
                {
                    float next = ceiling is float limit ? Mathf.Min(limit, Floor + step) : Floor + step;
                    foreach (var gate in Grate.All)
                        if (gate.IsLatched && Floor < gate.Barrier && next > gate.Barrier - GateGap)
                        {
                            next = Mathf.Max(Floor, gate.Barrier - GateGap); // up against the bars
                            gate.Shake(dt * pace);
                            break;
                        }
                    Floor = next;
                }
                stepTimer -= dt * pace;
                if (stepTimer <= 0f)
                {
                    stepTimer = StepInterval * Random.Range(0.85f, 1.2f);
                    Step();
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
            bool grip = Active && !IsMoving && onRail;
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

        void Step()
        {
            Sfx.PlayVaried(src, Sfx.CreatureSteps, ref lastStep, 1f, 0.97f);
            if (Random.value < 0.18f) Sfx.PlayVaried(src, Sfx.Creaks, ref lastCreak, 0.6f);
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
