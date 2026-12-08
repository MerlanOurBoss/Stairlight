using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// What outlives the game, in PlayerPrefs: the settings page and how far the player got.
    /// </summary>
    public static class Prefs
    {
        const string VolumeKey = "volume", LookKey = "look", InvertKey = "invertY", ReachedKey = "reached", LastKey = "last";

        static bool loaded, invertY;
        static float volume, look;

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            volume = PlayerPrefs.GetFloat(VolumeKey, 1f);
            look = PlayerPrefs.GetFloat(LookKey, 0.5f);
            invertY = PlayerPrefs.GetInt(InvertKey, 0) == 1;
        }

        /// <summary>Master volume slider, 0..1. The mix is tuned at 1.</summary>
        public static float Volume
        {
            get { Load(); return volume; }
            set
            {
                Load();
                volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(VolumeKey, volume);
                ApplyVolume();
            }
        }

        /// <summary>Look sensitivity slider, 0..1; 0.5 is the tuned speed.</summary>
        public static float Look
        {
            get { Load(); return look; }
            set
            {
                Load();
                look = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(LookKey, look);
            }
        }

        /// <summary>Multiplier on mouse and stick look: ×0.25 at the left end of the slider, ×4 at the right.</summary>
        public static float LookScale => Mathf.Pow(4f, (Look - 0.5f) * 2f);

        public static bool InvertY
        {
            get { Load(); return invertY; }
            set
            {
                Load();
                invertY = value;
                PlayerPrefs.SetInt(InvertKey, value ? 1 : 0);
            }
        }

        public static void ApplyVolume() => Mix.SetVolume("MasterVolume", Volume);

        // ---------- progress ----------

        /// <summary>How many подъезды are open, the first always.</summary>
        public static int Reached => Mathf.Max(1, PlayerPrefs.GetInt(ReachedKey, 1));

        /// <summary>The подъезд «Продолжить» opens, from 0.</summary>
        public static int Last => PlayerPrefs.GetInt(LastKey, 0);

        public static void Started(int level)
        {
            PlayerPrefs.SetInt(LastKey, level);
            PlayerPrefs.Save();
        }

        /// <summary>Home: the next подъезд opens and becomes the one to continue; after the last, the first.</summary>
        public static void Finished(int level, int count)
        {
            PlayerPrefs.SetInt(ReachedKey, Mathf.Clamp(Mathf.Max(Reached, level + 2), 1, count));
            PlayerPrefs.SetInt(LastKey, (level + 1) % count);
            PlayerPrefs.Save();
        }
    }
}
