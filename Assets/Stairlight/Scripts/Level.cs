using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// One подъезд of the concept: the building, the creature's pace, what the player carries and what is
    /// wrong with the stairwell. The five of the concept are in <see cref="Defaults"/>; after «Дома.» the next
    /// one opens, after the last the first.
    /// </summary>
    [System.Serializable]
    public class Level
    {
        /// <summary>
        /// The one thing in a подъезд that is never explained: a shadow by the chute (Хрущёвка), a peephole that goes
        /// dark and a door left ajar behind you (Панелька), someone smoking at a window in the dark (Общага), the lift
        /// that comes by itself and goes down to the basement (Новостройка), your own door on the wrong floor (Свой дом).
        /// None of it touches the creature or tells a lie about it.
        /// </summary>
        public enum ScareKind { None, Silhouette, Peephole, Smoker, Lift, Doppelganger }

        public string Name = "Хрущёвка";
        [Tooltip("Текст под названием, пока гаснет заставка")] [TextArea(2, 4)] public string Intro = "";
        [Tooltip("Комментарий клиента к последнему заказу, на заставке под адресом")] [TextArea(1, 3)] public string Comment = "";
        [Min(2)] public int Floors = 5;
        [Tooltip("Секунд на этаж, пока темно")] public float CreatureSecondsPerFloor = 7f;

        [Header("Что у игрока")]
        [Tooltip("Спичек в коробке (F): 4 с слабого света, но существо слышит чирканье")] public int Matches;
        [Tooltip("Заряд телефона, секунд фонарика (Q): до 6 с за раз, заряд не восстанавливается")] public float PhoneSeconds;
        [Tooltip("Ключи соседа: один раз спрятаться в его квартире на 15 с, но внутри может быть что-то хуже")]
        public bool NeighbourKeys;
        [Tooltip("Звонки у дверей: отвлекают существо на этаж, но это шум, и сосед может разозлиться")] public bool Doorbells;
        [Tooltip("Посылок по пути (кроме последнего заказа наверху), все обязательны: последний заказчик откроет, только когда они " +
                 "доставлены. Позвонить и ждать жильца — чаевые; оставить у двери — без них, но не больше ThresholdDrops (GameDirector) " +
                 "за подъезд; ушёл до того, как открыли, — звонить снова")]
        [Min(0)] public int Orders;

        [Header("Что в подъезде")]
        [Tooltip("Мусор на лестнице: наступил — шум, как от бега")] public bool Trash;
        [Tooltip("Доля сожжённых кнопок: щёлкают, свет не включают")] [Range(0f, 0.5f)] public float BrokenButtons;
        [Tooltip("Доля перегоревших ламп: реле щёлкает, света нет")] [Range(0f, 0.5f)] public float BurntLamps;
        [Tooltip("Датчики движения вместо кнопок: свет горит, пока рядом двигаются")] public bool MotionSensors;
        [Tooltip("Существо повторяет звуки игрока — со своего места")] public bool Mimic;
        [Tooltip("Приоткрытых щитков на средних площадках (кроме первой): держать E — шарить. Четыре попытки по " +
                 "StashSearchSeconds (GameDirector), спичку находит 60/45/30/20%. Шорох заглушает существо")] [Min(0)] public int Stashes;
        [Tooltip("Раздвижных решёток у подножия пролётов на средних площадках: подняться на ступеньку и держать E — задвинуть " +
                 "за собой. Существо ломает её 10–15 с своей темноты (GrateBreakMin/MaxSeconds в GameDirector), грохот выдаёт, где оно; " +
                 "после взлома оно рывком нагоняет половину этого времени (GateRage у существа)")] [Min(0)] public int Grates;
        [Tooltip("Лифтовой холл за площадкой: проём в простенке, слева лифт, прямо — третья квартира (всего три на этаже). E у лифта — вызвать, в кабине E на кнопке этажа — ехать. Быстрее ног, " +
                 "но гремит на весь подъезд (существо спешит) и может застрять между этажами (Lift.StuckChance)")]
        public bool Elevator;

        [Tooltip("Коридор общаги: площадка продолжается коридором, по три двери с каждой стороны (шесть на этаже), кнопка света " +
                 "на стене у пролёта вверх. С лифтом не сочетается: лифтовой холл занимает то же место")]
        public bool Corridor;

        [Header("Страшное")]
        [Tooltip("Одна необъяснимая сцена за подъезд. Существо она не трогает и о нём не врёт")] public ScareKind Scare;

        [Header("Вид")]
        [Tooltip("Краска на стенах до половины")] public Color Paint = new(0.17f, 0.33f, 0.23f);
        public Color LampColor = new(1f, 0.8f, 0.58f);

        public Level Clone() => (Level)MemberwiseClone();

        /// <summary>
        /// The morning after the last night: the same house (`home`) with nothing wrong in it. No parcels, nothing in
        /// the pockets, every button and bulb whole; the creature asleep in the basement. Down and out.
        /// </summary>
        public static Level Morning(Level home)
        {
            var m = home.Clone();
            m.Name = "Утро";
            m.Comment = "";
            m.Intro = "7:40. Смена в девять.\nСвет на лестнице по кнопкам, как всегда.";
            m.Matches = 0;
            m.PhoneSeconds = 0f;
            m.NeighbourKeys = false;
            m.Doorbells = false;
            m.Orders = 0;
            m.BrokenButtons = 0f;
            m.BurntLamps = 0f;
            m.MotionSensors = false;
            m.Mimic = false;
            m.Stashes = 0;
            m.Grates = 0;
            m.Elevator = false;
            m.Scare = ScareKind.None;
            return m;
        }

        /// <summary>The concept's table: Хрущёвка, Панелька, Общага, Новостройка, Свой дом.</summary>
        public static Level[] Defaults() => new[]
        {
            new Level
            {
                Name = "Хрущёвка", Floors = 5, CreatureSecondsPerFloor = 7f, Scare = ScareKind.Silhouette,
                Comment = "Домофон не работает. Свет на лестнице по кнопкам, горит недолго.",
                Intro = "Играйте в наушниках\n\nWASD — идти     E — свет     Shift — бежать     ПКМ (держать) — прислушаться",
            },
            new Level
            {
                Name = "Панелька", Floors = 9, CreatureSecondsPerFloor = 6f,
                Matches = 2, Stashes = 6, Grates = 2, Trash = true, Orders = 2, Paint = new(0.2f, 0.29f, 0.4f), Scare = ScareKind.Peephole,
                Comment = "Лифт не работает, извините. В темноте не стойте.",
                Intro = "На лестнице мусор. Спичек мало, кто-то держит их в щитках.\n\n" +
                        "E у двери с посылкой — позвонить и ждать     E ещё раз — оставить у порога\n" +
                        "F — чиркнуть спичкой     E (держать) у открытого щитка — шарить\n" +
                        "E (держать) с лестницы у решётки — задвинуть её за собой",
            },
            new Level
            {
                Name = "Общага", Floors = 9, CreatureSecondsPerFloor = 5.5f,
                Matches = 1, Stashes = 6, Grates = 2, NeighbourKeys = true, Doorbells = true, Trash = true, BrokenButtons = 0.3f, Orders = 3,
                Corridor = true, Paint = new(0.33f, 0.22f, 0.13f), Scare = ScareKind.Smoker,
                Comment = "Если снизу кто-то идёт, не ждите. Поднимайтесь.",
                Intro = "Не все кнопки работают. У вас ключи соседа, номер квартиры на брелоке.\n\n" +
                        "E у его двери — спрятаться     E у звонка — позвонить\nE (держать) у сожжённой кнопки — ковырять контакт",
            },
            new Level
            {
                Name = "Новостройка", Floors = 16, CreatureSecondsPerFloor = 5f,
                PhoneSeconds = 24f, Stashes = 10, Grates = 3, Doorbells = true, BurntLamps = 0.25f, MotionSensors = true, Orders = 4,
                Elevator = true, Scare = ScareKind.Lift,
                Paint = new(0.5f, 0.46f, 0.38f), LampColor = new(0.86f, 0.93f, 1f),
                Comment = "Я открою сразу. Только не останавливайтесь.",
                Intro = "Свет включают датчики движения, и не все лампы целы. Лифт ходит, но гремит и застревает.\n\n" +
                        "Q — фонарик на телефоне     E (держать) под тёмной лампой — стучать по ней, пока не загорится\n" +
                        "E у лифта — вызвать     в кабине E на кнопке — ехать на этот этаж",
            },
            new Level
            {
                Name = "Свой дом", Floors = 9, CreatureSecondsPerFloor = 4.5f,
                Matches = 1, Stashes = 6, Grates = 2, PhoneSeconds = 12f, NeighbourKeys = true, Doorbells = true, Trash = true,
                BrokenButtons = 0.15f, BurntLamps = 0.15f, Mimic = true, Orders = 2, Paint = new(0.16f, 0.3f, 0.29f),
                Scare = ScareKind.Doppelganger,
                Intro = "Вы здесь живёте.",
            },
        };
    }
}
