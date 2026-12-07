using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// The automatic breaker on the stairwell panel (автомат на щитке). Stomping under a lit lamp shakes the old
    /// wiring: every run step loads it, and the lamps jolt harder as the load climbs. Walking, or running in the
    /// dark, lets it cool. Full load trips it: a clack from the panel, every lamp out, and for a few seconds the
    /// buttons and sensors do nothing while the creature walks. Running is a short dash, not a way to climb.
    /// </summary>
    public class Breaker : MonoBehaviour
    {
        /// <summary>Tripped: no button or sensor can switch a lamp on.</summary>
        public static bool IsOut { get; private set; }
        /// <summary>0..1, how close it is to tripping.</summary>
        public static float Load01 => instance != null ? Mathf.Clamp01(instance.load / instance.tripSteps) : 0f;

        public int Trips { get; private set; }
        public float Load => load;

        static Breaker instance;

        Stairwell stairwell;
        PlayerController player;
        AudioSource src;
        float tripSteps, coolPerSecond, outSeconds, load, outTimer;

        public void Setup(Stairwell building, PlayerController runner, float stepsToTrip, float cooling, float blackoutSeconds)
        {
            instance = this;
            IsOut = false;
            stairwell = building;
            player = runner;
            tripSteps = Mathf.Max(1f, stepsToTrip);
            coolPerSecond = cooling;
            outSeconds = blackoutSeconds;
            src = Sfx.Make3D(gameObject, 2f, 30f, Bus.World);
        }

        void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            IsOut = false;
        }

        /// <summary>A run step under a lit lamp.</summary>
        public static void Stomp()
        {
            if (instance == null || IsOut) return;
            instance.load += 1f;
            if (instance.load >= instance.tripSteps) instance.Trip();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (IsOut)
            {
                outTimer -= dt;
                if (outTimer <= 0f) Close();
                return;
            }
            if (!(player.IsRunning && TimedLamp.AnyLit)) load = Mathf.Max(0f, load - coolPerSecond * dt);
        }

        void Trip()
        {
            IsOut = true;
            Trips++;
            load = 0f;
            outTimer = outSeconds;
            transform.position = stairwell.PanelSpot(stairwell.FloorAt(player.transform.position.y));
            src.pitch = 1f;
            src.PlayOneShot(Sfx.BreakerTrip, 1f);
            Creature.Heard(Sfx.BreakerTrip, 1f);
            foreach (var lamp in TimedLamp.All) lamp.TurnOff(true); // the panel's clack covers the relays
        }

        /// <summary>It closes again by itself, with a softer clack: the buttons work again.</summary>
        void Close()
        {
            IsOut = false;
            src.pitch = 1.25f;
            src.PlayOneShot(Sfx.BreakerTrip, 0.3f);
        }
    }
}
