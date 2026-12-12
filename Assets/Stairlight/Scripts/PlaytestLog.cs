using System.IO;
using System.Text;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// One line per attempt in playtest.csv (persistentDataPath), for the playtest: who played, how it
    /// ended, the time per floor, how much light was left at each next button, how often the player
    /// listened, and the answers to "on which floor is it?". Separator ';', opens in Excel as is.
    /// </summary>
    public static class PlaytestLog
    {
        public const string Header =
            "дата;кто;итог;время_с;в_темноте_с;нажатий;время_на_этаж_с;запас_света_с;средний_запас_с;" +
            "мин_дистанция_этажей;прислушиваний;слушал_с;бежал_с;падений;угадал_этаж;вопросов;ответы;свет_с;существо_с_на_этаж;" +
            "шаг_бегом_съедает_с;seed;уровень;шумов;звонков;пряток;спичек_осталось;заряд_с;выбило_пробки;" +
            "нашёл_спичек;шарил_с;шарил_в_темноте_с;слушал_у_щитка;починил_света;чинил_с;запер_решёток;оно_у_решёток_с;" +
            "посылок;в_руки;у_порога;сорвал;чаевые_тг;ждал_у_двери_с;ждал_в_темноте_с;жильцы_идут_с;рывков;замираний;кошелёк_тг;спичек_из_ларька;заряд_из_ларька_с;" +
            "лифт_поездок;лифт_застрял;страшное";

        public static string FilePath => Path.Combine(Application.persistentDataPath, "playtest.csv");

        public static void Append(string row)
        {
            try
            {
                bool fresh = !File.Exists(FilePath);
                // BOM on a new file, so Excel reads the Cyrillic headers as UTF-8.
                File.AppendAllText(FilePath, (fresh ? Header + "\n" : "") + row + "\n", new UTF8Encoding(fresh));
            }
            catch (IOException e)
            {
                Debug.LogWarning($"[Stairlight] Playtest log not written: {e.Message}");
            }
        }
    }
}
