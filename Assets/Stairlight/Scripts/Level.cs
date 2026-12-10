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

        [Header("Вид")]
        [Tooltip("Краска на стенах до половины")] public Color Paint = new(0.17f, 0.33f, 0.23f);
        public Color LampColor = new(1f, 0.8f, 0.58f);

        /// <summary>The concept's table: Хрущёвка, Панелька, Общага, Новостройка, Свой дом.</summary>
        public static Level[] Defaults() => new[]
        {
            new Level
            {
                Name = "Хрущёвка", Floors = 5, CreatureSecondsPerFloor = 7f,
                Comment = "Домофон не работает. Свет на лестнице по кнопкам, горит недолго.",
                Intro = "Играйте в наушниках\n\nWASD — идти     E — свет     Shift — бежать     ПКМ (держать) — прислушаться",
            },
            new Level
            {
                Name = "Панелька", Floors = 9, CreatureSecondsPerFloor = 6f,
                Matches = 2, Stashes = 6, Grates = 2, Trash = true, Orders = 2, Paint = new(0.2f, 0.29f, 0.4f),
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
                Paint = new(0.33f, 0.22f, 0.13f),
                Comment = "Если снизу кто-то идёт, не ждите. Поднимайтесь.",
                Intro = "Не все кнопки работают. У вас ключи соседа, номер квартиры на брелоке.\n\n" +
                        "E у его двери — спрятаться     E у звонка — позвонить\nE (держать) у сожжённой кнопки — ковырять контакт",
            },
            new Level
            {
                Name = "Новостройка", Floors = 16, CreatureSecondsPerFloor = 5f,
                PhoneSeconds = 24f, Stashes = 10, Grates = 3, Doorbells = true, BurntLamps = 0.25f, MotionSensors = true, Orders = 4,
                Paint = new(0.5f, 0.46f, 0.38f), LampColor = new(0.86f, 0.93f, 1f),
                Comment = "Я открою сразу. Только не останавливайтесь.",
                Intro = "Свет включают датчики движения, и не все лампы целы.\n\n" +
                        "Q — фонарик на телефоне     E (держать) под тёмной лампой — стучать по ней, пока не загорится",
            },
            new Level
            {
                Name = "Свой дом", Floors = 9, CreatureSecondsPerFloor = 4.5f,
                Matches = 1, Stashes = 6, Grates = 2, PhoneSeconds = 12f, NeighbourKeys = true, Doorbells = true, Trash = true,
                BrokenButtons = 0.15f, BurntLamps = 0.15f, Mimic = true, Orders = 2, Paint = new(0.16f, 0.3f, 0.29f),
                Intro = "Вы здесь живёте.",
            },
        };
    }
}
