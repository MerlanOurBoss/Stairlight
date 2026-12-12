using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// The street door's exit button and handle, in the morning only (the director adds it): E buzzes the maglock
    /// open and lets the day in. At night the door stays what it was: the way you came in.
    /// </summary>
    public class StreetExit : MonoBehaviour, IInteractable
    {
        AudioSource src;
        bool used;

        /// <summary>A reach for E over the button and the handle, on the street door (stairwell axes, inside is −z).</summary>
        public static StreetExit Add(Transform door)
        {
            var go = new GameObject("Exit");
            go.transform.SetParent(door, false);
            var reach = go.AddComponent<BoxCollider>();
            reach.isTrigger = true;
            reach.center = new(0.5f, 1.15f, -0.1f); // the latch edge and the button by it: E is drawn between them
            reach.size = new(0.9f, 0.8f, 0.2f);
            var exit = go.AddComponent<StreetExit>();
            exit.src = Sfx.Make3D(go, 1f, 15f, Bus.World);
            return exit;
        }

        public bool Usable(PlayerController player) => !used && GameDirector.Instance != null;

        public void Interact(PlayerController player)
        {
            if (!Usable(player)) return;
            used = true;
            src.PlayOneShot(Sfx.ButtonClick, 0.7f);
            src.PlayOneShot(Sfx.ExitBuzz, 0.9f);
            GameDirector.Instance.OnLeftBuilding();
        }
    }
}
