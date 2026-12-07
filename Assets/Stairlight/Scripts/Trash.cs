using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// Rubbish on a flight: bottles, a can, a bag. Easy to step round in the light; stepped on, it rattles
    /// down the stairs as loud as running, and the creature hears it.
    /// </summary>
    public class Trash : MonoBehaviour
    {
        Transform space;
        Bounds zone;
        AudioSource src;
        bool hasCan;
        int last = -1;
        bool inside;

        /// <summary>zone: where the player's feet touch it, in the space of `building`. Glass only, or a can too.</summary>
        public void Setup(Transform building, Bounds feetZone, bool can)
        {
            space = building;
            zone = feetZone;
            hasCan = can;
            src = Sfx.Make3D(gameObject, 1.5f, 25f, Bus.World);
        }

        // Picked when kicked: the editor preview builds the stairwell before any sound exists.
        AudioClip[] Takes => hasCan ? Sfx.Trash : new[] { Sfx.Trash[0], Sfx.Trash[1] };

        void Update()
        {
            var director = GameDirector.Instance;
            if (director == null || director.Player == null) return;
            bool now = zone.Contains(space.InverseTransformPoint(director.Player.transform.position));
            if (now && !inside) Kick(director);
            inside = now;
        }

        void Kick(GameDirector director)
        {
            var takes = Takes;
            Sfx.PlayVaried(src, takes, ref last, 1f);
            Creature.Heard(takes[last], 0.9f);
            director.OnNoise(); // like running
        }
    }
}
