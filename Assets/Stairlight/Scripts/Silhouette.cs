using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// The first thing seen at light (floor 4 of 5): a tall figure by the garbage chute on the landing
    /// above. Never explained. Gone by the next light, when the player comes close, or once they look
    /// away after a good look.
    /// </summary>
    public class Silhouette : MonoBehaviour
    {
        const float LookAngle = 30f, SeenSeconds = 0.6f, VanishDistance = 2.3f;
        const int IgnoreRaycastLayer = 2;

        PlayerController player;
        TimedLamp lamp;
        int switches;
        float seen;

        public static Silhouette Build(Stairwell s)
        {
            var root = new GameObject("Silhouette").transform;
            var dark = s.Lit(new Color(0.012f, 0.012f, 0.012f));
            Stairwell.Shape(PrimitiveType.Capsule, root, new(0f, 1.2f, 0f), new(0.42f, 0.48f, 0.26f), dark, true);      // torso
            Stairwell.Shape(PrimitiveType.Capsule, root, new(-0.1f, 0.42f, 0f), new(0.14f, 0.42f, 0.14f), dark, true);  // legs
            Stairwell.Shape(PrimitiveType.Capsule, root, new(0.1f, 0.42f, 0f), new(0.14f, 0.42f, 0.14f), dark, true);
            Stairwell.Shape(PrimitiveType.Sphere, root, new(0f, 1.82f, 0.06f), new(0.22f, 0.26f, 0.22f), dark, true);   // head, hung forward
            Stairwell.Shape(PrimitiveType.Capsule, root, new(-0.27f, 1.05f, 0.02f), new(0.09f, 0.45f, 0.09f), dark, true) // arms to the knees
                .localRotation = Quaternion.Euler(0f, 0f, -4f);
            Stairwell.Shape(PrimitiveType.Capsule, root, new(0.27f, 1.05f, 0.02f), new(0.09f, 0.45f, 0.09f), dark, true)
                .localRotation = Quaternion.Euler(0f, 0f, 4f);
            root.gameObject.SetActive(false);
            return root.gameObject.AddComponent<Silhouette>();
        }

        public void Show(Vector3 position, Quaternion rotation, TimedLamp landingLamp, PlayerController watcher)
        {
            transform.SetPositionAndRotation(position, rotation);
            lamp = landingLamp;
            player = watcher;
            switches = TimedLamp.Switches;
            seen = 0f;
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
            Vector3 chest = transform.position + Vector3.up * 1.3f;
            if (Vector3.Distance(cam.position, chest) < VanishDistance)
            {
                lamp.Blink(0.15f); // gone in the dip, never in plain sight
                Vanish();
                return;
            }
            bool inView = Vector3.Angle(cam.forward, chest - cam.position) < LookAngle
                          && !Physics.Linecast(cam.position, chest, ~(1 << IgnoreRaycastLayer), QueryTriggerInteraction.Ignore);
            if (inView) seen += Time.deltaTime;
            else if (seen > SeenSeconds) Vanish();
        }

        void Vanish() => gameObject.SetActive(false);
    }
}
