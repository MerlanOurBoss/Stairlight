using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// The новостройка's light: a sensor on the landing ceiling keeps the lamp on while someone moves under it
    /// and for HoldSeconds after. Standing still to listen lets it go out. A cheap one: after BudgetSeconds of
    /// light in all it no longer switches on, so nobody can keep a landing lit by pacing on it. A lift hall
    /// or a corridor is in the same zone, under a dome of its own on the same relay.
    /// </summary>
    public class MotionSensor : MonoBehaviour
    {
        public float HoldSeconds = 3f;
        public float BudgetSeconds = 16f;
        [Tooltip("Медленнее этого (м/с) датчик не видит")] public float MinSpeed = 0.25f;

        TimedLamp lamp;
        Transform space;
        Bounds zone;
        Renderer[] leds;
        Material ledOn, ledOff;
        float budget;
        int triggers;
        bool clicked;

        /// <summary>zone: where the player's feet count as "under the sensor", in the space of `building`.</summary>
        public void Setup(TimedLamp landingLamp, Transform building, Bounds feetZone, Renderer[] ledRenderers, Material on, Material off)
        {
            lamp = landingLamp;
            space = building;
            zone = feetZone;
            leds = ledRenderers;
            ledOn = on;
            ledOff = off;
            budget = BudgetSeconds;
        }

        void Update()
        {
            var director = GameDirector.Instance;
            if (director == null || director.Player == null) return;
            var player = director.Player;
            if (lamp.IsLit) budget -= Time.deltaTime;

            bool inZone = zone.Contains(space.InverseTransformPoint(player.transform.position));
            bool moving = inZone && player.Speed > MinSpeed && !LightButton.GlobalDisabled && !Breaker.IsOut; // no power, no LED
            foreach (var led in leds) led.sharedMaterial = moving ? ledOn : ledOff;
            if (!inZone) clicked = false;
            if (!moving) return;

            if (lamp.Burnt)
            {
                if (!clicked) lamp.TurnOn(HoldSeconds); // the relay clicks once per visit; the lamp stays dark
                clicked = true;
                return;
            }
            if (budget <= 0f) return; // worn out: the LED still blinks, the relay no longer answers
            bool wasLit = lamp.IsLit;
            lamp.Keep(HoldSeconds);
            if (!wasLit) director.OnLightSwitched(lamp.Floor, ++triggers);
        }
    }
}
