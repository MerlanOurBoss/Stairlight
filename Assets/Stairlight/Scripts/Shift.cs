using System.Collections.Generic;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// «Смена»: address after address, until it catches you. Each address is a подъезд made from a seed: the day's
    /// (the same for everyone that day, yyyyMMdd) or a random one. The first are short and kind, then the house gets
    /// taller, the creature quicker, and the troubles of the story's подъезды come in more and more of them together.
    /// The tips of the whole shift are its score. The same seed and address always give the same building.
    /// </summary>
    public static class Shift
    {
        static readonly string[] Streets =
        {
            "ул. Абая", "пр. Райымбека", "ул. Толе би", "мкр. Аксай-4", "ул. Жандосова", "мкр. Орбита-2", "ул. Шевченко",
            "мкр. Таугуль", "ул. Сатпаева", "мкр. Жетысу-3", "ул. Розыбакиева", "мкр. Алмагуль", "ул. Майлина", "мкр. Казахфильм",
        };

        static readonly string[] Comments =
        {
            "Домофон не работает, дверь открыта.", "Позвоните, как подниметесь. Свет у нас по кнопкам.",
            "Сдачи не надо.", "Звонок не работает, стучите.", "Только не на коврик, у нас кот.",
            "На лестнице не задерживайтесь.", "Если свет погаснет — не останавливайтесь.", "Я жду у двери.",
            "Подъезд с торца, третий.", "Лифт не работает. Как всегда.", "Не звоните соседям, пожалуйста.",
            "Быстрее, пожалуйста.",
        };

        static readonly Color[] Paints =
        {
            new(0.17f, 0.33f, 0.23f), new(0.2f, 0.29f, 0.4f), new(0.33f, 0.22f, 0.13f), new(0.5f, 0.46f, 0.38f),
            new(0.16f, 0.3f, 0.29f), new(0.36f, 0.16f, 0.15f), new(0.3f, 0.32f, 0.18f),
        };

        static readonly Level.ScareKind[] Scares =
            { Level.ScareKind.Silhouette, Level.ScareKind.Peephole, Level.ScareKind.Smoker, Level.ScareKind.Lift };

        /// <summary>Today's shift: the date as a number, 20261211.</summary>
        public static int DailySeed(System.DateTime day) => day.Year * 10000 + day.Month * 100 + day.Day;

        /// <summary>"11.12" from a daily seed.</summary>
        public static string Date(int dailySeed) => $"{dailySeed % 100:00}.{dailySeed / 100 % 100:00}";

        /// <summary>The layout seed of an address (doors, stashes, parcels): never 0, which means «random» to the director.</summary>
        public static int LayoutSeed(int seed, int address) => Hash(seed, address + 7919) % 2147483646 + 1;

        /// <summary>
        /// The seed and the address mixed into one well-spread number: System.Random from neighbouring seeds starts
        /// out nearly the same, and the addresses of a shift are neighbours.
        /// </summary>
        static int Hash(int seed, int address)
        {
            uint h = unchecked((uint)seed * 0x9E3779B1u ^ (uint)address * 0x85EBCA77u);
            h ^= h >> 16;
            h = unchecked(h * 0x7FEB352Du);
            h ^= h >> 15;
            h = unchecked(h * 0x846CA68Bu);
            h ^= h >> 16;
            return (int)(h & 0x7FFFFFFF);
        }

        /// <summary>Address `address` (from 1) of the shift `seed`.</summary>
        public static Level Make(int seed, int address)
        {
            var r = new System.Random(Hash(seed, address));
            float hard = Mathf.Clamp01((address - 1) / 7f); // 0 at the first address, 1 from the eighth
            int[] floorsPool = address <= 1 ? new[] { 5 } : address <= 2 ? new[] { 5, 9 } : address <= 4 ? new[] { 5, 9, 9, 12 } : new[] { 9, 9, 12, 16, 16 };
            int floors = floorsPool[r.Next(floorsPool.Length)];
            bool Roll(float p) => r.NextDouble() < p;
            float p = Mathf.Lerp(0.15f, 0.8f, hard);

            var level = new Level
            {
                Name = $"{Streets[r.Next(Streets.Length)]}, {r.Next(2, 180)}, подъезд {r.Next(1, 7)}",
                Floors = floors,
                CreatureSecondsPerFloor = Mathf.Max(4.3f, 7f - 0.4f * (address - 1)) + (float)(r.NextDouble() * 0.6 - 0.3),
                Comment = Comments[r.Next(Comments.Length)],
                Paint = Paints[r.Next(Paints.Length)],
                Orders = Mathf.Min(4, 1 + address / 2, floors - 2),
            };
            bool tall = floors >= 9;
            level.Trash = Roll(p);
            level.MotionSensors = floors >= 12 && Roll(0.6f);
            level.Elevator = floors >= 12 && Roll(0.65f);
            level.BrokenButtons = !level.MotionSensors && Roll(p) ? Mathf.Lerp(0.1f, 0.3f, hard) : 0f;
            level.BurntLamps = tall && Roll(p * (level.MotionSensors ? 1f : 0.5f)) ? Mathf.Lerp(0.1f, 0.25f, hard) : 0f;
            level.PhoneSeconds = level.MotionSensors || level.BurntLamps > 0f || Roll(0.2f) ? 12f + r.Next(4) * 4f : 0f;
            level.Stashes = tall && Roll(p + 0.2f) ? floors / 2 + 1 + r.Next(3) : 0;
            level.Matches = level.Stashes > 0 || level.Trash ? 1 + r.Next(2) : r.Next(2);
            level.Grates = tall && Roll(p) ? 1 + r.Next(Mathf.Max(1, floors / 5)) : 0;
            level.Doorbells = Roll(p);
            level.NeighbourKeys = tall && Roll(p * 0.7f);
            level.Mimic = address >= 4 && Roll(0.35f);
            if (level.MotionSensors) level.LampColor = new(0.86f, 0.93f, 1f);
            if (Roll(0.35f))
            {
                var scare = Scares[r.Next(Scares.Length)];
                level.Scare = scare == Level.ScareKind.Lift && !level.Elevator ? Level.ScareKind.Silhouette : scare;
            }
            level.Intro = Intro(level, address);
            return level;
        }

        /// <summary>What there is in this подъезд, and the keys for it: a short line of troubles, then the hints.</summary>
        static string Intro(Level l, int address)
        {
            var what = new List<string> { $"{l.Floors} этажей" };
            if (l.Trash) what.Add("мусор на лестнице");
            if (l.BrokenButtons > 0f) what.Add("сожжённые кнопки");
            if (l.MotionSensors) what.Add("датчики движения");
            if (l.BurntLamps > 0f) what.Add("перегоревшие лампы");
            if (l.Grates > 0) what.Add("решётки");
            if (l.Stashes > 0) what.Add("спички в щитках");
            if (l.NeighbourKeys) what.Add("ключи соседа");
            if (l.Elevator) what.Add("лифт");
            if (l.Mimic) what.Add("эхо");
            var keys = new List<string>();
            if (address == 1) keys.Add("WASD — идти     E — свет     Shift — бежать     ПКМ (держать) — прислушаться");
            keys.Add("E у двери с посылкой — позвонить     E ещё раз — оставить у порога");
            var more = new List<string>();
            if (l.Matches > 0) more.Add("F — спичка");
            if (l.PhoneSeconds > 0f) more.Add("Q — фонарик");
            if (l.Stashes > 0) more.Add("E (держать) у щитка — шарить");
            if (l.Grates > 0) more.Add("E (держать) у решётки — задвинуть");
            if (l.NeighbourKeys) more.Add("E у двери соседа — спрятаться");
            if (l.Doorbells) more.Add("E у звонка — позвонить");
            if (l.BrokenButtons > 0f) more.Add("E (держать) у сожжённой кнопки — ковырять");
            if (l.BurntLamps > 0f) more.Add("E (держать) под тёмной лампой — стучать");
            if (l.Elevator) more.Add("E у лифта — вызвать, в кабине — этаж");
            for (int i = 0; i < more.Count; i += 3) keys.Add(string.Join("     ", more.GetRange(i, Mathf.Min(3, more.Count - i))));
            return string.Join(", ", what) + ".\n\n" + string.Join("\n", keys);
        }
    }
}
