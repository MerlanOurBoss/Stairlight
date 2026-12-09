using UnityEngine;

namespace Stairlight
{
    public interface IInteractable
    {
        void Interact(PlayerController player);
        /// <summary>E here would do something now: the key prompt shows (<see cref="InteractPrompt"/>).</summary>
        bool Usable(PlayerController player);
    }

    /// <summary>Something done by holding E for a while on a landing (a panel, a dead light, a gate): for the bot.</summary>
    public interface IHoldTask
    {
        /// <summary>Still worth doing.</summary>
        bool Available { get; }
        /// <summary>Goes up by one with every finished try.</summary>
        int TriesDone { get; }
        /// <summary>Where to look while doing it.</summary>
        Vector3 Point { get; }
        void Begin(PlayerController player);
    }

    /// <summary>
    /// The black wall button with the orange LED. Each press on the same floor lights for less time.
    /// A burnt one (сожгли зажигалкой) has a dead LED and only clicks; holding E picks at the melted contact
    /// (<see cref="Repair"/>) until it catches, and then it is a button again.
    /// </summary>
    public class LightButton : MonoBehaviour, IInteractable
    {
        /// <summary>Set when the creature has caught the player: the button clicks, nothing happens.</summary>
        public static bool GlobalDisabled;

        public int Floor => lamp != null ? lamp.Floor : 0;
        public int Presses { get; private set; }
        public bool Broken { get; private set; }

        TimedLamp lamp;
        float[] durations;
        AudioSource src;
        Renderer led;
        Material ledOn, ledOff;
        Repair repair;
        bool ledLit;

        /// <summary>led/on/off: the LED, dark while the breaker is out or the button is burnt.</summary>
        public void Setup(TimedLamp timedLamp, float[] lightDurations, bool broken, Renderer ledRenderer, Material on, Material off)
        {
            lamp = timedLamp;
            durations = lightDurations;
            Broken = broken;
            led = ledRenderer;
            ledOn = on;
            ledOff = off;
            ledLit = !broken;
            src = Sfx.Make3D(gameObject, 0.6f, 12f, Bus.World);
        }

        /// <summary>A burnt button: the hold-E repair, `tries` goes until it catches.</summary>
        public Repair MakeRepairable(int tries)
        {
            repair = gameObject.AddComponent<Repair>();
            repair.Setup(Floor, tries, Fix, Sfx.ButtonClick, 0.3f, 0.66f);
            return repair;
        }

        void Update()
        {
            bool powered = !Breaker.IsOut && !Broken;
            if (led == null || powered == ledLit) return;
            ledLit = powered;
            led.sharedMaterial = powered ? ledOn : ledOff;
        }

        public void Interact(PlayerController player)
        {
            src.pitch = Broken ? Random.Range(0.7f, 0.76f) : Random.Range(0.95f, 1.05f); // melted plastic: a dull click
            src.PlayOneShot(Sfx.ButtonClick, 0.9f);
            Creature.Heard(Sfx.ButtonClick, 0.9f);
            if (Broken && repair != null && !GlobalDisabled) repair.Begin(player); // keep holding: pick at it
            if (GlobalDisabled || Breaker.IsOut || Broken || Presses >= durations.Length) return;
            Press();
        }

        /// <summary>A burnt one can be picked at; a working one lights unless the breaker is out or it has given all it had.</summary>
        public bool Usable(PlayerController player) =>
            !GlobalDisabled && (Broken ? repair != null : !Breaker.IsOut && Presses < durations.Length);

        /// <summary>The contact caught: the LED comes back and the light goes on as at a first press.</summary>
        void Fix()
        {
            Broken = false;
            if (GlobalDisabled || Breaker.IsOut) return; // fixed, but nothing to light now: press it again
            src.pitch = 1f;
            src.PlayOneShot(Sfx.ButtonClick, 0.9f);
            Press();
        }

        void Press()
        {
            lamp.TurnOn(durations[Presses]);
            Presses++;
            if (GameDirector.Instance != null) GameDirector.Instance.OnLightSwitched(Floor, Presses);
        }
    }
}
