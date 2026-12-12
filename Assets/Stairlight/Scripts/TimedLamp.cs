using System.Collections.Generic;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// A landing lamp on a stairwell timer relay. Clicks on, hums, flickers for the last
    /// seconds, clicks off. The creature only moves while every lamp is off.
    /// A burnt one can be tapped (hold E under it, <see cref="Repair"/>) until the filament catches.
    /// Where the floor has a lift hall or a corridor, the plafond there is on the same relay (<see cref="AddHall"/>).
    /// </summary>
    public class TimedLamp : MonoBehaviour, IInteractable
    {
        public static readonly List<TimedLamp> All = new();

        public static bool AnyLit
        {
            get
            {
                for (int i = 0; i < All.Count; i++)
                    if (All[i].IsLit) return true;
                return false;
            }
        }

        /// <summary>Counts every switch on, restart or off anywhere: "until the next light" is a change of this.</summary>
        public static int Switches { get; private set; }

        [Tooltip("Сколько последних секунд лампа мерцает и гудит громче")]
        public float WarnSeconds = 2f;
        public float HumVolume = 0.12f;
        public float HumWarnVolume = 0.45f;

        public int Floor { get; private set; }
        public bool IsLit { get; private set; }
        /// <summary>Перегоревшая: the relay clicks, nothing lights.</summary>
        public bool Burnt { get; private set; }
        public float Remaining { get; private set; }

        /// <summary>Whether the hall's light can be seen from where the player is: it casts shadows, so the rest stay off.</summary>
        [System.NonSerialized] public bool HallNear = true;

        Light lightSource, hallLight;
        Renderer hallPanel;
        float hallIntensity;
        Renderer bulb;
        Material bulbOn, bulbOff;
        float baseIntensity;
        AudioSource relay, hum;
        Repair repair;
        float flickerTimer, flickerLevel = 1f, blink, jolt, joltLevel = 0.4f;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void Setup(int floor, Light light, Renderer bulbRenderer, Material on, Material off, float intensity, bool burnt = false)
        {
            Floor = floor;
            Burnt = burnt;
            lightSource = light;
            bulb = bulbRenderer;
            bulbOn = on;
            bulbOff = off;
            baseIntensity = intensity;
            relay = Sfx.Make3D(gameObject, 2f, 30f, Bus.World);
            hum = Sfx.Make3D(gameObject, 0.4f, 7f, Bus.World);
            hum.clip = Sfx.LampHum;
            hum.loop = true;
            SetLevel(0f);
        }

        /// <summary>The lift hall's or the corridor's light: on, off, flickering and burnt together with the landing's.</summary>
        public void AddHall(Light light, Renderer panel, float intensity)
        {
            hallLight = light;
            hallPanel = panel;
            hallIntensity = intensity;
            SetLevel(0f);
        }

        /// <summary>A burnt lamp: tapping it, `tries` goes until the filament catches; then it lights for `seconds`.</summary>
        public Repair MakeRepairable(int tries, float seconds)
        {
            var trigger = gameObject.AddComponent<BoxCollider>(); // reach up into the dark and find it
            trigger.isTrigger = true;
            trigger.size = new(0.6f, 0.5f, 0.6f);
            repair = gameObject.AddComponent<Repair>();
            repair.Setup(Floor, tries, () =>
            {
                Burnt = false;
                if (!LightButton.GlobalDisabled && !Breaker.IsOut) TurnOn(seconds);
            }, Sfx.BulbTap, 0.35f, 1f);
            return repair;
        }

        public void Interact(PlayerController player)
        {
            if (Usable(player)) repair.Begin(player);
        }

        /// <summary>Only a burnt one: tapping it until the filament catches.</summary>
        public bool Usable(PlayerController player) => Burnt && repair != null && !LightButton.GlobalDisabled;

        /// <summary>Starts (or restarts) the timer.</summary>
        public void TurnOn(float seconds)
        {
            if (Burnt)
            {
                relay.PlayOneShot(Sfx.RelayClick, 0.8f);
                return;
            }
            Remaining = seconds;
            Switches++;
            if (IsLit) return;
            IsLit = true;
            relay.PlayOneShot(Sfx.RelayClick, 0.8f);
            hum.Play();
            SetLevel(1f);
        }

        public void TurnOff(bool silent = false)
        {
            if (!IsLit) return;
            IsLit = false;
            Remaining = 0f;
            Switches++;
            if (!silent) relay.PlayOneShot(Sfx.RelayClick, 1f);
            hum.Stop();
            SetLevel(0f);
        }

        /// <summary>A motion sensor: on for at least `seconds` from now, without restarting a longer timer.</summary>
        public void Keep(float seconds)
        {
            if (!IsLit) TurnOn(seconds);
            else if (Remaining < seconds) Remaining = seconds;
        }

        /// <summary>Editor preview: the lamp looks lit, with no timer, relay or hum. A burnt one stays dark.</summary>
        public void ShowLit() => SetLevel(Burnt ? 0f : 1f);

        /// <summary>A short dip of the light, as if something passed the bulb.</summary>
        public void Blink(float seconds) => blink = seconds;

        /// <summary>
        /// Running shakes the building: every lit relay loses `seconds` and its bulb jolts with a rattle,
        /// so the player sees and hears what the stomping costs. The more load on the breaker, the deeper
        /// and louder the jolt: the warning before it trips.
        /// </summary>
        public static void Shake(float seconds)
        {
            if (seconds <= 0f) return;
            for (int i = 0; i < All.Count; i++) All[i].Jolt(seconds);
        }

        void Jolt(float seconds)
        {
            if (!IsLit) return;
            Remaining -= seconds;
            float strain = Breaker.Load01;
            jolt = Mathf.Lerp(0.06f, 0.16f, strain);
            joltLevel = Mathf.Lerp(0.45f, 0.05f, strain);
            relay.PlayOneShot(Sfx.RelayClick, Mathf.Lerp(0.1f, 0.5f, strain));
        }

        void Update()
        {
            if (!IsLit) return;
            Remaining -= Time.deltaTime;
            if (Remaining <= 0f)
            {
                TurnOff();
                return;
            }
            if (blink > 0f)
            {
                blink -= Time.deltaTime;
                SetLevel(0.04f);
                return;
            }
            if (jolt > 0f)
            {
                jolt -= Time.deltaTime;
                SetLevel(joltLevel);
                return;
            }

            if (Remaining < WarnSeconds)
            {
                float severity = 1f - Remaining / WarnSeconds;
                flickerTimer -= Time.deltaTime;
                if (flickerTimer <= 0f)
                {
                    flickerTimer = Random.Range(0.03f, 0.11f);
                    bool dip = Random.value < 0.2f + 0.5f * severity;
                    flickerLevel = dip ? Random.Range(0.05f, 0.45f) : Random.Range(0.8f, 1f);
                }
                SetLevel(flickerLevel);
                hum.volume = Mathf.Lerp(HumVolume, HumWarnVolume, severity);
            }
            else
            {
                SetLevel(1f);
                hum.volume = HumVolume;
            }
        }

        void SetLevel(float level)
        {
            lightSource.enabled = level > 0.01f;
            lightSource.intensity = baseIntensity * level;
            bulb.sharedMaterial = level > 0.35f ? bulbOn : bulbOff;
            if (hallLight == null) return;
            hallLight.enabled = lightSource.enabled && HallNear;
            hallLight.intensity = hallIntensity * level;
            hallPanel.sharedMaterial = bulb.sharedMaterial;
        }
    }
}
