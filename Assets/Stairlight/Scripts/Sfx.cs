using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// Placeholder sounds synthesized at startup, so the grey prototype needs no audio assets.
    /// Swap these for recorded clips during the sound week.
    /// </summary>
    public static class Sfx
    {
        public static AudioClip RelayClick, ButtonClick, LampHum, RoomTone, Breath, DoorLocked, DoorSlam, TvLoop;
        public static AudioClip MatchStrike, DoorBell, Keys, BreakerTrip, Matchbox, PanelDoor, BulbTap, GateDrag, GateBolt, GateBreak, Sniff;
        public static AudioClip[] PlayerSteps, CreatureSteps, Creaks, DogBarks, Quarrels, Drips, PlayerBreaths, Trash, Rummage, GateRattle, GateHits, CreatureRush;
        // The lift, the scares, the morning. Built last: the takes above stay the same.
        public static AudioClip LiftHum, LiftDoors, LiftBang, LiftStop, PeepholeCover, KnockInside, ExitBuzz, Traffic;
        public static AudioClip[] Coughs, Crows;

        const int Rate = 44100;
        const float TwoPi = Mathf.PI * 2f;
        static System.Random rng;

        public static void Init()
        {
            if (RelayClick != null) return; // already built (Unity null check also catches destroyed clips)
            rng = new System.Random(7);

            RelayClick = BuildRelayClick();
            ButtonClick = BuildButtonClick();
            LampHum = BuildHum();
            RoomTone = BuildRoomTone();
            Breath = BuildBreath();
            DoorLocked = BuildDoorLocked();
            DoorSlam = BuildDoorSlam();
            PlayerSteps = new AudioClip[4];
            for (int i = 0; i < PlayerSteps.Length; i++) PlayerSteps[i] = BuildPlayerStep(i);
            CreatureSteps = new AudioClip[3];
            for (int i = 0; i < CreatureSteps.Length; i++) CreatureSteps[i] = BuildCreatureStep(i);
            Creaks = new AudioClip[3];
            for (int i = 0; i < Creaks.Length; i++) Creaks[i] = BuildCreak(i, R(0.5f, 0.9f));

            TvLoop = BuildTv();
            DogBarks = new AudioClip[3];
            for (int i = 0; i < DogBarks.Length; i++) DogBarks[i] = BuildDog(i);
            Quarrels = new AudioClip[2];
            for (int i = 0; i < Quarrels.Length; i++) Quarrels[i] = BuildQuarrel(i);
            Drips = new AudioClip[4];
            for (int i = 0; i < Drips.Length; i++) Drips[i] = BuildDrip(i);
            PlayerBreaths = new AudioClip[3];
            for (int i = 0; i < PlayerBreaths.Length; i++) PlayerBreaths[i] = BuildPlayerBreath(i);

            MatchStrike = BuildMatchStrike();
            DoorBell = BuildDoorBell();
            Keys = BuildKeys();
            BreakerTrip = BuildBreakerTrip();
            Trash = new[] { BuildBottles(0), BuildBottles(1), BuildCan() };
            Rummage = new AudioClip[3];
            for (int i = 0; i < Rummage.Length; i++) Rummage[i] = BuildRummage(i);
            Matchbox = BuildMatchbox();
            PanelDoor = BuildPanelDoor();
            BulbTap = BuildBulbTap();
            GateDrag = BuildGateDrag();
            GateBolt = BuildGateBolt();
            GateRattle = new AudioClip[3];
            for (int i = 0; i < GateRattle.Length; i++) GateRattle[i] = BuildGateRattle(i);
            GateBreak = BuildGateBreak();
            GateHits = new AudioClip[3]; // last: built after the rest, so their takes stay the same
            for (int i = 0; i < GateHits.Length; i++) GateHits[i] = BuildGateHit(i);
            CreatureRush = new AudioClip[3];
            for (int i = 0; i < CreatureRush.Length; i++) CreatureRush[i] = BuildCreatureRush(i);
            Sniff = BuildSniff();

            LiftHum = BuildLiftHum();
            LiftDoors = BuildLiftDoors();
            LiftBang = BuildLiftBang();
            LiftStop = BuildLiftStop();
            PeepholeCover = BuildPeepholeCover();
            KnockInside = BuildKnockInside();
            ExitBuzz = BuildExitBuzz();
            Traffic = BuildTraffic();
            Coughs = new AudioClip[2];
            for (int i = 0; i < Coughs.Length; i++) Coughs[i] = BuildCough(i);
            Crows = new AudioClip[2];
            for (int i = 0; i < Crows.Length; i++) Crows[i] = BuildCrow(i);
        }

        public static AudioSource Make3D(GameObject go, float minDistance, float maxDistance, Bus bus)
        {
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = minDistance;
            s.maxDistance = maxDistance;
            Mix.Route(s, bus);
            return s;
        }

        /// <summary>
        /// Plays a random take that differs from the previous one, with small pitch and volume offsets,
        /// so repeated steps and creaks never sound like the same sample.
        /// </summary>
        public static void PlayVaried(AudioSource source, AudioClip[] takes, ref int last, float volume,
                                      float pitch = 1f, float pitchSpread = 0.06f, float volumeSpreadDb = 2f)
        {
            int i = Random.Range(0, takes.Length);
            if (takes.Length > 1 && i == last) i = (i + 1 + Random.Range(0, takes.Length - 1)) % takes.Length;
            last = i;
            source.pitch = pitch * (1f + Random.Range(-pitchSpread, pitchSpread));
            source.PlayOneShot(takes[i], volume * Mathf.Pow(10f, Random.Range(-volumeSpreadDb, volumeSpreadDb) / 20f));
        }

        // ---------- synthesis ----------

        static AudioClip BuildRelayClick()
        {
            var d = new float[S(0.3f)];
            AddRelayHit(d, 0f, 1f);
            AddRelayHit(d, 0.011f, 0.4f); // contact bounce
            return Clip("relay_click", d);
        }

        static void AddRelayHit(float[] d, float t0, float amp)
        {
            int s0 = (int)(t0 * Rate);
            for (int i = s0; i < d.Length; i++)
            {
                float t = (i - s0) / (float)Rate;
                d[i] += amp * (N() * Mathf.Exp(-t / 0.0007f) * 0.9f
                              + Ring(t, 2350f, 0.022f) * 0.45f
                              + Ring(t, 4170f, 0.011f) * 0.3f
                              + Ring(t, 880f, 0.045f) * 0.35f
                              + Ring(t, 150f, 0.028f) * 0.7f);
            }
        }

        static AudioClip BuildButtonClick()
        {
            var d = new float[S(0.2f)];
            AddTick(d, 0f, 1f, 3300f, 1700f);     // press
            AddTick(d, 0.085f, 0.45f, 3900f, 2100f); // release
            return Clip("button_click", d, 0.7f);
        }

        static void AddTick(float[] d, float t0, float amp, float f1, float f2)
        {
            int s0 = (int)(t0 * Rate);
            for (int i = s0; i < d.Length; i++)
            {
                float t = (i - s0) / (float)Rate;
                d[i] += amp * (N() * Mathf.Exp(-t / 0.0005f) * 0.6f + Ring(t, f1, 0.006f) * 0.5f + Ring(t, f2, 0.009f) * 0.4f);
            }
        }

        static AudioClip BuildHum()
        {
            var d = new float[Rate]; // exactly 1 s: integer-Hz partials loop without a seam
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float s100 = Mathf.Sin(TwoPi * 100f * t);
                d[i] = s100 * 0.5f + Mathf.Sin(TwoPi * 200f * t) * 0.3f + Mathf.Sin(TwoPi * 300f * t) * 0.18f
                     + Mathf.Sin(TwoPi * 500f * t) * 0.06f + Mathf.Sign(s100) * 0.07f;
            }
            return Clip("lamp_hum", d, 0.6f);
        }

        static AudioClip BuildRoomTone()
        {
            int len = S(4f), fade = S(0.5f);
            var d = NoiseBuf(len + fade);
            Lowpass(d, 180f);
            Lowpass(d, 400f);
            var o = new float[len];
            for (int i = 0; i < len; i++)
                o[i] = i < fade ? Mathf.Lerp(d[len + i], d[i], i / (float)fade) : d[i]; // crossfaded loop point
            return Clip("room_tone", o, 0.5f);
        }

        static AudioClip BuildPlayerStep(int v)
        {
            int n = S(0.25f);
            var noise = NoiseBuf(n);
            Lowpass(noise, R(1600f, 2600f));
            var d = new float[n];
            float thump = R(85f, 125f), scuffAt = R(0.02f, 0.04f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float heel = Ring(t, thump, 0.025f) * 0.8f + noise[i] * Mathf.Exp(-t / 0.018f) * 2f;
                float st = t - scuffAt;
                float scuff = st > 0f ? noise[i] * Mathf.Exp(-st / 0.05f) * 0.7f : 0f;
                d[i] = heel + scuff;
            }
            return Clip("step_" + v, d, 0.8f);
        }

        static AudioClip BuildCreatureStep(int v)
        {
            int n = S(0.7f);
            var low = NoiseBuf(n);
            Lowpass(low, 500f);
            Lowpass(low, 700f);
            var scrape = NoiseBuf(n);
            Bandpass(scrape, R(2200f, 3200f), 3f);
            var d = new float[n];
            float f = R(48f, 62f), dragStart = R(0.12f, 0.18f), dragLen = R(0.25f, 0.4f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float impact = Ring(t, f, 0.11f) + Ring(t, f * 2.1f, 0.05f) * 0.3f + low[i] * Mathf.Exp(-t / 0.07f) * 4f;
                float p = (t - dragStart) / dragLen;
                float drag = p > 0f && p < 1f
                    ? Mathf.Sin(p * Mathf.PI) * scrape[i] * 2f * (0.6f + 0.4f * Mathf.Sin(TwoPi * 31f * t))
                    : 0f;
                d[i] = impact + drag;
            }
            return Clip("creature_step_" + v, d, 0.9f);
        }

        /// <summary>Stick-slip impulses ringing a few resonances: a railing or a door hinge.</summary>
        static AudioClip BuildCreak(int v, float seconds)
        {
            int n = S(seconds);
            var exc = new float[n];
            float baseRate = R(35f, 55f), wobble = R(1f, 2f);
            float t = 0f;
            while (t < seconds)
            {
                int idx = (int)(t * Rate);
                if (idx >= n) break;
                float p = t / seconds;
                exc[idx] += Mathf.Sin(p * Mathf.PI) * R(0.6f, 1f);
                float rate = baseRate * (1f + 0.8f * Mathf.Sin(p * Mathf.PI * wobble));
                t += R(0.85f, 1.15f) / rate;
            }
            var a = (float[])exc.Clone(); Bandpass(a, R(550f, 700f), 12f);
            var b = (float[])exc.Clone(); Bandpass(b, R(1250f, 1500f), 10f);
            var c = (float[])exc.Clone(); Bandpass(c, R(2600f, 3100f), 8f);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = a[i] + b[i] * 0.6f + c[i] * 0.3f;
            return Clip("creak_" + v, d, 0.8f);
        }

        /// <summary>
        /// Its steps when it lunges: no drag, just the weight coming down on the next tread, quick and hard,
        /// a scuff of the toes after. Played three or four to a second, they read as running.
        /// </summary>
        static AudioClip BuildCreatureRush(int v)
        {
            int n = S(0.3f);
            var low = NoiseBuf(n);
            Lowpass(low, 600f);
            Lowpass(low, 800f);
            var d = new float[n];
            float f = R(58f, 72f), scuff = R(0.04f, 0.07f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = Ring(t, f, 0.07f) + Ring(t, f * 2.3f, 0.035f) * 0.4f + low[i] * Mathf.Exp(-t / 0.045f) * 5f;
            }
            AddTick(d, scuff, R(0.15f, 0.3f), R(2600f, 3400f), R(1300f, 1800f));
            return Clip("creature_rush_" + v, d, 0.95f);
        }

        /// <summary>It stops and smells the air: three short wet intakes through the nose, the last one longest.</summary>
        static AudioClip BuildSniff()
        {
            int n = S(1f);
            var air = NoiseBuf(n); Bandpass(air, 1500f, 1.4f);
            var wet = NoiseBuf(n); Bandpass(wet, 3600f, 4f);
            var d = new float[n];
            (float start, float length)[] pulls = { (0f, 0.11f), (0.2f, 0.1f), (0.38f, 0.32f) };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, env = 0f;
                foreach (var (start, length) in pulls) env += Env(t, start, start + length);
                d[i] = (air[i] + wet[i] * 0.4f) * env;
            }
            return Clip("sniff", d, 0.8f);
        }

        static AudioClip BuildBreath()
        {
            int n = S(2.4f);
            var a = NoiseBuf(n); Bandpass(a, 420f, 1.2f);
            var b = NoiseBuf(n); Bandpass(b, 1100f, 2.5f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Env(t, 0.05f, 0.8f) * 0.45f + Env(t, 1.05f, 1.9f);
                float rasp = 0.65f + 0.35f * Mathf.Sin(TwoPi * 23f * t);
                d[i] = (a[i] + b[i] * 0.5f) * env * rasp;
            }
            return Clip("breath", d, 0.85f);
        }

        static AudioClip BuildDoorLocked()
        {
            var d = new float[S(0.45f)];
            foreach (float t0 in new[] { 0f, 0.06f, 0.13f, 0.21f })
            {
                int s0 = (int)(t0 * Rate);
                float amp = R(0.5f, 1f);
                for (int i = s0; i < d.Length; i++)
                {
                    float t = (i - s0) / (float)Rate;
                    d[i] += amp * (N() * Mathf.Exp(-t / 0.0006f) * 0.5f + Ring(t, 2900f, 0.012f) * 0.4f
                                   + Ring(t, 5300f, 0.006f) * 0.25f + Ring(t, 180f, 0.03f) * 0.5f);
                }
            }
            return Clip("door_locked", d, 0.7f);
        }

        static AudioClip BuildDoorSlam()
        {
            int n = S(0.9f);
            var low = NoiseBuf(n);
            Lowpass(low, 400f);
            Lowpass(low, 600f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float latch = t > 0.02f ? Ring(t - 0.02f, 3100f, 0.02f) * 0.25f : 0f;
                d[i] = Ring(t, 62f, 0.16f) + Ring(t, 118f, 0.08f) * 0.5f + low[i] * Mathf.Exp(-t / 0.09f) * 5f + latch;
            }
            return Clip("door_slam", d, 0.95f);
        }

        // ----- life behind the doors -----

        /// <summary>An 8 s loop of a TV through a door: a presenter talking over a quiet music bed.</summary>
        static AudioClip BuildTv()
        {
            var d = new float[S(8f)];
            AddSpeech(d, 0.3f, 2.5f, 118f, 4.6f, 1f);
            AddSpeech(d, 3.15f, 1.7f, 124f, 5f, 0.85f);
            AddSpeech(d, 5.3f, 2.3f, 112f, 4.3f, 1f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate; // partials and swell on a 1/8 Hz grid: the bed loops without a seam
                float bed = Mathf.Sin(TwoPi * 110f * t) + Mathf.Sin(TwoPi * 138.75f * t) + Mathf.Sin(TwoPi * 165f * t);
                d[i] += 0.03f * bed * (0.7f + 0.3f * Mathf.Sin(TwoPi * 0.25f * t));
            }
            Muffle(d, 900f);
            return Clip("tv", d, 0.6f);
        }

        /// <summary>Two raised voices cutting into each other.</summary>
        static AudioClip BuildQuarrel(int v)
        {
            var d = new float[S(6f)];
            float man = R(135f, 160f), woman = R(240f, 280f);
            AddSpeech(d, 0.1f, 1.5f, man, 5.8f, 1f);
            AddSpeech(d, 1.35f, 1.7f, woman, 6.4f, 0.9f);
            AddSpeech(d, 3f, 0.9f, man * 1.25f, 6.8f, 1.4f); // shouting
            AddSpeech(d, 3.8f, 1.9f, woman * 1.1f, 6.6f, 1.1f);
            Muffle(d, 750f);
            return Clip("quarrel_" + v, d, 0.75f);
        }

        /// <summary>
        /// A phrase of muffled speech: a buzzing pulse train with a falling pitch, cut into syllables,
        /// each with its own vowel colour. Through a door only the melody and rhythm survive anyway.
        /// </summary>
        static void AddSpeech(float[] d, float start, float seconds, float f0, float syllablesPerSecond, float amp)
        {
            int s0 = S(start), n = Mathf.Min(S(seconds), d.Length - s0), edge = S(0.05f);
            if (n <= 0) return;
            var src = new float[n];
            var env = new float[n];
            var vowel = new float[n];
            float phase = 0f;
            for (int i = 0; i < n;)
            {
                int len = S(R(0.6f, 1.4f) / syllablesPerSecond);
                bool gap = R(0f, 1f) < 0.12f;
                float a = gap ? 0f : R(0.5f, 1f), colour = R(0f, 1f), accent = R(-0.08f, 0.15f);
                for (int j = 0; j < len && i < n; j++, i++)
                {
                    float p = j / (float)len, t = i / (float)Rate;
                    float f = f0 * (1f - 0.25f * i / n) * (1f + accent * Mathf.Sin(p * Mathf.PI) + 0.02f * Mathf.Sin(TwoPi * 5.5f * t));
                    phase += f / Rate;
                    phase -= Mathf.Floor(phase);
                    src[i] = 2f * phase - 1f + N() * 0.15f;
                    env[i] = a * Mathf.Pow(Mathf.Sin(p * Mathf.PI), 0.6f);
                    vowel[i] = colour;
                }
            }
            var low = (float[])src.Clone(); Bandpass(low, 480f, 1.2f);
            var high = (float[])src.Clone(); Bandpass(high, 1150f, 1.5f);
            for (int i = 0; i < n; i++)
            {
                float fade = Mathf.Clamp01(Mathf.Min(i, n - 1 - i) / (float)edge);
                d[s0 + i] += amp * env[i] * fade * (low[i] * vowel[i] + high[i] * (1f - vowel[i]) * 0.6f);
            }
        }

        static AudioClip BuildDog(int v)
        {
            var d = new float[S(1.6f)];
            int barks = 2 + rng.Next(3);
            float t0 = 0.02f, f0 = R(360f, 460f);
            for (int b = 0; b < barks && t0 < 1.35f; b++)
            {
                AddBark(d, t0, f0 * R(0.95f, 1.05f), R(0.7f, 1f));
                t0 += R(0.26f, 0.42f);
            }
            Muffle(d, 1300f);
            return Clip("dog_" + v, d, 0.85f);
        }

        static void AddBark(float[] d, float t0, float f0, float amp)
        {
            int s0 = S(t0), n = Mathf.Min(S(0.22f), d.Length - s0);
            var src = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                phase += f0 * (1.15f - 2f * t) / Rate; // pitch drops through the bark
                phase -= Mathf.Floor(phase);
                src[i] = (2f * phase - 1f + N() * 0.5f) * Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t / 0.06f);
            }
            Bandpass(src, 950f, 1.3f);
            for (int i = 0; i < n; i++) d[s0 + i] += amp * src[i];
        }

        /// <summary>A water drop in the basement: a short sine "bloop" rising in pitch.</summary>
        static AudioClip BuildDrip(int v)
        {
            var d = new float[S(0.2f)];
            float f0 = R(800f, 1300f), phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                phase += f0 * (1f + 1.4f * Mathf.Min(t, 0.05f) / 0.05f) / Rate;
                d[i] = Mathf.Sin(TwoPi * phase) * Mathf.Exp(-t / 0.03f) + (t < 0.002f ? N() * 0.3f : 0f);
            }
            return Clip("drip_" + v, d, 0.6f);
        }

        /// <summary>One quick breath of the player (≈1 s): an airy inhale, then a lower exhale.</summary>
        static AudioClip BuildPlayerBreath(int v)
        {
            int n = S(1.1f);
            var inhale = NoiseBuf(n); Bandpass(inhale, R(1600f, 2100f), 0.9f);
            var exhale = NoiseBuf(n); Bandpass(exhale, R(700f, 950f), 0.8f);
            float inEnd = R(0.38f, 0.46f), outStart = inEnd + R(0.04f, 0.1f), outEnd = Mathf.Min(1.08f, outStart + R(0.45f, 0.55f));
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = inhale[i] * Env(t, 0f, inEnd) * 0.55f + exhale[i] * Env(t, outStart, outEnd);
            }
            return Clip("player_breath_" + v, d, 0.7f);
        }

        // ----- later levels: the things the player carries and kicks -----

        /// <summary>A match: the rasp along the box, the head catching with a soft whoomp, a little crackle.</summary>
        static AudioClip BuildMatchStrike()
        {
            int n = S(0.9f);
            var rasp = NoiseBuf(n); Bandpass(rasp, 3600f, 1.1f);
            var flare = NoiseBuf(n); Lowpass(flare, 700f); Lowpass(flare, 900f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float grit = 0.55f + 0.45f * Mathf.Sin(TwoPi * 47f * t) * Mathf.Sin(TwoPi * 13f * t);
                d[i] = rasp[i] * Env(t, 0f, 0.16f) * grit * 1.4f
                     + flare[i] * (t > 0.12f ? Mathf.Min(1f, (t - 0.12f) / 0.03f) * Mathf.Exp(-(t - 0.12f) / 0.22f) : 0f) * 3f;
            }
            for (int k = 0; k < 7; k++) AddTick(d, R(0.2f, 0.8f), R(0.05f, 0.15f), R(2500f, 5000f), R(1200f, 2400f)); // crackle
            return Clip("match_strike", d, 0.8f);
        }

        /// <summary>The flat's electric bell through the door: a hammer on a gong, twenty strikes a second.</summary>
        static AudioClip BuildDoorBell()
        {
            int n = S(1.6f);
            var d = new float[n];
            for (float t0 = 0.01f; t0 < 1.15f; t0 += 1f / 22f)
            {
                int s0 = S(t0);
                float amp = R(0.8f, 1f);
                for (int i = s0; i < n; i++)
                {
                    float t = (i - s0) / (float)Rate;
                    d[i] += amp * (Ring(t, 1870f, 0.09f) + Ring(t, 2490f, 0.06f) * 0.6f + Ring(t, 4130f, 0.03f) * 0.3f + N() * Mathf.Exp(-t / 0.0008f) * 0.4f);
                }
            }
            Lowpass(d, 3200f); // behind the door
            return Clip("door_bell", d, 0.85f);
        }

        /// <summary>
        /// The breaker on the panel: a spark's buzz as the contacts part, then the heavy clack of the lever
        /// dropping in its steel box.
        /// </summary>
        static AudioClip BuildBreakerTrip()
        {
            int n = S(0.7f);
            var spark = NoiseBuf(n); Bandpass(spark, 2600f, 0.8f);
            var box = NoiseBuf(n); Lowpass(box, 500f); Lowpass(box, 700f);
            var d = new float[n];
            const float clack = 0.09f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float buzz = t < clack ? (Mathf.Sign(Mathf.Sin(TwoPi * 100f * t)) * 0.35f + spark[i] * 1.2f) * Mathf.Min(1f, t / 0.005f) : 0f;
                float tc = t - clack;
                float hit = tc > 0f
                    ? N() * Mathf.Exp(-tc / 0.0012f) * 0.9f + Ring(tc, 1350f, 0.03f) * 0.5f + Ring(tc, 3150f, 0.012f) * 0.3f
                      + Ring(tc, 95f, 0.09f) + box[i] * Mathf.Exp(-tc / 0.06f) * 4f
                    : 0f;
                d[i] = buzz + hit;
            }
            AddTick(d, clack + 0.016f, 0.4f, 2900f, 1400f); // the lever bounces once
            return Clip("breaker_trip", d, 0.95f);
        }

        /// <summary>A bunch of keys, then the lock turning twice.</summary>
        static AudioClip BuildKeys()
        {
            var d = new float[S(0.9f)];
            for (int k = 0; k < 10; k++) AddTick(d, R(0f, 0.35f), R(0.2f, 0.5f), R(4200f, 7000f), R(2600f, 3800f));
            foreach (float t0 in new[] { 0.45f, 0.62f })
            {
                int s0 = S(t0);
                for (int i = s0; i < d.Length; i++)
                {
                    float t = (i - s0) / (float)Rate;
                    d[i] += N() * Mathf.Exp(-t / 0.001f) * 0.6f + Ring(t, 1500f, 0.02f) * 0.5f + Ring(t, 210f, 0.04f) * 0.6f;
                }
            }
            return Clip("keys", d, 0.75f);
        }

        /// <summary>Glass bottles kicked down the steps: a knock, then clinks that come quicker as they roll away.</summary>
        static AudioClip BuildBottles(int v)
        {
            var d = new float[S(2.2f)];
            float f = R(2300f, 2900f), gap = R(0.22f, 0.3f), amp = 1f, t0 = 0f;
            for (int k = 0; k < 9 && t0 < 2f; k++)
            {
                int s0 = S(t0);
                float fk = f * R(0.97f, 1.03f);
                for (int i = s0; i < d.Length; i++)
                {
                    float t = (i - s0) / (float)Rate;
                    d[i] += amp * (Ring(t, fk, 0.05f) + Ring(t, fk * 2.71f, 0.025f) * 0.5f + Ring(t, 160f, 0.02f) * (k == 0 ? 1.2f : 0.2f)
                                   + N() * Mathf.Exp(-t / 0.0007f) * 0.5f);
                }
                t0 += gap * R(0.8f, 1.2f);
                gap *= 0.86f;
                amp *= 0.8f; // rolling away down the flight
            }
            return Clip("bottles_" + v, d, 0.85f);
        }

        /// <summary>A tin can: a hollow clank and its rattle down two steps.</summary>
        static AudioClip BuildCan()
        {
            var d = new float[S(1.2f)];
            foreach (var (t0, amp) in new[] { (0f, 1f), (0.21f, 0.6f), (0.37f, 0.45f), (0.5f, 0.25f) })
            {
                int s0 = S(t0);
                for (int i = s0; i < d.Length; i++)
                {
                    float t = (i - s0) / (float)Rate;
                    d[i] += amp * (Ring(t, 920f, 0.04f) + Ring(t, 1610f, 0.03f) * 0.7f + Ring(t, 2870f, 0.015f) * 0.4f
                                   + N() * Mathf.Exp(-t / 0.002f) * 0.6f);
                }
            }
            return Clip("can", d, 0.8f);
        }

        /// <summary>A hand inside a steel panel: paper and dust crackle, a wire scrapes, a fingernail ticks on metal.</summary>
        static AudioClip BuildRummage(int v)
        {
            int n = S(0.5f);
            var paper = NoiseBuf(n); Bandpass(paper, R(2600f, 3600f), 0.9f);
            var scrape = NoiseBuf(n); Bandpass(scrape, R(700f, 1100f), 2.5f);
            var d = new float[n];
            float crackle = 0f, s0 = R(0.05f, 0.25f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                if (rng.NextDouble() < 0.004) crackle = R(0.4f, 1f); // paper crumples in little bursts
                crackle *= 0.9993f;
                d[i] = paper[i] * crackle * Env(t, 0f, 0.45f) * 1.6f
                     + scrape[i] * Env(t, s0, s0 + R(0.12f, 0.2f)) * 1.1f;
            }
            for (int k = 0; k < 1 + v % 2; k++) AddTick(d, R(0.05f, 0.4f), R(0.2f, 0.4f), R(3400f, 5200f), R(1800f, 2600f));
            return Clip("rummage_" + v, d, 0.6f);
        }

        /// <summary>A matchbox picked up and shaken: the matches slide and knock inside the cardboard.</summary>
        static AudioClip BuildMatchbox()
        {
            var d = new float[S(0.6f)];
            foreach (float shake in new[] { 0.02f, 0.2f })
                for (int k = 0; k < 14; k++)
                {
                    int s0 = S(shake + R(0f, 0.09f));
                    float f = R(1300f, 2600f), amp = R(0.3f, 0.8f);
                    for (int i = s0; i < d.Length; i++)
                    {
                        float t = (i - s0) / (float)Rate;
                        d[i] += amp * (N() * Mathf.Exp(-t / 0.0004f) * 0.7f + Ring(t, f, 0.004f) * 0.6f + Ring(t, 420f, 0.006f) * 0.4f);
                    }
                }
            Lowpass(d, 5200f); // dry cardboard, no shine
            return Clip("matchbox", d, 0.6f);
        }

        /// <summary>The panel's thin steel door swung shut: a tinny clank and the latch.</summary>
        static AudioClip BuildPanelDoor()
        {
            int n = S(0.5f);
            var box = NoiseBuf(n); Lowpass(box, 600f); Lowpass(box, 800f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = N() * Mathf.Exp(-t / 0.0015f) * 0.8f + Ring(t, 640f, 0.07f) * 0.6f + Ring(t, 1490f, 0.045f) * 0.45f
                     + Ring(t, 2930f, 0.02f) * 0.3f + box[i] * Mathf.Exp(-t / 0.04f) * 3f;
            }
            AddTick(d, 0.035f, 0.5f, 3100f, 1600f); // the latch catches
            return Clip("panel_door", d, 0.8f);
        }

        /// <summary>A fingernail on a bulb: the glass tinks, the broken filament jingles inside.</summary>
        static AudioClip BuildBulbTap()
        {
            var d = new float[S(0.25f)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = N() * Mathf.Exp(-t / 0.0005f) * 0.5f + Ring(t, 3900f, 0.018f) + Ring(t, 6300f, 0.009f) * 0.5f;
            }
            for (int k = 0; k < 5; k++) AddTick(d, R(0.03f, 0.13f), R(0.08f, 0.2f), R(7000f, 9500f), R(4000f, 6000f));
            return Clip("bulb_tap", d, 0.6f);
        }

        /// <summary>
        /// A lattice gate dragged along a rusty track (a loop): the rollers squeal and jerk, steel grinds, the
        /// uprights knock together. Whole cycles in the loop, so it does not click.
        /// </summary>
        static AudioClip BuildGateDrag()
        {
            const float len = 1.2f;
            int n = S(len);
            var grind = NoiseBuf(n); Bandpass(grind, 1700f, 1.2f);
            var d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                phase += TwoPi * (1150f + 160f * Mathf.Sin(TwoPi * 2.5f * t)) / Rate;
                float stick = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(TwoPi * 10f * t)), 3f); // stick-slip: the roller jerks along
                float squeal = (Mathf.Sin(phase) + 0.4f * Mathf.Sin(2f * phase) + 0.2f * Mathf.Sin(3f * phase)) * (0.3f + 0.7f * stick);
                d[i] = squeal * 0.5f + grind[i] * (0.5f + stick) * 0.8f;
            }
            for (int k = 0; k < 6; k++) AddTick(d, R(0f, len - 0.1f), R(0.2f, 0.4f), R(2000f, 3000f), R(900f, 1500f));
            return Clip("gate_drag", d, 0.5f);
        }

        /// <summary>The gate hits the post and the bolt drops: a heavy, low clank.</summary>
        static AudioClip BuildGateBolt()
        {
            int n = S(0.7f);
            var box = NoiseBuf(n); Lowpass(box, 400f); Lowpass(box, 600f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = N() * Mathf.Exp(-t / 0.002f) * 0.8f + Ring(t, 310f, 0.12f) * 0.8f + Ring(t, 820f, 0.07f) * 0.5f
                     + Ring(t, 1930f, 0.03f) * 0.3f + box[i] * Mathf.Exp(-t / 0.05f) * 3f;
            }
            AddTick(d, 0.12f, 0.6f, 2400f, 1100f); // the bolt falls into its keeper
            return Clip("gate_bolt", d, 0.85f);
        }

        /// <summary>Something shaking a locked gate: hard clanks in a quick run, the loose uprights jingling.</summary>
        static AudioClip BuildGateRattle(int v)
        {
            var d = new float[S(0.85f)];
            float t0 = 0f;
            int hits = 3 + v % 2 + rng.Next(2);
            for (int h = 0; h < hits; h++)
            {
                int s0 = S(t0);
                float amp = R(0.6f, 1f), f = R(380f, 460f);
                for (int i = s0; i < d.Length; i++)
                {
                    float t = (i - s0) / (float)Rate;
                    d[i] += amp * (N() * Mathf.Exp(-t / 0.002f) * 0.8f + Ring(t, f, 0.09f) * 0.7f + Ring(t, f * 2.63f, 0.05f) * 0.45f
                                   + Ring(t, f * 6.1f, 0.02f) * 0.3f);
                }
                for (int k = 0; k < 6; k++) AddTick(d, t0 + R(0.005f, 0.08f), R(0.1f, 0.3f), R(2200f, 4200f), R(1200f, 2000f));
                t0 += R(0.1f, 0.2f);
            }
            return Clip("gate_rattle_" + v, d, 0.9f);
        }

        /// <summary>
        /// Something throwing its weight against a locked gate: a dull thud through the whole lattice, the track
        /// booming in the wall, the uprights clattering against each other after it.
        /// </summary>
        static AudioClip BuildGateHit(int v)
        {
            int n = S(1.1f);
            var body = NoiseBuf(n); Lowpass(body, 180f); Lowpass(body, 260f);
            var d = new float[n];
            float f = R(150f, 190f) * (1f + 0.06f * v);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = N() * Mathf.Exp(-t / 0.003f) * 0.9f + body[i] * Mathf.Exp(-t / 0.06f) * 6f
                     + Ring(t, f, 0.3f) * 0.9f + Ring(t, f * 2.41f, 0.16f) * 0.55f + Ring(t, f * 5.3f, 0.06f) * 0.35f;
            }
            for (int k = 0; k < 12; k++) AddTick(d, R(0.02f, 0.7f), R(0.15f, 0.45f), R(1800f, 3800f), R(900f, 1700f));
            return Clip("gate_hit_" + v, d, 0.95f);
        }

        /// <summary>The bolt gives: a snap, bending steel, the gate flung along its track into the wall.</summary>
        static AudioClip BuildGateBreak()
        {
            int n = S(1.4f);
            var shear = NoiseBuf(n); Bandpass(shear, 2400f, 1.5f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = N() * Mathf.Exp(-t / 0.004f) + Ring(t, 260f, 0.25f) * 0.9f + Ring(t, 690f, 0.18f) * 0.6f + Ring(t, 1740f, 0.08f) * 0.4f
                     + shear[i] * Env(t, 0.02f, 0.35f) * 2f
                     + Mathf.Sin(TwoPi * (900f + 500f * t) * t) * Env(t, 0.35f, 0.95f) * 0.35f;
            }
            int s1 = S(1f);
            for (int i = s1; i < n; i++)
            {
                float t = (i - s1) / (float)Rate;
                d[i] += N() * Mathf.Exp(-t / 0.003f) * 0.9f + Ring(t, 330f, 0.15f) * 0.8f + Ring(t, 1280f, 0.06f) * 0.5f;
            }
            for (int k = 0; k < 14; k++) AddTick(d, R(0.05f, 1.3f), R(0.15f, 0.4f), R(2000f, 4500f), R(1000f, 2200f));
            return Clip("gate_break", d, 0.95f);
        }

        // ----- the lift -----

        /// <summary>
        /// The winch working (a 2 s loop): mains hum of the motor, a whine over it, the cabin's rumble in the shaft and
        /// the guide shoes ticking past the rail joints. Integer-Hz partials and whole ticks: it loops without a seam.
        /// </summary>
        static AudioClip BuildLiftHum()
        {
            const float len = 2f;
            int n = S(len), fade = S(0.3f);
            var rumble = NoiseBuf(n + fade); Lowpass(rumble, 120f); Lowpass(rumble, 200f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float r = i < fade ? Mathf.Lerp(rumble[n + i], rumble[i], i / (float)fade) : rumble[i];
                float s50 = Mathf.Sin(TwoPi * 50f * t);
                d[i] = s50 * 0.35f + Mathf.Sin(TwoPi * 100f * t) * 0.25f + Mathf.Sign(s50) * 0.05f
                     + Mathf.Sin(TwoPi * 410f * t) * 0.05f * (0.7f + 0.3f * Mathf.Sin(TwoPi * 1f * t)) + r * 5f;
            }
            for (float t0 = 0.3f; t0 < len - 0.2f; t0 += 0.5f) AddTick(d, t0, 0.25f, 1700f, 800f); // rail joints
            return Clip("lift_hum", d, 0.55f);
        }

        /// <summary>Two steel leaves running along their track: a roller rumble and a grind, a jolt at the start.</summary>
        static AudioClip BuildLiftDoors()
        {
            int n = S(1.1f);
            var grind = NoiseBuf(n); Bandpass(grind, 900f, 1.5f);
            var roll = NoiseBuf(n); Lowpass(roll, 250f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Env(t, 0f, 1.05f);
                d[i] = (grind[i] * 0.6f * (0.7f + 0.3f * Mathf.Sin(TwoPi * 17f * t)) + roll[i] * 4f) * env;
            }
            AddTick(d, 0f, 0.5f, 2300f, 1100f);
            return Clip("lift_doors", d, 0.6f);
        }

        /// <summary>The leaves meeting in the middle: a hollow steel bang, the latch, the shaft ringing after.</summary>
        static AudioClip BuildLiftBang()
        {
            int n = S(0.9f);
            var box = NoiseBuf(n); Lowpass(box, 500f); Lowpass(box, 700f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = N() * Mathf.Exp(-t / 0.002f) * 0.8f + Ring(t, 230f, 0.15f) * 0.8f + Ring(t, 590f, 0.09f) * 0.5f
                     + Ring(t, 1370f, 0.05f) * 0.3f + box[i] * Mathf.Exp(-t / 0.07f) * 4f;
            }
            AddTick(d, 0.05f, 0.45f, 2800f, 1300f);
            return Clip("lift_bang", d, 0.85f);
        }

        /// <summary>The brake drops: a heavy clunk through the cabin floor and the relays in the machine room above.</summary>
        static AudioClip BuildLiftStop()
        {
            int n = S(1f);
            var body = NoiseBuf(n); Lowpass(body, 160f); Lowpass(body, 220f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = N() * Mathf.Exp(-t / 0.003f) * 0.6f + body[i] * Mathf.Exp(-t / 0.08f) * 7f + Ring(t, 72f, 0.2f) + Ring(t, 165f, 0.1f) * 0.5f;
            }
            AddRelayHit(d, 0.18f, 0.35f);
            AddRelayHit(d, 0.26f, 0.25f);
            return Clip("lift_stop", d, 0.9f);
        }

        // ----- the scares -----

        /// <summary>A peephole's brass cover swung aside from inside: a tiny pivot squeak and a tick.</summary>
        static AudioClip BuildPeepholeCover()
        {
            var d = new float[S(0.2f)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = Mathf.Sin(TwoPi * (2600f + 1800f * t) * t) * Env(t, 0f, 0.07f) * 0.25f;
            }
            AddTick(d, 0.075f, 0.8f, 4700f, 2200f);
            Lowpass(d, 3500f); // through the door
            return Clip("peephole_cover", d, 0.5f);
        }

        /// <summary>Somebody's knuckles on the padded inside of a door: three slow, dull knocks.</summary>
        static AudioClip BuildKnockInside()
        {
            var d = new float[S(2f)];
            foreach (float t0 in new[] { 0f, 0.62f, 1.3f })
            {
                int s0 = S(t0);
                float amp = R(0.85f, 1f), f = R(95f, 115f);
                for (int i = s0; i < d.Length; i++)
                {
                    float t = (i - s0) / (float)Rate;
                    d[i] += amp * (Ring(t, f, 0.05f) + Ring(t, f * 2.7f, 0.025f) * 0.4f + N() * Mathf.Exp(-t / 0.004f) * 0.5f);
                }
            }
            Muffle(d, 700f);
            return Clip("knock_inside", d, 0.8f);
        }

        /// <summary>A smoker's cough: two or three wet barks of noise over a voice, through a closed mouth at the end.</summary>
        static AudioClip BuildCough(int v)
        {
            var d = new float[S(1.3f)];
            int coughs = 2 + v;
            float t0 = 0.02f, f0 = R(110f, 135f);
            for (int c = 0; c < coughs; c++)
            {
                int s0 = S(t0), len = Mathf.Min(S(R(0.16f, 0.24f)), d.Length - s0);
                var air = NoiseBuf(len); Bandpass(air, R(900f, 1300f), 0.8f);
                float phase = 0f, amp = c == 0 ? 1f : R(0.55f, 0.8f);
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)Rate;
                    phase += f0 * (1.1f - 0.6f * t) / Rate;
                    phase -= Mathf.Floor(phase);
                    float env = Mathf.Min(1f, t / 0.008f) * Mathf.Exp(-t / 0.07f);
                    d[s0 + i] += amp * env * (air[i] * 1.4f + (2f * phase - 1f) * 0.35f);
                }
                t0 += R(0.24f, 0.34f);
            }
            Muffle(d, 2400f);
            return Clip("cough_" + v, d, 0.7f);
        }

        // ----- the morning -----

        /// <summary>The street door's exit button: the maglock lets go with a buzz and a clack, the closer sighs.</summary>
        static AudioClip BuildExitBuzz()
        {
            int n = S(0.8f);
            var air = NoiseBuf(n); Lowpass(air, 900f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float buzz = t < 0.35f ? Mathf.Sign(Mathf.Sin(TwoPi * 220f * t)) * 0.25f * Mathf.Min(1f, t / 0.01f) : 0f;
                d[i] = buzz + air[i] * Env(t, 0.38f, 0.78f) * 1.5f;
            }
            AddRelayHit(d, 0.35f, 0.8f);
            return Clip("exit_buzz", d, 0.8f);
        }

        /// <summary>A car going past in the yard, slow, over old snow: a swell of tyre noise and engine.</summary>
        static AudioClip BuildTraffic()
        {
            int n = S(4f);
            var tyres = NoiseBuf(n); Lowpass(tyres, 700f); Lowpass(tyres, 900f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float swell = Mathf.Exp(-Mathf.Pow((t - 1.8f) / 0.9f, 2f));
                d[i] = (tyres[i] * 4f + Mathf.Sin(TwoPi * (38f + 6f * swell) * t) * 0.3f) * swell;
            }
            return Clip("traffic", d, 0.6f);
        }

        /// <summary>A crow on the yard's tree: two hoarse caws.</summary>
        static AudioClip BuildCrow(int v)
        {
            var d = new float[S(1.2f)];
            float t0 = 0.02f;
            for (int c = 0; c < 2 + v; c++)
            {
                int s0 = S(t0), len = Mathf.Min(S(0.28f), d.Length - s0);
                var src = new float[len];
                float phase = 0f, f0 = R(520f, 600f);
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)Rate;
                    phase += f0 * (1f - 0.3f * t) / Rate;
                    phase -= Mathf.Floor(phase);
                    src[i] = (2f * phase - 1f + N() * 0.8f) * Env(t, 0f, 0.27f);
                }
                Bandpass(src, 1300f, 1.1f);
                for (int i = 0; i < len; i++) d[s0 + i] += src[i];
                t0 += R(0.33f, 0.42f);
            }
            return Clip("crow_" + v, d, 0.7f);
        }

        // ---------- helpers ----------

        /// <summary>Through a door: only the lows get out.</summary>
        static void Muffle(float[] d, float cutoff)
        {
            Lowpass(d, cutoff);
            Lowpass(d, cutoff);
        }

        static float N() => (float)(rng.NextDouble() * 2.0 - 1.0);
        static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static int S(float seconds) => Mathf.CeilToInt(seconds * Rate);
        static float Ring(float t, float freq, float decay) => Mathf.Sin(TwoPi * freq * t) * Mathf.Exp(-t / decay);

        static float Env(float t, float start, float end)
        {
            if (t < start || t > end) return 0f;
            float p = (t - start) / (end - start);
            return Mathf.Sin(p * Mathf.PI) * (1f - 0.5f * p);
        }

        static float[] NoiseBuf(int n)
        {
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = N();
            return d;
        }

        static void Lowpass(float[] d, float cutoff)
        {
            float a = 1f - Mathf.Exp(-TwoPi * cutoff / Rate);
            float y = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                y += a * (d[i] - y);
                d[i] = y;
            }
        }

        static void Bandpass(float[] d, float f0, float q)
        {
            float w0 = TwoPi * f0 / Rate, alpha = Mathf.Sin(w0) / (2f * q), cos = Mathf.Cos(w0);
            float a0 = 1f + alpha;
            float b0 = alpha / a0, b2 = -alpha / a0, a1 = -2f * cos / a0, a2 = (1f - alpha) / a0;
            float x1 = 0f, x2 = 0f, y1 = 0f, y2 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float x = d[i];
                float y = b0 * x + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                d[i] = y;
            }
        }

        static AudioClip Clip(string name, float[] d, float peak = 0.9f)
        {
            float m = 0f;
            for (int i = 0; i < d.Length; i++) m = Mathf.Max(m, Mathf.Abs(d[i]));
            if (m > 1e-6f)
                for (int i = 0; i < d.Length; i++) d[i] *= peak / m;
            var clip = AudioClip.Create(name, d.Length, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
