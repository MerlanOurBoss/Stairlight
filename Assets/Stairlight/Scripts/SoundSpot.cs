using UnityEngine;

namespace Stairlight
{
    /// <summary>A fixed 3D sound in the building: a loop, or varied one-shots at random intervals.</summary>
    public class SoundSpot : MonoBehaviour
    {
        AudioSource src;
        AudioClip[] takes;
        float volume, minGap, maxGap, timer;
        int last = -1;

        public static SoundSpot Create(Transform parent, Vector3 position, string name, float maxDistance, float volume,
                                       AudioClip loop = null, AudioClip[] takes = null, float minGap = 0f, float maxGap = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.position = position;
            var spot = go.AddComponent<SoundSpot>();
            spot.src = Sfx.Make3D(go, 0.5f, maxDistance, Bus.World);
            spot.src.rolloffMode = AudioRolloffMode.Linear; // silent beyond maxDistance: a floor or two at most
            spot.takes = takes;
            spot.volume = volume;
            spot.minGap = minGap;
            spot.maxGap = maxGap;
            spot.timer = Random.Range(minGap, maxGap) * 0.5f;
            if (takes != null) spot.src.clip = takes[0]; // never played; a filter on a source without a clip logs a warning
            if (loop != null)
            {
                spot.src.clip = loop;
                spot.src.loop = true;
                spot.src.volume = volume;
                spot.src.timeSamples = Random.Range(0, loop.samples);
                spot.src.Play();
            }
            return spot;
        }

        void Update()
        {
            if (takes == null) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = Random.Range(minGap, maxGap);
            Sfx.PlayVaried(src, takes, ref last, volume);
        }
    }
}
