using Il2Cpp;
using UnityEngine;

namespace DebugPanels;

static partial class CommandsDebug
{
    // ===== Избранное (решение пользователя, 2026-11-05): группа наверху; + добавляет группу или команду, − убирает.
    // Внутри — та же иерархия. Хранится в UserData/DebugPanels/favorites.txt: строки «g:группа» и «c:команда». =====

    static List<string> s_Fav;
    static string FavFile => Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "DebugPanels", "favorites.txt");

    static List<string> Fav()
    {
        if (s_Fav != null) return s_Fav;
        s_Fav = new List<string>();
        try { if (File.Exists(FavFile)) s_Fav.AddRange(File.ReadAllLines(FavFile).Select(x => x.Trim()).Where(x => x.Length > 2)); }
        catch (Exception ex) { MelonLoader.MelonLogger.Warning("[DebugPanels] избранное не прочитано: " + ex.Message); }
        return s_Fav;
    }

    /// <summary>Путь к строке: родители по порядку (ключ «Избранного» и ключи всех его детей).</summary>
    sealed class FavPath : List<(string parent, Func<IEnumerable<string>> kids)>
    {
        public FavPath() { }
        public FavPath(FavPath up, string parent, Func<IEnumerable<string>> kids) { if (up != null) AddRange(up); Add((parent, kids)); }
    }

    /// <param name="path">Для − по одной (решение пользователя, 2026-11-05): если добавлен родитель целиком, он заменяется
    /// своими детьми (на каждом уровне вниз по пути), а затем убирается сама строка.</param>
    static Action<bool> FavAction(string favKey, FavPath path = null) => plus =>
    {
        var f = Fav();
        if (plus)
        {
            if (f.Contains(favKey)) return;
            f.Add(favKey);
        }
        else if (!f.Remove(favKey))
        {
            bool expanded = false;
            if (path != null)
                foreach (var (parent, kids) in path)
                    if (f.Remove(parent)) { expanded = true; foreach (var k in kids()) if (!f.Contains(k)) f.Add(k); }
            if (!expanded) return;
            f.Remove(favKey);
        }
        try { Directory.CreateDirectory(Path.GetDirectoryName(FavFile)); File.WriteAllLines(FavFile, f); }
        catch (Exception ex) { MelonLoader.MelonLogger.Warning("[DebugPanels] избранное не сохранено: " + ex.Message); }
    };

    static string Ind(int depth) => new string(' ', depth * 4);
    static string Star(string favKey) => Fav().Contains(favKey) ? "  <color=#ffd84a>★</color>" : "";   // звёздочка жёлтая

    /// <summary>Что в «Избранном» — зелёным и там, и в основном списке (решение пользователя, 2026-11-05): первая строчка строки.</summary>
    /// <param name="parent">Строка-родитель в «Избранном», показанная ради добавленного внутри, — тоже зелёная
    /// (решение пользователя, 2026-11-05); в основном списке такие не красятся.</param>
    static void Green(ListRow r, string favKey, bool parent = false)
    {
        if (!parent && !Fav().Contains(favKey)) return;
        int nl = r.Text.IndexOf('\n');
        r.Text = nl < 0 ? $"<color=#7be07b>{r.Text}</color>" : $"<color=#7be07b>{r.Text[..nl]}</color>{r.Text[nl..]}";
    }
}
