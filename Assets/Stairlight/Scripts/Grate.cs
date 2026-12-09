using System.Collections.Generic;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// A sliding lattice gate at the foot of a flight, folded against the wall for years. Climb a step past it,
    /// turn round and hold E: the rusty rollers squeal for LatchSeconds and the bolt drops. The creature cannot get
    /// past until it has shaken the gate for HoldSeconds of its own time (it moves only in the dark, so only dark
    /// seconds count). The rattle comes from the gate itself: for that while you know exactly where it is. Then the
    /// bolt gives with a crash and the gate folds back, broken. An investment: a few seconds now, in the dark more
    /// often than not, for time later, if it ever gets that close.
    /// </summary>
    public class Grate : MonoBehaviour, IInteractable, IHoldTask
    {
        /// <summary>Latched gates the creature has to get through.</summary>
        public static readonly List<Grate> All = new();

        [Tooltip("Сколько секунд задвигать (задаёт GameDirector)")] public float LatchSeconds = 2.5f;
        [Tooltip("Сколько секунд темноты оно трясёт решётку, пока не сломает (задаёт GameDirector)")] public float HoldSeconds = 6f;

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
        AudioSource src, drag, rattle;
        PlayerController worker;
        float shut, rattleTimer;
        bool latched, broken;
        int lastRattle = -1;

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

        /// <summary>The creature at the bolt, for `dt` seconds of its walking: it rattles, and after HoldSeconds it is through.</summary>
        public void Shake(float dt)
        {
            Held += dt;
            rattleTimer -= dt;
            if (rattleTimer <= 0f)
            {
                rattleTimer = Random.Range(0.6f, 1.3f);
                Sfx.PlayVaried(rattle, Sfx.GateRattle, ref lastRattle, 1f, 1f, 0.1f);
            }
            if (Held < HoldSeconds) return;
            broken = true;
            block.enabled = false;
            rattle.PlayOneShot(Sfx.GateBreak, 1f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (broken && shut > 0f)
            {
                shut = Mathf.MoveTowards(shut, 0f, dt * 4f); // flung back along the track
                Place();
            }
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
