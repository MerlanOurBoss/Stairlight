using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// What outlives the game, in PlayerPrefs: the settings page, how far the player got, and the courier's wallet.
    /// </summary>
    public static class Prefs
    {
        const string VolumeKey = "volume", LookKey = "look", InvertKey = "invertY", ReachedKey = "reached", LastKey = "last";
        const string WalletKey = "wallet", StockMatchesKey = "stockMatches", StockChargeKey = "stockCharge";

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

        // ---------- the courier's wallet ----------

        /// <summary>Tips kept from attempt to attempt, failed ones too, in tenge.</summary>
        public static int Wallet => PlayerPrefs.GetInt(WalletKey, 0);
        /// <summary>Bought at the kiosk and not yet used: they go into the next attempt.</summary>
        public static int StockMatches => PlayerPrefs.GetInt(StockMatchesKey, 0);
        public static float StockCharge => PlayerPrefs.GetFloat(StockChargeKey, 0f);

        public static void AddTenge(int tenge)
        {
            PlayerPrefs.SetInt(WalletKey, Mathf.Max(0, Wallet + tenge));
            PlayerPrefs.Save();
        }

        /// <summary>The kiosk: pays `price` from the wallet for matches or seconds of charge. False if it is short.</summary>
        public static bool Buy(int price, int matches, float charge)
        {
            if (Wallet < price) return false;
            PlayerPrefs.SetInt(WalletKey, Wallet - price);
            SetStock(StockMatches + matches, StockCharge + charge);
            return true;
        }

        public static void SetStock(int matches, float charge)
        {
            PlayerPrefs.SetInt(StockMatchesKey, Mathf.Max(0, matches));
            PlayerPrefs.SetFloat(StockChargeKey, Mathf.Max(0f, charge));
            PlayerPrefs.Save();
        }

        // ---------- the morning and the shifts ----------

        const string EndingKey = "endingSeen", DayKey = "shiftDay", DayAddressesKey = "shiftDayAddresses", DayTipsKey = "shiftDayTips",
                     BestAddressesKey = "shiftBestAddresses", BestTipsKey = "shiftBestTips";

        /// <summary>The player walked out into the morning: the «Смена» mode is open, and «Утро» in the list.</summary>
        public static bool EndingSeen
        {
            get => PlayerPrefs.GetInt(EndingKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(EndingKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>The best of today's shift (by its date seed), or zeros if it has not been played today.</summary>
        public static (int addresses, int tips) DayBest(int day) =>
            PlayerPrefs.GetInt(DayKey, 0) == day ? (PlayerPrefs.GetInt(DayAddressesKey, 0), PlayerPrefs.GetInt(DayTipsKey, 0)) : (0, 0);

        /// <summary>The best of any random shift.</summary>
        public static (int addresses, int tips) ShiftBest => (PlayerPrefs.GetInt(BestAddressesKey, 0), PlayerPrefs.GetInt(BestTipsKey, 0));

        /// <summary>A shift ended: true if it beat the record it plays for (more addresses; equal ones, more tips).</summary>
        public static bool RecordShift(bool daily, int day, int addresses, int tips)
        {
            var best = daily ? DayBest(day) : ShiftBest;
            bool better = addresses > best.addresses || addresses == best.addresses && tips > best.tips;
            if (!better) return false;
            if (daily)
            {
                PlayerPrefs.SetInt(DayKey, day);
                PlayerPrefs.SetInt(DayAddressesKey, addresses);
                PlayerPrefs.SetInt(DayTipsKey, tips);
            }
            else
            {
                PlayerPrefs.SetInt(BestAddressesKey, addresses);
                PlayerPrefs.SetInt(BestTipsKey, tips);
            }
            PlayerPrefs.Save();
            return true;
        }
    }
}
