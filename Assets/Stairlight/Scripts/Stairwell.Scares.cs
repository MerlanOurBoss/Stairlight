using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Stairlight
{
    /// <summary>What the scares (<see cref="Scares"/>) and the morning change on a built подъезд.</summary>
    public partial class Stairwell
    {
        /// <summary>The street door, seen from inside (stairwell axes): where the morning lets you out.</summary>
        public Transform ExitDoor { get; private set; }

        bool dawn;

        /// <summary>The material of a dark peephole: nobody's light behind it, or somebody's eye.</summary>
        public Material PeepholeShut => Mat(null, 0f, PeepholeDark, false, 0f, DecalBias);

        /// <summary>The lens of a flat's peephole.</summary>
        public static Renderer PeepholeOf(ApartmentDoor door)
        {
            var t = door.Hinge.Find("Peephole");
            return t != null ? t.GetComponent<Renderer>() : null;
        }

        /// <summary>
        /// Morning: grey light at the windows instead of the street lamp, a pale sky, the lamps in the yard out.
        /// The landing lamps work as at night.
        /// </summary>
        public void Dawn(Color sky)
        {
            dawn = true;
            foreach (var (light, _) in windowLights) light.enabled = false;
            var yard = transform.Find("Yard");
            if (yard != null)
                foreach (var r in yard.GetComponentsInChildren<Renderer>())
                {
                    if (r.name == "Sky") r.sharedMaterial = Mat(null, 0f, sky, true, 0f, 0f, false);
                    else if (r.name == "Lamp_Bulb") r.sharedMaterial = Mat(null, 0f, new Color(0.2f, 0.2f, 0.2f), true, 0f, 0f, false);
                    else if (r.name is "Lamp_Glow" or "Lamp_Pool") r.enabled = false;
                }
            foreach (var light in GetComponentsInChildren<Light>(true))
                switch (light.name)
                {
                    case "WindowLight": // the day through dirty glass: cold, brighter, reaching further
                        light.color = new Color(0.78f, 0.82f, 0.9f);
                        light.intensity = WindowIntensity * 5f;
                        light.range = 5f;
                        break;
                    case "StreetSpill":
                        light.color = new Color(0.75f, 0.8f, 0.9f);
                        light.intensity *= 2f;
                        break;
                }
        }

        // ---------- the door on the wrong floor (Свой дом) ----------

        sealed class Disguised
        {
            public Material Leaf, Roll, Lens, Opening;
            public Transform Figures, Copy;
            public GameObject Gap, Glow;
            public readonly List<GameObject> Hidden = new();
        }

        readonly Dictionary<ApartmentDoor, Disguised> disguised = new();

        /// <summary>
        /// `door` dressed as the home door: its dermantin and padding, the home number on its plate, the flat's light
        /// in its peephole, round its leaf and under it. Undone by <see cref="Undisguise"/>, which puts back every piece.
        /// </summary>
        public void Disguise(ApartmentDoor door)
        {
            if (disguised.ContainsKey(door) || HomeDoor == null) return;
            var d = new Disguised();
            var hinge = door.Hinge;
            var leaf = hinge.Find("Leaf").GetComponent<Renderer>();
            d.Leaf = leaf.sharedMaterial;
            leaf.sharedMaterial = HomeDoor.Hinge.Find("Leaf").GetComponent<Renderer>().sharedMaterial;
            var padding = Lit(Scale(HomeDoorColor, 0.85f));
            foreach (Transform c in hinge)
                if (c.name == "Roll")
                {
                    var r = c.GetComponent<Renderer>();
                    d.Roll ??= r.sharedMaterial;
                    r.sharedMaterial = padding;
                }
            var lens = PeepholeOf(door);
            d.Lens = lens.sharedMaterial;
            lens.sharedMaterial = Mat(null, 0f, HomeGlow, true, 0f, DecalBias);

            // The number: the home's own figures, copied onto this plate; this door's are hidden meanwhile.
            d.Figures = hinge.Find("Number/Figures");
            var home = HomeDoor.Hinge.Find("Number/Figures");
            if (d.Figures != null && home != null)
            {
                d.Copy = Instantiate(home, d.Figures.parent, false);
                d.Copy.name = "Figures_Home";
                d.Figures.gameObject.SetActive(false);
            }

            var opening = door.transform.Find("Opening").GetComponent<Renderer>();
            d.Opening = opening.sharedMaterial;
            opening.sharedMaterial = Mat(null, 0f, HomeGlow, true, 0f, DecalBias);
            var gap = door.transform.Find("LightGap");
            if (gap != null)
            {
                d.Gap = gap.gameObject;
                gap.gameObject.SetActive(false);
            }
            foreach (Transform c in door.transform) // the home door has no bell
                if (c.name is "Bell" or "Bell_Push" && c.gameObject.activeSelf)
                {
                    c.gameObject.SetActive(false);
                    d.Hidden.Add(c.gameObject);
                }
            int before = door.transform.childCount;
            HomeLight(door.transform);
            d.Glow = new GameObject("Disguise_Light");
            d.Glow.transform.SetParent(door.transform, false);
            // HomeLight added its strip and its light as the last children: keep them together to drop at once.
            for (int i = door.transform.childCount - 2; i >= before; i--) door.transform.GetChild(i).SetParent(d.Glow.transform, true);
            disguised[door] = d;
        }

        /// <summary>The door as it was built: nothing of the home door left on it.</summary>
        public void Undisguise(ApartmentDoor door)
        {
            if (!disguised.TryGetValue(door, out var d)) return;
            disguised.Remove(door);
            var hinge = door.Hinge;
            hinge.Find("Leaf").GetComponent<Renderer>().sharedMaterial = d.Leaf;
            foreach (Transform c in hinge)
                if (c.name == "Roll") c.GetComponent<Renderer>().sharedMaterial = d.Roll;
            PeepholeOf(door).sharedMaterial = d.Lens;
            if (d.Copy != null) Destroy(d.Copy.gameObject);
            if (d.Figures != null) d.Figures.gameObject.SetActive(true);
            door.transform.Find("Opening").GetComponent<Renderer>().sharedMaterial = d.Opening;
            if (d.Gap != null) d.Gap.SetActive(true);
            foreach (var go in d.Hidden) go.SetActive(true);
            var glow = door.GetComponent<DoorGlow>();
            if (glow != null) Destroy(glow);
            Destroy(d.Glow);
        }

        /// <summary>The doors a scare may use: not the home, not a parcel's, not the keys', none with a sound behind it.</summary>
        public IEnumerable<ApartmentDoor> PlainDoors =>
            AllDoors.Where(d => !d.IsHome && d.Order == null && !d.Keyed && !sounding.Contains(d));
    }
}
