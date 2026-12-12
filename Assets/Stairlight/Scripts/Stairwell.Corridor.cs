using System.Collections.Generic;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// How a floor lies. Most подъезды: four flats round the landing. The общага (Level.Corridor): the landing runs on
    /// into a corridor with three rooms on each side and a blank end wall; the light button and the floor's number are
    /// on the wall by the stairs up, the number again at the far end. With a lift (Level.Elevator) it is three flats and
    /// a lift hall, see Stairwell.Lift.cs.
    /// </summary>
    public partial class Stairwell
    {
        /// <summary>The corridor, stairwell z: its first pair of doors, the step to the next pair, its end wall.</summary>
        const float CorridorDoorZ = 0.5f, CorridorDoorStep = 1.2f, CorridorEnd = -2.6f;
        const int CorridorPairs = 3;

        /// <summary>The общага's floors. A lift hall has the same place, so the lift wins.</summary>
        bool Dorm => Building.Corridor && !Building.Elevator;
        /// <summary>Flats on a floor as the numbers count them (the lift takes one of the four).</summary>
        public int DoorsPerFloor => Dorm ? CorridorPairs * 2 : 4;
        /// <summary>The home door's slot on the top floor: the back wall's, or the last one down the corridor.</summary>
        public int HomeSlot => Dorm ? DoorsPerFloor - 1 : 1;
        public int FloorOf(int doorNumber) => (doorNumber - 1) / DoorsPerFloor;
        public int SlotOf(int doorNumber) => (doorNumber - 1) % DoorsPerFloor;

        /// <summary>The wall farthest from the stairs, stairwell z: the lift hall's, the corridor's end, or the landing's own.</summary>
        float BackZ => Building.Elevator ? -(HallWall + HallDepth) : Dorm ? CorridorEnd : 0f;
        /// <summary>The middle of what lies past the landing (the lift hall, the corridor): its light, its sensor.</summary>
        float HallZ => Building.Elevator ? -HallWall - HallDepth * 0.5f : BackZ * 0.5f;

        /// <summary>Where a floor's doors stand, by slot, and which way out of the wall they look.</summary>
        (Vector3 pos, Vector3 normal)[] DoorSlots(float y0)
        {
            if (Dorm)
            {
                var rooms = new (Vector3, Vector3)[DoorsPerFloor];
                for (int i = 0; i < rooms.Length; i++) // pairs from the stairs on: odd numbers on one side, even on the other
                {
                    bool odd = i % 2 == 0;
                    rooms[i] = (new(odd ? 0f : Width, y0, CorridorDoorZ - i / 2 * CorridorDoorStep), odd ? Vector3.right : Vector3.left);
                }
                return rooms;
            }
            return new[]
            {
                (new Vector3(0.62f, y0, 0f), Vector3.forward), // the lift's slot where there is one (LiftSlot)
                Building.Elevator ? (new(Width / 2, y0, BackZ), Vector3.forward) : (new Vector3(Width - 0.62f, y0, 0f), Vector3.forward),
                (new(0f, y0, LandingDepth * 0.5f), Vector3.right),
                (new(Width, y0, LandingDepth * 0.5f), Vector3.left),
            };
        }

        /// <summary>
        /// The wall the light button and the floor's number hang on, the point at floor level under them, and the way
        /// out of the wall: the back wall; beside the lift hall's doorway; in the общага by the flight up.
        /// </summary>
        (Vector3 pos, Vector3 normal) SwitchWall(float y0) =>
            Dorm ? (new(Width, y0, (CorridorDoorZ + OpeningHalf + CasingWidth + LandingDepth) * 0.5f), Vector3.left)
                 : (new(Building.Elevator ? HallX0 / 2 : Width / 2, y0, 0f), Vector3.forward);

        /// <summary>The corridor's walls past the landing, and the basement's end wall, which stays under the landing.</summary>
        void CorridorSkin(MeshParts m, MeshParts back, List<Band> landings, float bottom, float top)
        {
            var aboveGround = new List<Vector2> { new(0f, top) };
            SkinStretch(m, back, Vector3.zero, Vector3.right, Vector3.forward, 0f, Width, landings, bottom, top, aboveGround);
            SkinStretch(m, back, new(0f, 0f, BackZ), Vector3.right, Vector3.forward, 0f, Width, landings, 0f, top);
            SkinStretch(m, back, Vector3.zero, Vector3.forward, Vector3.right, BackZ, 0f, landings, 0f, top);
            SkinStretch(m, back, new(Width, 0f, 0f), Vector3.forward, Vector3.left, BackZ, 0f, landings, 0f, top);
        }
    }
}
