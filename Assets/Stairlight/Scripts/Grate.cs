using System.Collections.Generic;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// A sliding lattice gate at the foot of a flight, folded against the wall for years. Climb a step past it,
    /// turn round and hold E: the rusty rollers squeal for LatchSeconds and the bolt drops. The creature cannot get
    /// past until it has broken the gate, which always takes it HoldSeconds (10–15, GameDirector rolls them per gate)
    /// of its own time: it moves only in the dark, so only dark seconds count. It rattles the lattice and throws
    /// itself at it, harder and more often as the bolt gives; the uprights lean towards it and jump at every blow.
    /// The noise comes from the gate itself: for that while you know exactly where it is. Then the bolt gives with
    /// a crash heard all the way up, and the gate folds back wrecked, one upright torn off onto the landing. After it
    /// the creature lunges up and makes up half of that time (Creature.GateRage), so a gate wins about 5–7.5 s. An
    /// investment: a few seconds now, in the dark more often than not, for time later, if it ever gets that close.
    /// </summary>
    public class Grate : MonoBehaviour, IInteractable, IHoldTask
    {
        /// <summary>Latched gates the creature has to get through.</summary>
        public static readonly List<Grate> All = new();

        [Tooltip("Сколько секунд задвигать (задаёт GameDirector)")] public float LatchSeconds = 2.5f;
        [Tooltip("Сколько секунд темноты оно ломает решётку (задаёт GameDirector, у каждой решётки свои 10–15)")] public float HoldSeconds = 12f;

        public const float Width = 1.3f, Height = 2f;
        public const int BarCount = 11;
        const float Reach = 2.4f;

        /// <summary>The mid landing above this floor (0-based).</summary>
        public int Floor { get; private set; }
        /// <summary>The creature's floor value it cannot pass while latched.</summary>
        public float Barrier => Floor + 0.5f;
        public bool IsLatched => latched && !broken;
        public bool CanLatch => !latched && !broken;
        /// <summary>Latched at some point (telemetry).</summary>
        public bool WasLatched => latched;
        /// <summary>Seconds the creature spent shaking it (telemetry).</summary>
        public float Held { get; private set; }
        /// <summary>Seconds spent dragging it shut (telemetry).</summary>
        public float DragSeconds { get; private set; }

        public bool Available => CanLatch;
        public int TriesDone => latched ? 1 : 0;
        public Vector3 Point => transform.TransformPoint(new Vector3(Width * 0.5f, 1.1f, 0f));

        Transform[] bars;
        BoxCollider block;
        AudioSource src, drag, rattle, crash;
        PlayerController worker;
        float shut, rattleTimer, hitTimer, kick, lastShake = -1f;
        bool latched, broken;
        int lastRattle = -1, lastHit = -1;

        void OnEnable() => All.Add(this);
        void OnDisable()
        {
            All.Remove(this);
            Stop();
        }

        /// <summary>bars: the lattice's uprights, first against the wall. The gate's local x runs along it, z = 0 is its plane.</summary>
        public void Setup(int floor, Transform[] uprights)
        {
            Floor = floor;
            bars = uprights;
            block = gameObject.AddComponent<BoxCollider>();
            block.center = new(Width * 0.5f, Height * 0.5f, 0f);
            block.size = new(Width, Height, 0.08f);
            block.enabled = false;
            var trigger = gameObject.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new(Width * 0.5f, 1f, -0.1f);
            trigger.size = new(Width, 1.6f, 0.3f);

            src = Sfx.Make3D(gameObject, 1f, 20f, Bus.World);
            drag = Sfx.Make3D(gameObject, 1f, 16f, Bus.World);
            drag.clip = Sfx.GateDrag;
            drag.loop = true;
            rattle = Sfx.Make3D(gameObject, 2f, 40f, Bus.Creature); // its sound: listening clears it up, never ducks it
            crash = Sfx.Make3D(gameObject, 6f, 60f, Bus.Creature);  // the blows and the break: heard from floors away
            Place();
        }

        /// <summary>Only from above: from the landing you would lock yourself out.</summary>
        /// <summary>Open, and the player is on the stairs above it: from the landing it only gives a little.</summary>
        public bool Usable(PlayerController player) => CanLatch && FromStairs(player);

        bool FromStairs(PlayerController player) => transform.InverseTransformPoint(player.transform.position).z <= -0.15f;

        public void Interact(PlayerController player)
        {
            if (!CanLatch) return;
            if (!FromStairs(player))
            {
                src.pitch = Random.Range(0.9f, 1.1f);
                src.PlayOneShot(Sfx.GateRattle[0], 0.15f); // it gives a little: wrong side
                return;
            }
            worker = player;
        }

        public void Begin(PlayerController player) => Interact(player);

        /// <summary>
        /// The creature at the bolt, for `dt` seconds of its walking: it rattles the lattice and throws itself at it,
        /// the first blow at once, then every 1.6–2.8 s and faster towards the end; after HoldSeconds it is through.
        /// </summary>
        public void Shake(float dt)
        {
            if (broken) return;
            lastShake = Time.time;
            Held += dt;
            float progress = Mathf.Clamp01(Held / HoldSeconds);
            rattleTimer -= dt;
            if (rattleTimer <= 0f)
            {
                rattleTimer = Random.Range(0.6f, 1.3f);
                Sfx.PlayVaried(rattle, Sfx.GateRattle, ref lastRattle, 1f, 1f, 0.1f);
            }
            hitTimer -= dt;
            if (hitTimer <= 0f)
            {
                hitTimer = Random.Range(1.6f, 2.8f) * Mathf.Lerp(1f, 0.5f, progress);
                Sfx.PlayVaried(crash, Sfx.GateHits, ref lastHit, Mathf.Lerp(0.7f, 1f, progress), 1f, 0.08f);
                kick = 1f;
            }
            if (Held < HoldSeconds) return;
            broken = true;
            block.enabled = false;
            crash.pitch = 1f;
            crash.PlayOneShot(Sfx.GateBreak, 1f);
            Wreck();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (broken && shut > 0f)
            {
                shut = Mathf.MoveTowards(shut, 0f, dt * 4f); // flung back along the track
                Place();
            }
            Strain(dt);
            if (worker == null) return;

            bool holding = CanLatch && worker.CanMove && worker.InteractHeld
                           && (worker.Cam.transform.position - Point).sqrMagnitude < Reach * Reach;
            if (!holding)
            {
                Stop();
                return;
            }
            worker.IsBusy = !worker.IsListening; // RMB: let go of the handle and listen
            if (!worker.IsBusy)
            {
                if (drag.isPlaying) drag.Pause();
                return;
            }
            if (!drag.isPlaying) drag.Play();
            DragSeconds += dt;
            shut = Mathf.MoveTowards(shut, 1f, dt / LatchSeconds);
            Place();
            if (shut < 1f) return;
            latched = true;
            block.enabled = true;
            Stop();
            src.pitch = 1f;
            src.PlayOneShot(Sfx.GateBolt, 0.9f);
            Creature.Heard(Sfx.GateBolt, 0.9f);
        }

        void Stop()
        {
            if (drag != null) drag.Stop();
            if (worker != null) worker.IsBusy = false;
            worker = null;
        }

        /// <summary>
        /// While it works at the gate the uprights lean towards it (the middle ones most, more as the bolt gives),
        /// jump at each blow and shiver in between. Broken, they keep the pose <see cref="Wreck"/> gave them.
        /// </summary>
        void Strain(float dt)
        {
            if (broken || Held <= 0f) return;
            bool shaking = Time.time - lastShake < 0.2f;
            kick = Mathf.MoveTowards(kick, 0f, dt * 5f);
            float progress = Mathf.Clamp01(Held / HoldSeconds);
            for (int i = 0; i < bars.Length; i++)
            {
                float middle = Mathf.Sin(Mathf.PI * i / (bars.Length - 1));
                float lean = (progress * 9f + kick * 5f) * middle + (shaking ? Random.Range(-0.8f, 0.8f) : 0f);
                bars[i].localRotation = Quaternion.Euler(lean, 0f, 0f); // + leans the top towards the landing, towards it
            }
        }

        /// <summary>
        /// Torn open: every upright bent towards the landing and away from the wall it folds back against, and one
        /// ripped off its rollers, lying across the tiles (the gate has no colliders but its bolt, so nothing trips).
        /// </summary>
        void Wreck()
        {
            for (int i = 0; i < bars.Length; i++)
                bars[i].localRotation = Quaternion.Euler(Random.Range(6f, 24f), 0f, Random.Range(-9f, 0f));
            var torn = bars[Random.Range(1, bars.Length - 1)]; // not the first, on the wall, nor the last, with the handle
            torn.localRotation = Quaternion.Euler(0f, Random.Range(-12f, 12f), -88f); // its top along +x, out over the landing
            torn.localPosition += new Vector3(0f, 0.012f, Random.Range(0.3f, 0.65f));
        }

        /// <summary>Folded: the uprights bunched against the wall; shut: spread across the flight.</summary>
        void Place()
        {
            for (int i = 0; i < bars.Length; i++)
            {
                float folded = 0.03f + i * 0.014f, spread = 0.03f + i * (Width - 0.06f) / (bars.Length - 1);
                var p = bars[i].localPosition;
                p.x = Mathf.Lerp(folded, spread, shut);
                bars[i].localPosition = p;
            }
        }
    }
}
