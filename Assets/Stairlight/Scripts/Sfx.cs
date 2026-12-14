using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// Every sound in the game, synthesized at startup: there are no audio files.
    /// </summary>
    public static class Sfx
    {
        public static AudioClip RelayClick, ButtonClick, LampHum, RoomTone, DoorLocked, DoorSlam, TvLoop;
        public static AudioClip MatchStrike, DoorBell, Keys, BreakerTrip, Matchbox, PanelDoor, BulbTap, GateDrag, GateBolt, GateBreak, Sniff;
        public static AudioClip[] PlayerSteps, CreatureSteps, Creaks, DogBarks, Quarrels, Drips, PlayerBreaths, Trash, Rummage, GateRattle, GateHits, CreatureRush, Breaths;
        // The lift, the scares, the morning.
        public static AudioClip LiftHum, LiftDoors, LiftBang, LiftStop, PeepholeCover, KnockInside, ExitBuzz, Traffic;
        public static AudioClip[] Coughs, Crows;
        // The arrival, the money, the fall, the held breath, the weather.
        public static AudioClip StreetDoor, PhoneBuzz, Coins, BoxDown, Fall, BreathIn, BreathOut;
        public static AudioClip[] Winds;

        const int Rate = 44100;
        const float TwoPi = Mathf.PI * 2f;
        static System.Random rng;

        public static void Init()
        {
            if (RelayClick != null) return; // already built (Unity null check also catches destroyed clips)
            rng = new System.Random(7);

            RelayClick = BuildRelayClick();
            ButtonClick = BuildButtonClick();
            DoorLocked = BuildDoorLocked();
            Creaks = Takes(5, i => BuildCreak(i, R(0.5f, 0.9f)));

            TvLoop = BuildTv();
            DogBarks = Takes(3, BuildDog);
            Quarrels = Takes(2, BuildQuarrel);
            Drips = Takes(4, BuildDrip);

            MatchStrike = BuildMatchStrike();
            DoorBell = BuildDoorBell();
            Keys = BuildKeys();
            BreakerTrip = BuildBreakerTrip();
            Trash = new[] { BuildBottles(0), BuildBottles(1), BuildCan() };
            Rummage = Takes(3, BuildRummage);
            Matchbox = BuildMatchbox();
            PanelDoor = BuildPanelDoor();
            BulbTap = BuildBulbTap();
            GateDrag = BuildGateDrag();
            GateBolt = BuildGateBolt();
            GateRattle = Takes(3, BuildGateRattle);
            GateBreak = BuildGateBreak();
            GateHits = Takes(3, BuildGateHit);
            Sniff = BuildSniff();

            LiftHum = BuildLiftHum();
            LiftDoors = BuildLiftDoors();
            LiftBang = BuildLiftBang();
            LiftStop = BuildLiftStop();
            PeepholeCover = BuildPeepholeCover();
            KnockInside = BuildKnockInside();
            ExitBuzz = BuildExitBuzz();
            Traffic = BuildTraffic();
            Coughs = Takes(2, BuildCough);
            Crows = Takes(2, BuildCrow);

            StreetDoor = BuildStreetDoor();
            PhoneBuzz = BuildPhoneBuzz();
            Coins = BuildCoins();
            BoxDown = BuildBoxDown();
            Fall = BuildFall();
            Winds = Takes(2, BuildWind);

            // What is heard all the time. Built last: tuning one of these moves only what follows it.
            LampHum = BuildHum();
            RoomTone = BuildRoomTone();
            DoorSlam = BuildDoorSlam();
            PlayerSteps = Takes(8, BuildPlayerStep);
            CreatureSteps = Takes(6, BuildCreatureStep);
            CreatureRush = Takes(5, BuildCreatureRush);
            Breaths = Takes(3, BuildBreath);
            PlayerBreaths = Takes(5, BuildPlayerBreath);
            BreathIn = BuildBreathIn();
            BreathOut = BuildBreathOut();
        }

        /// <summary>The creature's breath, one of its takes.</summary>
        public static AudioClip Breath => Breaths[Random.Range(0, Breaths.Length)];

        static AudioClip[] Takes(int count, System.Func<int, AudioClip> build)
        {
            var takes = new AudioClip[count];
            for (int i = 0; i < count; i++) takes[i] = build(i);
            return takes;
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
            for (int i = s0, end = Mathf.Min(d.Length, s0 + S(0.11f)); i < end; i++)
            {
                float t = (i - s0) / (float)Rate;
                d[i] += amp * (N() * Mathf.Exp(-t / 0.0005f) * 0.6f + Ring(t, f1, 0.006f) * 0.5f + Ring(t, f2, 0.009f) * 0.4f);
            }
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

        // ----- what is heard all the time -----

        /// <summary>
        /// An old plafond on a tired choke (a 4 s loop): the mains' harmonics, each drifting on its own, and a fizz that
        /// comes and goes a hundred times a second. Every drift is a whole number of cycles in the loop.
        /// </summary>
        static AudioClip BuildHum()
        {
            const float len = 4f;
            float[] harmonics = { 0.5f, 0.3f, 0.2f, 0.07f, 0.11f, 0.04f, 0.07f, 0.025f, 0.04f, 0.015f };
            int n = S(len), fade = S(0.5f);
            var fizz = NoiseBuf(n + fade); Bandpass(fizz, 3600f, 0.8f);
            fizz = Seamless(fizz, fade);
            var d = new float[n];
            var mains = new float[Rate / 50]; // one cycle of 50 Hz: every partial is a multiple of it
            for (int i = 0; i < mains.Length; i++) mains[i] = Mathf.Sin(TwoPi * i / mains.Length);
            for (int h = 0; h < harmonics.Length; h++)
            {
                float drift = (1 + h % 3) / len, phase = R(0f, TwoPi), depth = 0.08f + 0.03f * h, amp = 0f;
                for (int i = 0; i < n; i++)
                {
                    if (i % 64 == 0) amp = harmonics[h] * (1f + depth * Mathf.Sin(TwoPi * drift * i / Rate + phase));
                    d[i] += amp * mains[i * 2 * (h + 1) % mains.Length];
                }
            }
            for (int i = 0; i < n; i++)
            {
                float s50 = mains[i % mains.Length];
                d[i] += s50 * 0.08f + fizz[i] * s50 * s50 * 0.22f;
            }
            return Loud("lamp_hum", d, -9.6f);
        }

        /// <summary>
        /// The air of the stairwell (a 12 s loop, too long to catch repeating): the shaft's low breath swelling slowly,
        /// a thinner draught over it out of step, the mains somewhere in the walls.
        /// </summary>
        static AudioClip BuildRoomTone()
        {
            const float len = 12f;
            int n = S(len), fade = S(1f);
            var shaft = NoiseBuf(n + fade); Lowpass(shaft, 180f); Lowpass(shaft, 400f);
            var draught = NoiseBuf(n + fade); Bandpass(draught, 640f, 1.2f);
            shaft = Level(Seamless(shaft, fade));
            draught = Level(Seamless(draught, fade));
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, c = TwoPi * t / len; // whole cycles in the loop
                d[i] = shaft[i] * (1f + 0.2f * Mathf.Sin(c) + 0.12f * Mathf.Sin(3f * c + 1f))
                     + draught[i] * 0.06f * (1f + 0.7f * Mathf.Sin(2f * c + 2f))
                     + 0.025f * Mathf.Sin(TwoPi * 50f * t) + 0.012f * Mathf.Sin(TwoPi * 100f * t);
            }
            return Loud("room_tone", d, -16.6f);
        }

        /// <summary>
        /// A flat's steel door with its padding: the leaf hits the frame and springs back on the lock, the panel booms,
        /// the latch snaps, the chain and the plaster settle after it.
        /// </summary>
        static AudioClip BuildDoorSlam()
        {
            int n = S(1.1f);
            var force = new float[n];
            Pulse(force, 0f, 0.003f, 1f);
            Pulse(force, 0.024f, 0.005f, 0.45f);
            var d = new float[n];
            Strike(d, force, (57f, 0.17f, 0.9f), (88f, 0.13f, 0.7f), (141f, 0.09f, 0.6f), (233f, 0.07f, 0.55f),
                             (378f, 0.045f, 0.35f), (655f, 0.025f, 0.3f), (1120f, 0.014f, 0.2f));
            var air = NoiseBuf(n); Lowpass(air, 300f); Lowpass(air, 450f); Level(air);
            var crack = NoiseBuf(n); Bandpass(crack, 900f, 0.6f); Level(crack);
            for (int i = 0; i < n; i++) d[i] += air[i] * Mathf.Exp(-i / (0.08f * Rate)) * 0.9f + crack[i] * Mathf.Exp(-i / (0.02f * Rate)) * 0.7f;
            AddTick(d, 0.027f, 0.5f, 3100f, 1500f); // the latch
            for (int k = 0; k < 8; k++)
            {
                float t = R(0.05f, 0.4f);
                AddTick(d, t, 0.2f * Mathf.Exp(-t / 0.15f), R(2300f, 4200f), R(1100f, 1900f)); // the chain
            }
            Grit(d, 0.04f, 0.45f, 30, 2700f, 0.06f); // plaster
            return Loud("door_slam", d, -10.1f);
        }

        /// <summary>
        /// A courier's rubber sole on a concrete step: the heel comes down, the foot rolls onto its ball a tenth of a
        /// second later, sand crunches under both.
        /// </summary>
        static AudioClip BuildPlayerStep(int v)
        {
            int n = S(0.36f);
            float toe = R(0.08f, 0.12f), weight = R(0.3f, 0.5f);
            var force = new float[n];
            Pulse(force, 0f, R(0.0025f, 0.004f), 1f);
            Pulse(force, toe, R(0.005f, 0.008f), weight);
            var d = new float[n];
            Strike(d, force, (R(78f, 98f), 0.03f, 0.4f), (R(165f, 205f), 0.018f, 0.5f), (R(330f, 400f), 0.011f, 0.7f),
                             (R(640f, 780f), 0.007f, 0.6f), (R(1250f, 1500f), 0.004f, 0.5f));
            var sole = NoiseBuf(n); Bandpass(sole, R(950f, 1400f), 0.7f); Level(sole);
            var brush = NoiseBuf(n); Bandpass(brush, R(2300f, 3200f), 0.9f); Level(brush);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, roll = t - toe + 0.02f;
                d[i] += sole[i] * Mathf.Exp(-t / 0.011f) * 1.5f;
                if (roll > 0f) d[i] += (sole[i] * 0.5f + brush[i] * 0.45f) * Mathf.Min(1f, roll / 0.02f) * Mathf.Exp(-roll / 0.035f);
            }
            Grit(d, 0f, toe + 0.09f, 16, R(3400f, 5000f), R(0.12f, 0.24f));
            return Loud("step_" + v, d, -13.5f);
        }

        /// <summary>
        /// Its step: bare and far too heavy. The flesh slaps the concrete, the flight under it booms, then the foot is
        /// dragged on in jerks and the nails click over the edge of the tread. The boom and the low half of the drag
        /// are what is left of it four floors away.
        /// </summary>
        static AudioClip BuildCreatureStep(int v)
        {
            int n = S(0.9f);
            var force = new float[n];
            Pulse(force, 0f, R(0.004f, 0.006f), 1f);
            Pulse(force, R(0.045f, 0.07f), 0.02f, R(0.35f, 0.55f));
            var d = new float[n];
            Strike(d, force, (R(46f, 56f), 0.13f, 0.6f), (R(96f, 116f), 0.08f, 0.7f), (R(205f, 250f), 0.045f, 0.7f), (R(390f, 470f), 0.03f, 0.7f));
            var flesh = NoiseBuf(n); Bandpass(flesh, R(480f, 650f), 0.8f); Level(flesh);
            var wet = NoiseBuf(n); Bandpass(wet, R(1500f, 1900f), 1.2f); Level(wet);
            var scrape = NoiseBuf(n); Bandpass(scrape, R(1100f, 1500f), 1.1f); Level(scrape);
            var skin = NoiseBuf(n); Bandpass(skin, R(2600f, 3400f), 2f); Level(skin);
            var rub = NoiseBuf(n); Bandpass(rub, R(200f, 280f), 1f); Level(rub);
            float start = R(0.16f, 0.23f), length = R(0.28f, 0.45f), grip = 0f, pull = 0f, hold = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, p = (t - start) / length;
                d[i] += flesh[i] * Mathf.Exp(-t / 0.024f) * 1.2f + wet[i] * Mathf.Exp(-t / 0.009f) * 0.6f;
                if (p <= 0f || p >= 1f) continue;
                if ((hold -= 1f / Rate) <= 0f) // the skin catches and lets go
                {
                    hold = R(0.012f, 0.045f);
                    pull = R(0f, 1f) < 0.3f ? 0.1f : R(0.4f, 1f);
                }
                grip += (pull - grip) * 0.006f;
                d[i] += Mathf.Sin(p * Mathf.PI) * grip * (scrape[i] * 0.75f + skin[i] * 0.35f + rub[i] * 0.45f);
            }
            for (int k = 0, nails = 3 + rng.Next(3); k < nails; k++)
                AddTick(d, start + length * R(0.75f, 1.05f), R(0.06f, 0.16f), R(3600f, 5200f), R(2000f, 2900f));
            return Loud("creature_step_" + v, d, -11.7f);
        }

        /// <summary>
        /// Its steps when it lunges: no drag, the bare sole slapped down on the next tread, quick and hard, and the
        /// nails scrabbling for a hold. Three or four to a second, they read as running.
        /// </summary>
        static AudioClip BuildCreatureRush(int v)
        {
            int n = S(0.36f);
            var force = new float[n];
            Pulse(force, 0f, R(0.003f, 0.004f), 1f);
            var d = new float[n];
            Strike(d, force, (R(60f, 74f), 0.06f, 0.5f), (R(140f, 170f), 0.035f, 0.8f), (R(300f, 360f), 0.025f, 1f), (R(620f, 760f), 0.014f, 0.7f));
            var slap = NoiseBuf(n); Bandpass(slap, R(800f, 1100f), 0.7f); Level(slap);
            for (int i = 0; i < n; i++) d[i] += slap[i] * Mathf.Exp(-i / (0.015f * Rate)) * 1.5f;
            for (int k = 0, nails = 4 + rng.Next(3); k < nails; k++)
                AddTick(d, R(0.02f, 0.13f), R(0.1f, 0.26f), R(3400f, 5000f), R(1900f, 2800f));
            return Loud("creature_rush_" + v, d, -11.8f);
        }

        /// <summary>
        /// Its breath: a thin pull through a narrow throat, a stop, and a long fall of air over something loose in there
        /// that rattles in separate beats, too slow to be a voice.
        /// </summary>
        static AudioClip BuildBreath(int v)
        {
            float pullFor = R(0.7f, 0.85f), letGo = 0.03f + pullFor + R(0.12f, 0.22f), fallFor = R(1.1f, 1.3f);
            int n = S(letGo + fallFor + 0.05f);
            var thin = Throat(NoiseBuf(n), (680f, 2.5f, 0.8f), (1450f, 3f, 0.8f), (3000f, 3f, 0.45f));
            var air = Throat(NoiseBuf(n), (340f, 1.8f, 1.5f), (880f, 3f, 0.6f), (2100f, 3f, 0.25f));
            var beats = new float[n];
            for (float t = letGo + 0.06f; t < letGo + fallFor * 0.92f; t += 1f / R(22f, 44f)) beats[S(t)] = R(0.4f, 1f);
            var rattle = Throat(beats, (300f, 5f, 1f), (790f, 6f, 0.7f), (1850f, 7f, 0.35f));
            var d = new float[n];
            float shiver = R(4.5f, 7f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, a = (t - 0.03f) / pullFor, b = (t - letGo) / fallFor;
                if (a > 0f && a < 1f) d[i] += thin[i] * Mathf.Pow(a, 1.3f) * (1f - Mathf.Pow(a, 10f)) * 0.5f;
                if (b > 0f && b < 1f)
                    d[i] += (air[i] + rattle[i] * 0.8f) * Mathf.Min(1f, b / 0.07f) * Mathf.Pow(1f - b, 1.2f) * (0.85f + 0.15f * Mathf.Sin(TwoPi * shiver * t));
            }
            return Loud("breath_" + v, d, -13.7f);
        }

        /// <summary>One quick breath of the player (≈1 s): in through the mouth, out lower.</summary>
        static AudioClip BuildPlayerBreath(int v)
        {
            var d = new float[S(1.1f)];
            float taken = R(0.36f, 0.45f), gap = R(0.03f, 0.09f);
            Inhale(d, 0f, taken, 0.6f);
            Exhale(d, taken + gap, R(0.45f, 0.55f), 1f);
            return Loud("player_breath_" + v, d, -11.4f);
        }

        /// <summary>A breath taken and held, to listen.</summary>
        static AudioClip BuildBreathIn()
        {
            var d = new float[S(0.5f)];
            Inhale(d, 0f, 0.48f, 1f);
            return Loud("breath_in", d, -10.8f);
        }

        /// <summary>…and let go.</summary>
        static AudioClip BuildBreathOut()
        {
            var d = new float[S(1f)];
            Exhale(d, 0f, 0.95f, 1f);
            return Loud("breath_out", d, -12.8f);
        }

        static void Inhale(float[] d, float start, float seconds, float amp)
        {
            int s0 = S(start), n = Mathf.Min(S(seconds), d.Length - s0);
            var air = Throat(NoiseBuf(n), (1350f, 1.8f, 0.7f), (2700f, 2.2f, 0.7f), (5000f, 1.8f, 0.4f));
            for (int i = 0; i < n; i++)
            {
                float p = i / (float)n; // swells, then shuts: the chest is full
                d[s0 + i] += amp * air[i] * Mathf.Pow(p, 0.8f) * (1f - Mathf.Pow(p, 6f));
            }
        }

        static void Exhale(float[] d, float start, float seconds, float amp)
        {
            int s0 = S(start), n = Mathf.Min(S(seconds), d.Length - s0);
            var air = Throat(NoiseBuf(n), (620f, 1.8f, 1f), (1300f, 2.2f, 0.65f), (2500f, 2.5f, 0.35f), (4200f, 2f, 0.18f));
            float flutter = R(5f, 8f);
            for (int i = 0; i < n; i++)
            {
                float p = i / (float)n, t = i / (float)Rate;
                d[s0 + i] += amp * air[i] * Mathf.Min(1f, p / 0.1f) * Mathf.Pow(1f - p, 1.4f) * (0.92f + 0.08f * Mathf.Sin(TwoPi * flutter * t));
            }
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
            float[] d = new float[n], stroke = new float[S(0.8f)];
            for (int i = 0; i < stroke.Length; i++)
            {
                float t = i / (float)Rate;
                stroke[i] = Ring(t, 1870f, 0.09f) + Ring(t, 2490f, 0.06f) * 0.6f + Ring(t, 4130f, 0.03f) * 0.3f;
            }
            for (float t0 = 0.01f; t0 < 1.15f; t0 += 1f / 22f)
            {
                int s0 = S(t0);
                float amp = R(0.8f, 1f);
                for (int i = 0; i < stroke.Length && s0 + i < n; i++) d[s0 + i] += amp * stroke[i];
                for (int i = 0; i < S(0.008f); i++) d[s0 + i] += amp * N() * Mathf.Exp(-i / (0.0008f * Rate)) * 0.4f;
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
            return Loud("breaker_trip", d, -8.6f);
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
                    for (int i = s0, end = Mathf.Min(d.Length, s0 + S(0.08f)); i < end; i++)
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

        // ----- the arrival, the money, the fall, the weather -----

        /// <summary>The steel street door on its closer: the leaf booms into the frame, the maglock grabs it, the frame shivers.</summary>
        static AudioClip BuildStreetDoor()
        {
            int n = S(1.4f);
            var body = NoiseBuf(n); Lowpass(body, 260f); Lowpass(body, 380f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = N() * Mathf.Exp(-t / 0.003f) * 0.5f + body[i] * Mathf.Exp(-t / 0.11f) * 6f
                     + Ring(t, 54f, 0.22f) + Ring(t, 131f, 0.16f) * 0.6f + Ring(t, 347f, 0.12f) * 0.35f + Ring(t, 905f, 0.07f) * 0.2f;
            }
            AddRelayHit(d, 0.07f, 0.4f); // the magnet
            for (int k = 0; k < 5; k++) AddTick(d, R(0.1f, 0.4f), R(0.06f, 0.15f), R(1500f, 2600f), R(700f, 1200f));
            return Clip("street_door", d, 0.95f);
        }

        /// <summary>A phone in a jacket pocket: two bursts of the vibration motor against cloth and keys.</summary>
        static AudioClip BuildPhoneBuzz()
        {
            int n = S(1f);
            var cloth = NoiseBuf(n); Bandpass(cloth, 420f, 1f);
            var d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, env = 0f;
                foreach (float t0 in new[] { 0f, 0.48f }) // the motor spins up and runs down
                    if (t > t0 && t < t0 + 0.42f) env = Mathf.Min(1f, (t - t0) / 0.04f) * Mathf.Min(1f, (t0 + 0.42f - t) / 0.08f);
                phase += TwoPi * 172f * (0.8f + 0.2f * env) / Rate;
                float s = Mathf.Sin(phase);
                d[i] = env * (s * 0.6f + Mathf.Max(0f, s) * Mathf.Max(0f, s) * 0.5f + Mathf.Sin(2f * phase) * 0.25f + cloth[i] * Mathf.Max(0f, s) * 1.5f);
            }
            return Clip("phone_buzz", d, 0.5f);
        }

        /// <summary>A few coins and a folded note into a palm.</summary>
        static AudioClip BuildCoins()
        {
            int n = S(0.8f);
            var paper = NoiseBuf(n); Bandpass(paper, 3000f, 0.9f);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = paper[i] * Env(i / (float)Rate, 0f, 0.22f) * 0.5f;
            for (int k = 0; k < 6; k++)
            {
                int s0 = S(0.16f + 0.07f * k + R(0f, 0.04f));
                float f = R(4300f, 6200f), amp = R(0.35f, 0.8f);
                for (int i = s0; i < n; i++)
                {
                    float t = (i - s0) / (float)Rate;
                    d[i] += amp * (Ring(t, f, 0.06f) * 0.6f + Ring(t, f * 1.47f, 0.04f) * 0.4f + Ring(t, f * 2.09f, 0.02f) * 0.25f
                                   + N() * Mathf.Exp(-t / 0.0004f) * 0.4f);
                }
            }
            return Clip("coins", d, 0.6f);
        }

        /// <summary>A cardboard box set down on a rubber mat: a hollow pat and a short slide.</summary>
        static AudioClip BuildBoxDown()
        {
            int n = S(0.5f);
            var board = NoiseBuf(n); Lowpass(board, 900f); Lowpass(board, 1200f);
            var slide = NoiseBuf(n); Bandpass(slide, 1500f, 0.8f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, t2 = t - 0.045f; // one edge, then the whole bottom
                d[i] = board[i] * Mathf.Exp(-t / 0.012f) * 1.5f + Ring(t, 190f, 0.02f) * 0.4f + slide[i] * Env(t, 0.12f, 0.34f) * 0.35f;
                if (t2 > 0f) d[i] += board[i] * Mathf.Exp(-t2 / 0.03f) * 4f + Ring(t2, 118f, 0.045f) * 0.9f + Ring(t2, 265f, 0.025f) * 0.4f;
            }
            return Clip("box_down", d, 0.8f);
        }

        /// <summary>Down on the concrete steps: a shin, then the body and the bag, a palm slapping the edge, cloth.</summary>
        static AudioClip BuildFall()
        {
            int n = S(1.1f);
            var flesh = NoiseBuf(n); Lowpass(flesh, 500f); Lowpass(flesh, 700f);
            var slap = NoiseBuf(n); Bandpass(slap, 1300f, 0.8f);
            var cloth = NoiseBuf(n); Bandpass(cloth, 2400f, 0.7f);
            var d = new float[n];
            foreach (var (t0, amp, f) in new[] { (0f, 0.45f, 105f), (0.16f, 1f, 64f), (0.3f, 0.4f, 88f) })
                for (int i = S(t0); i < n; i++)
                {
                    float t = i / (float)Rate - t0;
                    d[i] += amp * (Ring(t, f, 0.07f) + flesh[i] * Mathf.Exp(-t / 0.05f) * 4f);
                }
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, ts = t - 0.24f;
                d[i] += cloth[i] * (Env(t, 0.05f, 0.6f) + Env(t, 0.55f, 1.05f) * 0.6f) * 0.5f;
                if (ts > 0f) d[i] += slap[i] * Mathf.Exp(-ts / 0.012f) * 1.6f;
            }
            return Clip("fall", d, 0.95f);
        }

        /// <summary>A gust at an old window frame: the air swells, a thin whistle in the gap rises and falls with it.</summary>
        static AudioClip BuildWind(int v)
        {
            float len = R(4.5f, 6f), swell = R(0.35f, 0.55f), whistle = R(620f, 780f);
            int n = S(len);
            var low = NoiseBuf(n); Lowpass(low, 260f); Lowpass(low, 420f);
            var mid = NoiseBuf(n); Bandpass(mid, 560f, 1f);
            var d = new float[n];
            float phase = 0f, rough = 0f;
            for (int i = 0; i < n; i++)
            {
                float p = i / (float)n, t = i / (float)Rate;
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(p, Mathf.Log(0.5f) / Mathf.Log(swell))), 1.5f);
                rough += (N() - rough) * 0.0008f; // slow drift: no two moments of a gust are alike
                float gust = env * (0.75f + 0.25f * Mathf.Sin(TwoPi * 0.9f * t + v) + 6f * rough);
                phase += TwoPi * whistle * (0.85f + 0.3f * gust) / Rate;
                d[i] = low[i] * gust * 3f + mid[i] * gust * gust * 0.9f + Mathf.Sin(phase) * gust * gust * gust * 0.05f;
            }
            return Clip("wind_" + v, d, 0.6f);
        }

        // ---------- helpers ----------

        /// <summary>A push of `seconds` starting at t0 with a total of `amount`: the softer (longer) it is, the fewer highs it wakes.</summary>
        static void Pulse(float[] force, float t0, float seconds, float amount)
        {
            int s0 = S(t0), n = S(seconds);
            for (int i = 0; i < n && s0 + i < force.Length; i++)
                force[s0 + i] += amount / n * (1f - Mathf.Cos(TwoPi * (i + 0.5f) / n));
        }

        /// <summary>A struck body: `force` rings each of its modes (Hz, decay in seconds, gain).</summary>
        static void Strike(float[] d, float[] force, params (float f, float decay, float gain)[] modes)
        {
            foreach (var (f, decay, gain) in modes)
            {
                float w = TwoPi * f / Rate, r = Mathf.Exp(-1f / (decay * Rate));
                float a1 = 2f * r * Mathf.Cos(w), a2 = -r * r, b = gain * Mathf.Sin(w), x1 = 0f, y1 = 0f, y2 = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    float y = a1 * y1 + a2 * y2 + b * x1;
                    x1 = force[i];
                    y2 = y1; y1 = y;
                    d[i] += y;
                }
            }
        }

        /// <summary>Sand or plaster: `grains` tiny impacts between two moments, most of them early and faint.</summary>
        static void Grit(float[] d, float from, float to, int grains, float f0, float amp)
        {
            var g = new float[d.Length];
            for (int k = 0; k < grains; k++)
            {
                float early = R(0f, 1f), size = R(0f, 1f);
                g[Mathf.Min(S(Mathf.Lerp(from, to, early * early)), g.Length - 1)] += (N() > 0f ? 1f : -1f) * (0.1f + 0.9f * size * size * size);
            }
            Bandpass(g, f0, 2f);
            Level(g);
            for (int i = 0; i < d.Length; i++) d[i] += g[i] * amp;
        }

        /// <summary>`source` through a throat: its formants (Hz, Q, gain) side by side, peak 1.</summary>
        static float[] Throat(float[] source, params (float f, float q, float gain)[] formants)
        {
            var o = new float[source.Length];
            foreach (var (f, q, gain) in formants)
            {
                var band = (float[])source.Clone();
                Bandpass(band, f, q);
                for (int i = 0; i < o.Length; i++) o[i] += band[i] * gain;
            }
            return Level(o);
        }

        /// <summary>Scaled in place to a peak of 1, so parts are mixed by plain weights.</summary>
        static float[] Level(float[] d)
        {
            float peak = 1e-9f;
            foreach (float x in d) peak = Mathf.Max(peak, Mathf.Abs(x));
            for (int i = 0; i < d.Length; i++) d[i] /= peak;
            return d;
        }

        /// <summary>The last `fade` samples laid over the first ones (equal power), so the loop point is inside the recording.</summary>
        static float[] Seamless(float[] d, int fade)
        {
            var o = d[..^fade];
            for (int i = 0; i < fade; i++)
            {
                float p = i / (float)fade * Mathf.PI * 0.5f;
                o[i] = d[i] * Mathf.Sin(p) + d[o.Length + i] * Mathf.Cos(p);
            }
            return o;
        }

        /// <summary>The loudest 50 ms as the ear weighs it (BS.1770), mean square.</summary>
        static float Loudest(float[] d, int rate)
        {
            var ear = new MixMeter.KWeighting(rate);
            int window = Mathf.Min(rate / 20, d.Length);
            var squares = new double[d.Length];
            double sum = 0.0, max = 1e-12;
            for (int i = 0; i < d.Length; i++)
            {
                double y = ear.Process(d[i]);
                sum += squares[i] = y * y;
                if (i >= window) sum -= squares[i - window];
                max = System.Math.Max(max, sum);
            }
            return (float)(max / window);
        }

        /// <summary>Through a door: only the lows get out.</summary>
        static void Muffle(float[] d, float cutoff)
        {
            Lowpass(d, cutoff);
            Lowpass(d, cutoff);
        }

        static float N() => (float)(rng.NextDouble() * 2.0 - 1.0);
        static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static int S(float seconds) => Mathf.CeilToInt(seconds * Rate);
        static float Ring(float t, float freq, float decay) =>
            t > 12f * decay ? 0f : Mathf.Sin(TwoPi * freq * t) * Mathf.Exp(-t / decay); // past 12 decays it is under -100 dB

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

        /// <summary>
        /// A clip whose loudest moment is `db` to the ear, whatever its peaks are: takes of one sound match each other, and
        /// what the mix and the creature's distance are tuned to stays put when a sound is made anew.
        /// </summary>
        static AudioClip Loud(string name, float[] d, float db)
        {
            float gain = Mathf.Pow(10f, db / 20f) / Mathf.Sqrt(Loudest(d, Rate)), peak = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float x = d[i] * gain, over = Mathf.Abs(x) - 0.7f;
                if (over > 0f) x = Mathf.Sign(x) * (0.7f + 0.28f * (float)System.Math.Tanh(over / 0.28f)); // a blow too sharp for full scale is rounded off, not turned down
                d[i] = x;
                peak = Mathf.Max(peak, Mathf.Abs(x));
            }
            return Clip(name, d, peak);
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
