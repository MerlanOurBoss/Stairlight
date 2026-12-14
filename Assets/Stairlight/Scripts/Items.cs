using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace Stairlight
{
    /// <summary>
    /// What the player carries on the later levels (the concept's item table): matches (F), the phone's
    /// flashlight (Q) and the neighbour's keys (used at his door). Neither flame nor phone is a lamp: they show
    /// the steps, the rubbish and the button, but the creature keeps climbing. Only the stairwell lamps stop it.
    /// </summary>
    public class Items : MonoBehaviour
    {
        public const float MatchSeconds = 4f, PhoneBurst = 6f;
        const float FlameIntensity = 1.1f, BeamIntensity = 2.6f;
        const int PhoneStartPercent = 12; // a phone at 12%: the light is all it has left

        public int Matches { get; private set; }
        /// <summary>Seconds of flashlight left; it never comes back.</summary>
        public float PhoneCharge { get; private set; }
        public float PhoneCapacity { get; private set; }
        /// <summary>The flat number on the key tag; 0 = no keys (or used).</summary>
        public int KeysTo { get; private set; }
        public bool HasKeys => KeysTo > 0;
        /// <summary>Matches picked up from the panels this attempt.</summary>
        public int Found { get; private set; }
        /// <summary>Tips this shift.</summary>
        public int Tenge { get; private set; }
        /// <summary>A flame or the flashlight shows the steps: no stumbling running in the dark.</summary>
        public bool ShowsSteps => MatchLit || PhoneOn;
        /// <summary>The level gave the player anything at all (the HUD line shows only then).</summary>
        public bool Carries { get; private set; }
        /// <summary>When the inventory last changed, for the HUD line.</summary>
        public float ChangedAt { get; private set; } = -100f;
        public bool MatchLit => matchLeft > 0f;
        public bool PhoneOn => phoneLeft > 0f;

        PlayerController player;
        List<Order> orders;
        InputAction strike, torch;
        Light flame, beam;
        GameObject match, phone;
        AudioSource src;
        float matchLeft, phoneLeft, flicker = 1f, flickerTimer;
        bool hadMatches;

        public void Setup(Stairwell s, int matches, float phoneSeconds, int keysTo)
        {
            player = GetComponent<PlayerController>();
            player.Carried = this;
            Matches = matches;
            hadMatches = matches > 0;
            PhoneCharge = PhoneCapacity = Mathf.Max(0f, phoneSeconds);
            KeysTo = keysTo;
            orders = s.Orders;
            Carries = matches > 0 || phoneSeconds > 0f || keysTo > 0 || orders.Count > 0;

            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            Mix.Route(src, Bus.Player);

            var cam = player.Cam.transform;
            // The match, low on the right, held out in front.
            var m = new GameObject("Match").transform;
            m.SetParent(cam, false);
            m.localPosition = new(0.17f, -0.16f, 0.4f);
            m.localRotation = Quaternion.Euler(-15f, 0f, -12f);
            Stairwell.Shape(PrimitiveType.Cube, m, new(0f, -0.032f, 0f), new(0.005f, 0.06f, 0.005f), s.Lit(new Color(0.55f, 0.42f, 0.25f)));
            Stairwell.Shape(PrimitiveType.Cube, m, new(0f, 0.006f, 0f), new(0.011f, 0.022f, 0.011f), s.Unlit(new Color(1f, 0.72f, 0.32f)));
            flame = m.gameObject.AddComponent<Light>();
            flame.type = LightType.Point;
            flame.color = new(1f, 0.62f, 0.28f);
            flame.range = 2.6f;
            flame.shadows = LightShadows.None;
            match = m.gameObject;
            match.SetActive(false);

            // The phone, flat in the left hand, its flash pointing where you look.
            var p = new GameObject("Phone").transform;
            p.SetParent(cam, false);
            p.localPosition = new(-0.15f, -0.2f, 0.38f);
            p.localRotation = Quaternion.Euler(-35f, 10f, 0f);
            Stairwell.Shape(PrimitiveType.Cube, p, Vector3.zero, new(0.07f, 0.14f, 0.008f), s.Lit(new Color(0.05f, 0.05f, 0.055f)));
            Stairwell.Shape(PrimitiveType.Cube, p, new(0f, 0f, -0.005f), new(0.06f, 0.12f, 0.002f), s.Unlit(new Color(0.16f, 0.2f, 0.26f)));
            var b = new GameObject("Flashlight").transform;
            b.SetParent(cam, false);
            b.localPosition = new(-0.12f, -0.12f, 0.3f);
            beam = b.gameObject.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.color = new(0.9f, 0.95f, 1f);
            beam.intensity = BeamIntensity;
            beam.range = 9f;
            beam.spotAngle = 55f;
            beam.innerSpotAngle = 25f;
            beam.shadows = LightShadows.Soft;
            beam.shadowNearPlane = 0.1f;
            if (Application.isPlaying)
                beam.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier =
                    UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
            b.SetParent(p, true); // hidden together with the phone
            phone = p.gameObject;
            phone.SetActive(false);

            if (orders.Count > 0) gameObject.AddComponent<HeldParcel>().Setup(s, player, orders);

            strike = new InputAction("Match", InputActionType.Button, "<Keyboard>/f");
            strike.AddBinding("<Gamepad>/buttonWest");
            torch = new InputAction("Flashlight", InputActionType.Button, "<Keyboard>/q");
            torch.AddBinding("<Gamepad>/buttonNorth");
            strike.Enable();
            torch.Enable();
        }

        void OnDestroy()
        {
            strike?.Dispose();
            torch?.Dispose();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool free = player.CanMove && player.enabled && !GameMenu.BlocksInput;
            if (free && strike.WasPressedThisFrame()) Strike();
            if (free && torch.WasPressedThisFrame()) Torch(!PhoneOn);

            if (matchLeft > 0f)
            {
                matchLeft -= dt;
                flickerTimer -= dt;
                if (flickerTimer <= 0f)
                {
                    flickerTimer = Random.Range(0.04f, 0.12f);
                    flicker = Random.Range(0.75f, 1.1f);
                }
                float flare = 1f + 1.2f * Mathf.Clamp01(1f - (MatchSeconds - matchLeft) / 0.4f); // the head flares as it catches
                flame.intensity = FlameIntensity * flicker * flare * Mathf.Clamp01(matchLeft); // dies over the last second
                if (matchLeft <= 0f) match.SetActive(false);
            }
            if (phoneLeft > 0f)
            {
                phoneLeft -= dt;
                PhoneCharge = Mathf.Max(0f, PhoneCharge - dt);
                if (phoneLeft <= 0f || PhoneCharge <= 0f) Torch(false);
            }
        }

        void Strike()
        {
            if (Matches <= 0 || MatchLit) return;
            Matches--;
            ChangedAt = Time.time;
            matchLeft = MatchSeconds;
            match.SetActive(true);
            src.pitch = Random.Range(0.94f, 1.06f);
            src.PlayOneShot(Sfx.MatchStrike, 0.75f);
            Creature.Heard(Sfx.MatchStrike, 0.8f);
            if (GameDirector.Instance != null) GameDirector.Instance.OnNoise(MatchSeconds); // it hears the strike
        }

        void Torch(bool on)
        {
            if (PhoneCapacity <= 0f || on == PhoneOn) return;
            if (on && PhoneCharge <= 0f)
            {
                ChangedAt = Time.time; // the HUD says it is dead
                src.pitch = 1f;
                src.PlayOneShot(Sfx.ButtonClick, 0.2f); // the side button, and nothing
                return;
            }
            phoneLeft = on ? PhoneBurst : 0f;
            phone.SetActive(on);
            ChangedAt = Time.time;
            src.pitch = on ? 1.6f : 1.35f;
            src.PlayOneShot(Sfx.ButtonClick, 0.3f);
        }

        /// <summary>From a panel (found) or a tip. The first one also teaches F: the HUD line shows the key.</summary>
        public void AddMatches(int count, bool found = true)
        {
            Matches += count;
            if (found) Found += count;
            hadMatches = Carries = true;
            ChangedAt = Time.time;
        }

        /// <summary>A power bank for a minute, as a tip: seconds of flashlight.</summary>
        public void AddCharge(float seconds)
        {
            if (PhoneCapacity <= 0f) return;
            PhoneCharge += seconds;
            ChangedAt = Time.time;
        }

        public void AddTenge(int tenge)
        {
            Tenge += tenge;
            ChangedAt = Time.time;
        }

        /// <summary>Shows the HUD line again (a parcel's door is near, an order went).</summary>
        public void Remind() => ChangedAt = Time.time;

        public void UseKeys()
        {
            KeysTo = 0;
            ChangedAt = Time.time;
        }

        /// <summary>Out with the flame and the phone (caught, home, hiding).</summary>
        public void Douse()
        {
            matchLeft = phoneLeft = 0f;
            match.SetActive(false);
            phone.SetActive(false);
        }

        /// <summary>The HUD line: what is left.</summary>
        public string Describe()
        {
            var parts = new List<string>();
            if (hadMatches) parts.Add(Matches > 0 ? $"Спички: {Matches}  [F]" : "Спичек нет");
            if (PhoneCapacity > 0f)
                parts.Add(PhoneCharge > 0f ? $"Телефон: {Mathf.CeilToInt(PhoneStartPercent * PhoneCharge / PhoneCapacity)}%  [Q]" : "Телефон сел");
            if (KeysTo > 0) parts.Add($"Ключи от кв. {KeysTo}");
            var pending = orders.Where(o => o.Pending).Select(o => $"кв. {o.Number} ({o.Floor + 1} эт.)").ToList();
            if (pending.Count > 0)
            {
                var director = GameDirector.Instance;
                string mat = director == null ? "" : director.ThresholdsLeft > 0 ? $"  (у порога можно: {director.ThresholdsLeft})" : "  (только в руки)";
                parts.Add("Посылки: " + string.Join(", ", pending) + mat);
            }
            if (Tenge > 0) parts.Add($"Чаевые: {Tenge} тг");
            return string.Join("        ", parts);
        }
    }
}
