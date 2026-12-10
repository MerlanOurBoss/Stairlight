using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// The first thing seen at light (floor 4 of 5): a shadow standing by the garbage chute on the landing above.
    /// Flat black, no light on it at all: a tall thin body, narrow sloping shoulders, arms hanging to the knees and
    /// thinning to a point, a big egg of a head on a thin neck, hung forward. The head slowly turns after the player.
    /// Never explained. Gone by the next light, when the player comes close, or once they look away after a good look.
    /// </summary>
    public class Silhouette : MonoBehaviour
    {
        const float LookAngle = 30f, SeenSeconds = 0.6f, VanishDistance = 2.3f;
        const float TurnSpeed = 16f, MaxTurn = 70f, StartTurn = 45f; // degrees: it begins looking aside, then finds you
        const int IgnoreRaycastLayer = 2;

        PlayerController player;
        TimedLamp lamp;
        Transform neck;
        int switches;
        float seen, yaw;

        public static Silhouette Build(Stairwell s)
        {
            var root = new GameObject("Silhouette").transform;
            var black = s.Mat(null, 0f, Color.black, true); // unlit: a hole in the picture, not a dark man
            // Metres from its feet; +z faces whoever comes up the flight. 2.3 m tall.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 hip = new(side * 0.075f, 0.93f, 0f), knee = new(side * 0.08f, 0.5f, 0.03f), ankle = new(side * 0.08f, 0.06f, -0.01f);
                Limb(root, hip, knee, 0.13f, 0.085f, black);
                Limb(root, knee, ankle, 0.085f, 0.06f, black);
                Limb(root, ankle, ankle + new Vector3(0f, -0.03f, 0.12f), 0.06f, 0.045f, black);
            }
            Blob(root, new(0f, 0.96f, 0f), new(0.27f, 0.24f, 0.17f), black);                    // hips
            Capsule(root, new(0f, 1f, 0f), new(0f, 1.36f, 0.01f), 0.22f, 0.15f, black);          // waist
            Capsule(root, new(0f, 1.3f, 0.01f), new(0f, 1.66f, 0.03f), 0.33f, 0.19f, black);     // chest: its top makes the sloping shoulders
            for (int side = -1; side <= 1; side += 2)
            {
                float forward = side > 0 ? 0.07f : 0f; // one arm hangs a little forward
                Vector3 shoulder = new(side * 0.15f, 1.68f, 0.03f), elbow = new(side * 0.2f, 1.18f, 0.03f + forward);
                Vector3 wrist = new(side * 0.2f, 0.71f, 0.06f + forward * 1.6f);
                Blob(root, shoulder + new Vector3(side * -0.02f, 0f, 0f), new(0.11f, 0.1f, 0.11f), black);
                Limb(root, shoulder, elbow, 0.078f, 0.06f, black);
                Limb(root, elbow, wrist, 0.06f, 0.048f, black);
                Vector3 palm = wrist + new Vector3(0f, -0.13f, 0.015f);
                Capsule(root, wrist, palm, 0.06f, 0.03f, black);                                                      // a flat hand
                Capsule(root, palm + new Vector3(0f, 0.04f, 0f), wrist + new Vector3(side * -0.005f, -0.31f, 0.035f), 0.04f, 0.022f, black); // fingers to a point
            }

            // The neck pivots at the shoulders: the turn after the player happens here.
            var neck = new GameObject("Neck").transform;
            neck.SetParent(root, false);
            neck.localPosition = new(0f, 1.76f, 0.03f);
            Limb(neck, Vector3.zero, new(0f, 0.2f, 0.05f), 0.08f, 0.07f, black);
            Blob(neck, new(0f, 0.34f, 0.08f), new(0.24f, 0.33f, 0.26f), black).localRotation = Quaternion.Euler(12f, 0f, -6f);

            root.gameObject.SetActive(false);
            var silhouette = root.gameObject.AddComponent<Silhouette>();
            silhouette.neck = neck;
            return silhouette;
        }

        /// <summary>A cylinder from `a` to `b` with a ball at each end (`wa`, `wb` across), so the joints stay round and whole.</summary>
        static void Limb(Transform parent, Vector3 a, Vector3 b, float wa, float wb, Material mat)
        {
            Vector3 d = b - a;
            float w = (wa + wb) * 0.5f;
            Stairwell.Shape(PrimitiveType.Cylinder, parent, (a + b) * 0.5f, new(w, d.magnitude * 0.5f, w), mat, true)
                .localRotation = Quaternion.FromToRotation(Vector3.up, d);
            Stairwell.Shape(PrimitiveType.Sphere, parent, a, Vector3.one * wa, mat, true);
            Stairwell.Shape(PrimitiveType.Sphere, parent, b, Vector3.one * wb, mat, true);
        }

        /// <summary>A capsule from `a` to `b`, `width` across and `depth` front to back: rounded ends, for the trunk and hands.</summary>
        static void Capsule(Transform parent, Vector3 a, Vector3 b, float width, float depth, Material mat)
        {
            Vector3 d = b - a;
            Stairwell.Shape(PrimitiveType.Capsule, parent, (a + b) * 0.5f, new(width, (d.magnitude + width) * 0.5f, depth), mat, true)
                .localRotation = Quaternion.FromToRotation(Vector3.up, d);
        }

        static Transform Blob(Transform parent, Vector3 pos, Vector3 size, Material mat) =>
            Stairwell.Shape(PrimitiveType.Sphere, parent, pos, size, mat, true);

        public void Show(Vector3 position, Quaternion rotation, TimedLamp landingLamp, PlayerController watcher)
        {
            transform.SetPositionAndRotation(position, rotation);
            lamp = landingLamp;
            player = watcher;
            switches = TimedLamp.Switches;
            seen = 0f;
            yaw = StartTurn;
            neck.localRotation = Quaternion.Euler(0f, yaw, 0f);
            gameObject.SetActive(true);
        }

        void Update()
        {
            if (TimedLamp.Switches != switches)
            {
                Vanish();
                return;
            }
            var cam = player.Cam.transform;
            Vector3 chest = transform.position + Vector3.up * 1.45f;
            if (Vector3.Distance(cam.position, chest) < VanishDistance)
            {
                lamp.Blink(0.15f); // gone in the dip, never in plain sight
                Vanish();
                return;
            }
            // The head comes round after you, slower than you would turn yours.
            Vector3 local = transform.InverseTransformPoint(cam.position);
            float want = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -MaxTurn, MaxTurn);
            yaw = Mathf.MoveTowardsAngle(yaw, want, TurnSpeed * Time.deltaTime);
            neck.localRotation = Quaternion.Euler(0f, yaw, 0f);

            bool inView = Vector3.Angle(cam.forward, chest - cam.position) < LookAngle
                          && !Physics.Linecast(cam.position, chest, ~(1 << IgnoreRaycastLayer), QueryTriggerInteraction.Ignore);
            if (inView) seen += Time.deltaTime;
            else if (seen > SeenSeconds) Vanish();
        }

        void Vanish() => gameObject.SetActive(false);
    }
}
