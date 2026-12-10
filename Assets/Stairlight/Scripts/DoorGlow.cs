using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// The warm light from behind the last door of the night breathes slowly, so from the flight below it reads
    /// as the place to go and not as one more lamp. It is not a <see cref="TimedLamp"/>: it never holds the creature.
    /// </summary>
    public class DoorGlow : MonoBehaviour
    {
        const float Period = 3.2f, Depth = 0.3f;

        Light glow;
        float full, phase;

        public void Setup(Light light)
        {
            glow = light;
            full = light.intensity;
            phase = Random.value * Period;
        }

        void Update()
        {
            if (glow == null) return;
            float breath = 0.5f + 0.5f * Mathf.Sin((Time.time + phase) * Mathf.PI * 2f / Period);
            glow.intensity = full * (1f - Depth * breath);
        }
    }
}
