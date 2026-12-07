using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// A dead light a stubborn hand can bring back: a melted button (pick at the contact) or a burnt bulb (tap it
    /// until the broken filament catches, the old trick). Hold E: every TrySeconds is one go, and the go that works
    /// was rolled with the layout, a little under every other one. It is always done in the dark, on a landing with
    /// no light of its own, but quietly: unlike rummaging in a panel the hands do not cover the creature, you hear it
    /// come while you work. RMB pauses the hands. The moment it catches, the landing lights and the creature stops.
    /// </summary>
    public class Repair : MonoBehaviour, IHoldTask
    {
        /// <summary>Chance that each try is the one.</summary>
        public const float Chance = 0.45f;

        [Tooltip("Секунд на одну попытку (задаёт GameDirector)")] public float TrySeconds = 1.5f;
        const float Reach = 2.3f; // from the light to the eyes; walking off ends it

        public int Floor { get; private set; }
        public bool IsBroken { get; private set; } = true;
        public int Tries { get; private set; }
        /// <summary>Seconds spent at it (telemetry).</summary>
        public float WorkSeconds { get; private set; }

        public bool Available => IsBroken;
        public int TriesDone => Tries;
        public Vector3 Point => transform.position;

        int needed;
        System.Action onFixed;
        AudioClip sound;
        float volume, pitch;
        AudioSource src;
        PlayerController worker;
        float progress, tickTimer;

        /// <summary>How many tries this one will take: each has Chance, at most 12.</summary>
        public static int Roll(System.Random r)
        {
            int n = 1;
            while (n < 12 && r.NextDouble() >= Chance) n++;
            return n;
        }

        /// <summary>fixedCallback lights the landing; sound is the hand at work, played every half second or so.</summary>
        public void Setup(int floor, int triesNeeded, System.Action fixedCallback, AudioClip workSound, float workVolume, float workPitch)
        {
            Floor = floor;
            needed = triesNeeded;
            onFixed = fixedCallback;
            sound = workSound;
            volume = workVolume;
            pitch = workPitch;
            src = Sfx.Make3D(gameObject, 0.6f, 10f, Bus.World);
        }

        public void Begin(PlayerController player)
        {
            if (IsBroken) worker = player;
        }

        void OnDisable() => Stop();

        void Update()
        {
            if (worker == null) return;
            bool holding = IsBroken && worker.CanMove && worker.InteractHeld
                           && (worker.Cam.transform.position - transform.position).sqrMagnitude < Reach * Reach;
            if (!holding)
            {
                Stop();
                return;
            }
            worker.IsBusy = !worker.IsListening; // RMB pauses the hands
            if (!worker.IsBusy) return;

            float dt = Time.deltaTime;
            WorkSeconds += dt;
            tickTimer -= dt;
            if (tickTimer <= 0f)
            {
                tickTimer = Random.Range(0.35f, 0.6f);
                src.pitch = pitch * Random.Range(0.93f, 1.07f);
                src.PlayOneShot(sound, volume * Random.Range(0.8f, 1f));
                if (Random.value < 0.2f) Creature.Heard(sound, volume);
            }
            progress += dt; // let go halfway, and the next go picks up where it was
            if (progress < TrySeconds) return;
            progress = 0f;
            if (++Tries < needed) return;
            IsBroken = false;
            Stop();
            onFixed?.Invoke();
        }

        void Stop()
        {
            if (worker != null) worker.IsBusy = false;
            worker = null;
        }
    }
}
