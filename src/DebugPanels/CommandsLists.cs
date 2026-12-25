using Il2Cpp;
using UnityEngine;

namespace DebugPanels;

static partial class CommandsDebug
{
    /// <summary>teleport GEAR_Hammer — к вещи на сцене (формат дал пользователь). Варианты — вещи, что лежат на сцене сейчас
    /// (не у игрока и не в контейнере), по одной на вид, без веток, камней, угля, дров и деревяшек (решение пользователя,
    /// 2026-11-05); список обновляется раз в 2 с.</summary>
    static List<(string, string)> TeleportTargets()
    {
        if (Time.unscaledTime - s_TpAt < 2f) return s_Tp;
        s_TpAt = Time.unscaledTime;
        var names = new HashSet<string>();
        foreach (var g in SceneScan.GearItems())
        {
            if (g == null || g.m_InPlayerInventory || g.m_InsideContainer || g.m_IsInSatchel) continue;
            var n = g.name.Replace("(Clone)", "").Trim();
            if (!s_TpHidden.Any(h => n.StartsWith(h, StringComparison.OrdinalIgnoreCase))) names.Add(n);
        }
        return s_Tp = names.Select(n => (n, ContainerDebug.Human(n))).OrderBy(x => x.Item2, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    static List<(string, string)> s_Tp = new();
    static float s_TpAt = -10f;
    static readonly string[] s_TpHidden = { "GEAR_Stick", "GEAR_Stone", "GEAR_Coal", "GEAR_Softwood", "GEAR_Hardwood", "GEAR_ReclaimedWood", "GEAR_Firelog" };

    /// <summary>Сцена сменилась: цели телепорта собраны по прежним объектам — берём заново; travel больше не в полёте.</summary>
    internal static void ResetScene()
    {
        s_Tp = new(); s_TpAt = -10f;
        s_Traveling = false; s_TravelTarget = null;
        if (s_PendingInterior == null) s_TravelDeadline = 0f;   // сторож снят: смена сцены пришла; отложенный вход в подсцену дорабатывает TravelTick
    }

    // Погода и ветер — по-русски; в команду уходит имя игры. Неизвестное имя показывается как есть.
    static List<(string, string)> s_Weather, s_Wind;
    static readonly Dictionary<string, string> s_WeatherRu = new()
    {
        ["Clear"] = "Ясно", ["PartlyCloudy"] = "Переменная облачность", ["Cloudy"] = "Облачно", ["LightSnow"] = "Небольшой снег",
        ["HeavySnow"] = "Сильный снегопад", ["Blizzard"] = "Метель", ["LightFog"] = "Лёгкий туман", ["DenseFog"] = "Густой туман",
        ["ToxicFog"] = "Ядовитый туман", ["ElectrostaticFog"] = "Электростатический туман",
    };
    static readonly Dictionary<string, string> s_WindRu = new()
    {
        ["Calm"] = "Штиль", ["SlightBreeze"] = "Лёгкий ветер", ["Breezy"] = "Ветрено", ["VeryWindy"] = "Сильный ветер", ["Blizzard"] = "Метель",
    };
    static List<(string, string)> Ru(List<(string arg, string shown)> list, Dictionary<string, string> ru) =>
        list.Select(x => (x.arg, ru.TryGetValue(x.arg, out var r) ? r : x.arg)).ToList();

    /// <summary>Сцены из каталогов Addressables, загруженных игрой (основной и DLC): адреса, чей файл — .unity.
    /// Полный список — в UserData/DebugPanels/scenes.txt; в панели — без служебных подсцен (с «_» в имени).</summary>
    static List<(string, string)> CatalogScenes()
    {
        var all = new SortedSet<string>(StringComparer.Ordinal);
        try
        {
            var e = UnityEngine.AddressableAssets.Addressables.ResourceLocators.GetEnumerator();
            while (e.Cast<Il2CppSystem.Collections.IEnumerator>().MoveNext())
            {
                var map = e.Current?.TryCast<UnityEngine.AddressableAssets.ResourceLocators.ResourceLocationMap>();
                if (map?.Locations == null) continue;
                foreach (var kv in map.Locations)
                {
                    if (kv.Value == null) continue;
                    int count = kv.Value.Cast<Il2CppSystem.Collections.Generic.ICollection<UnityEngine.ResourceManagement.ResourceLocations.IResourceLocation>>().Count;
                    for (int i = 0; i < count; i++)
                    {
                        var id = kv.Value[i]?.InternalId;
                        if (id != null && id.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) all.Add(Path.GetFileNameWithoutExtension(id));
                    }
                }
            }
        }
        catch (Exception ex) { MelonLoader.MelonLogger.Warning("[DebugPanels] сцены из каталогов: " + ex.Message); }
        try { File.WriteAllLines(Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "DebugPanels", "scenes.txt"), all); } catch (Exception ex) { DebugPanelsMod.WarnOnce("DP scenes.txt не записан: " + ex.Message); }
        MelonLoader.MelonLogger.Msg($"[DebugPanels] сцен в каталогах: {all.Count} (UserData/DebugPanels/scenes.txt)");
        return all.Where(n => !n.Contains('_')).Select(n => (n, n)).ToList();
    }

    /// <summary>scene: регионы из перечня игры (GameRegion).
    /// RandomRegion и FutureRegion — служебные значения, не регионы (заметил пользователь, 2026-11-05): не показываем.</summary>
    /// Если в игре есть команда scene_list (подсказал пользователь) — список берём из её ответа: там и сцены DLC
    /// (архипелаг Котёл), которых нет в GameRegion. Сырой ответ — в лог.</summary>
    static List<(string, string)> SceneTargets()
    {
        if (s_Scenes != null) return s_Scenes;
        try
        {
            if (uConsole.m_CommandsList.Contains("scene_list"))
            {
                var raw = GameConsole.Run("scene_list");
                MelonLoader.MelonLogger.Msg("[DebugPanels] scene_list: " + raw);
                var names = System.Text.RegularExpressions.Regex.Matches(raw ?? "", @"[A-Za-z][A-Za-z0-9_]{3,}")
                    .Select(m => m.Value).Where(n => n.Contains("Region") || n.Contains("Zone") || n.Contains('_') || char.IsUpper(n[0]))
                    .Distinct().OrderBy(n => n, StringComparer.Ordinal).Select(n => (n, n)).ToList();
                if (names.Count > 3) return s_Scenes = names;
            }
        }
        catch (Exception ex) { MelonLoader.MelonLogger.Warning("[DebugPanels] scene_list: " + ex.Message); }
        var cat = CatalogScenes();
        if (cat.Count > 0) return s_Scenes = cat;
        return s_Scenes = EnumNames(typeof(GameRegion))
            .Where(x => !x.Item1.StartsWith("Random", StringComparison.OrdinalIgnoreCase) && !x.Item1.StartsWith("Future", StringComparison.OrdinalIgnoreCase)).ToList();
    }
    static List<(string, string)> s_Scenes;
    static readonly Dictionary<string, string> s_SceneRu = new();

    /// <summary>Русское название сцены — как на экране загрузки (InterfaceManager.GetNameForScene; решение пользователя,
    /// 2026-11-05). Нет названия или игра вернула то же имя/ключ — null.</summary>
    internal static string SceneRu(string scene)
    {
        if (s_SceneRu.TryGetValue(scene, out var v)) return v;
        try { v = InterfaceManager.GetNameForScene(scene); } catch { v = null; }
        if (string.IsNullOrWhiteSpace(v) || v == scene || v.Contains('_')) v = null;
        return s_SceneRu[scene] = v;
    }

    /// <summary>Сцена наружной локации: регион, переходная зона или участок пути. Это группа «Регионы» в scene и полный список travel.</summary>
    internal static bool IsRegionScene(string n) => n.EndsWith("Region") || n.Contains("TransitionZone") || n.StartsWith("IslandATrackSection");

    /// <summary>Список локаций для scene и travel (структура одинаковая, разное действие и Id): две подгруппы
    /// «Регионы» (…Region, переходные зоны, участки пути архипелага) и «Подсцены» (дома, пещеры, тайники, по регионам);
    /// главное меню не показываем. Строка локации выполняет команду name с именем сцены.</summary>
    static void LocationRows(SelectList l, List<ListRow> rows, string parentKey, string px, int depth, Action<bool> fav, string star, string name)
    {
        var all = SceneTargets().Select(x => x.Item1).Where(n => n != "MainMenu").ToList();
        var subKey = px + "sub:" + name;
        bool open = l.IsOpen(subKey);
        rows.Add(new ListRow { Id = px + "c:" + name, Group = parentKey, Child = true, Sign = open ? "[−]" : "[+]", Fav = fav,
            Text = $"{Ind(depth)}{name} ({all.Count}){star}{Res(name)}", Expand = subKey, Hint = "раскрыть/свернуть" });
        if (!open) return;
        var cmp = StringComparer.CurrentCultureIgnoreCase;

        // Раскрываемая подгруппа; true — раскрыта.
        bool Folder(string key, string parent, int d, string title, int count)
        {
            bool o = l.IsOpen(key);
            rows.Add(new ListRow { Id = key, Group = parent, Child = true, Sign = o ? "[−]" : "[+]",
                Text = $"{Ind(d)}{title} ({count})", Expand = key, Hint = "раскрыть/свернуть" });
            return o;
        }

        // Сцены: левая колонка — русское название, правая серым — имя сцены (решение пользователя, 2026-11-05).
        void Scenes(IEnumerable<string> list, string parent, int d)
        {
            foreach (var s in list.OrderBy(n => SceneRu(n) ?? n, cmp))   // по алфавиту видимого названия
            {
                var a = s;
                rows.Add(new ListRow { Id = $"{px}s:{name}:{s}", Group = parent, Child = true, Sign = "└",
                    Text = $"{Ind(d)}{SceneRu(s) ?? s}\v<color=#c8c8c8>{s}</color>",
                    Hint = name == "scene" ? "загрузить сцену" : "перейти штатным путём",
                    Teleport = () => s_Result[name] = GameConsole.Run($"{name} {a}") });
            }
        }

        var regions = all.Where(IsRegionScene).ToList();
        var regKey = px + name + ":Регионы";
        if (regions.Count > 0 && Folder(regKey, subKey, depth + 1, "Регионы", regions.Count)) Scenes(regions, regKey, depth + 2);

        // Подсцены — по регионам, к которым относятся (InterfaceManager.GetRegionForScene; решение пользователя, 2026-11-05).
        var subs = all.Where(n => !IsRegionScene(n)).ToList();
        var subsKey = px + name + ":Подсцены";
        if (subs.Count == 0 || !Folder(subsKey, subKey, depth + 1, "Подсцены", subs.Count)) return;
        foreach (var g in subs.GroupBy(RegionOf).Select(g => (title: g.Key == null ? "Без региона" : SceneRu(g.Key) ?? g.Key, list: g.ToList()))
                     .OrderBy(g => g.title == "Без региона" ? 1 : 0).ThenBy(g => g.title, cmp))
        {
            var key = px + name + ":Подсцены:" + g.title;
            if (Folder(key, subsKey, depth + 2, g.title, g.list.Count)) Scenes(g.list, key, depth + 3);
        }
    }

    static readonly Dictionary<string, string> s_RegionOf = new();

    /// <summary>Регион, к которому относится подсцена (функция игры); не знает — null.</summary>
    static string RegionOf(string scene)
    {
        if (s_RegionOf.TryGetValue(scene, out var r)) return r;
        try { r = InterfaceManager.GetRegionForScene(scene); } catch { r = null; }
        if (string.IsNullOrWhiteSpace(r) || r == scene) r = null;
        return s_RegionOf[scene] = r;
    }
}
