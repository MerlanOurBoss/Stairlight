using System.Collections.Generic;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// The parcel for the nearest door, held low in front of you: cardboard, tape and the flat number on the
    /// label. It goes down while the hands are busy (a panel, a fuse, a gate, a fall) and comes back up; the rest
    /// ride in the bag. Handed over, it goes forward into the door; left, it waits on the mat (see <see cref="Order"/>).
    /// </summary>
    public class HeldParcel : MonoBehaviour
    {
        public const float Width = 0.26f, Height = 0.11f, Depth = 0.18f;
        const float RaiseSeconds = 0.45f, LowerSeconds = 0.3f, GiveSeconds = 0.5f, BagSeconds = 0.9f;
        static readonly Vector3 Held = new(0.03f, -0.34f, 0.48f), Lowered = new(0.03f, -0.62f, 0.42f), Given = new(0.03f, -0.22f, 0.85f);
        static readonly Color Cardboard = new(0.5f, 0.36f, 0.22f), Tape = new(0.64f, 0.52f, 0.34f);

        PlayerController player;
        List<Order> orders;
        readonly Dictionary<Order, GameObject> boxes = new();
        Transform holder;
        Order held;
        float up, give = -1f, empty;
        Vector3 giveFrom;

        /// <summary>A parcel standing on its bottom face at the parent's origin.</summary>
        public static Transform Build(Stairwell s, Transform parent, int flat)
        {
            var t = new GameObject("Parcel").transform;
            t.SetParent(parent, false);
            Stairwell.Shape(PrimitiveType.Cube, t, new(0f, Height / 2f, 0f), new(Width, Height, Depth), s.Lit(Cardboard));
            Stairwell.Shape(PrimitiveType.Cube, t, new(0f, Height / 2f, 0f), new(0.05f, Height + 0.004f, Depth + 0.004f), s.Lit(Tape));
            Stairwell.Shape(PrimitiveType.Quad, t, new(0.078f, Height + 0.001f, 0.01f), new(0.1f, 0.043f, 1f), s.Mat(PixelArt.ParcelLabel(flat)))
                .localRotation = Quaternion.Euler(90f, 0f, 0f); // on the lid, reading away from you
            return t;
        }

        public void Setup(Stairwell s, PlayerController p, List<Order> list)
        {
            player = p;
            orders = list;
            holder = new GameObject("HeldParcel").transform;
            holder.SetParent(p.Cam.transform, false);
            holder.localRotation = Quaternion.Euler(-28f, -6f, 2f); // lid tipped up to the eyes
            foreach (var o in orders)
            {
                var box = Build(s, holder, o.Number);
                box.localPosition = new(0f, -Height / 2f, 0f); // the holder is the parcel's middle
                box.gameObject.SetActive(false);
                boxes[o] = box.gameObject;
            }
            Place();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (give >= 0f) // into the resident's hands, through the gap
            {
                give += dt / GiveSeconds;
                holder.localPosition = Vector3.Lerp(giveFrom, Given, Mathf.SmoothStep(0f, 1f, give));
                if (give >= 1f)
                {
                    give = -1f;
                    Empty();
                }
                return;
            }
            if (held != null && !held.Pending)
            {
                if (held.Status == Order.State.Handed && up > 0.5f)
                {
                    give = 0f;
                    giveFrom = holder.localPosition;
                    return;
                }
                Empty(); // on the mat, or back in the bag
            }
            if (empty > 0f) // a moment before the next one comes out of the bag
            {
                empty -= dt;
                return;
            }

            var director = GameDirector.Instance;
            bool free = director != null && director.Current == GameDirector.Phase.Playing
                        && !player.IsRummaging && !player.IsBusy && !player.IsTripped;
            var next = Nearest();
            if (next != held && up <= 0f) Show(next); // boxes change out of sight
            float target = free && held != null && next == held ? 1f : 0f;
            up = Mathf.MoveTowards(up, target, dt / (target > up ? RaiseSeconds : LowerSeconds));
            Place();
        }

        void Empty()
        {
            Show(null);
            up = 0f;
            empty = BagSeconds;
            Place();
        }

        void Place() => holder.localPosition = Vector3.Lerp(Lowered, Held, Mathf.SmoothStep(0f, 1f, up));

        void Show(Order o)
        {
            if (held != null) boxes[held].SetActive(false);
            held = o;
            if (held != null) boxes[held].SetActive(true);
        }

        /// <summary>The pending parcel whose door is closest, a floor counting triple; the one in hand keeps a margin.</summary>
        Order Nearest()
        {
            Order best = null;
            float bestScore = float.MaxValue;
            Vector3 p = player.transform.position;
            foreach (var o in orders)
            {
                if (!o.Pending) continue;
                Vector3 d = o.Door.transform.position - p;
                float score = Mathf.Abs(d.y) * 3f + new Vector2(d.x, d.z).magnitude - (o == held ? 2f : 0f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = o;
                }
            }
            return best;
        }
    }
}
