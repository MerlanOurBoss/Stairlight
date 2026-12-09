using UnityEngine;

namespace Stairlight
{
    /// <summary>The bell push beside a neighbour's door. Rung once it only clicks: nobody answers twice.</summary>
    public class DoorBell : MonoBehaviour, IInteractable
    {
        public ApartmentDoor Door;

        public void Interact(PlayerController player) => Door.Ring();
        public bool Usable(PlayerController player) => Door.CanRing;
    }
}
