using Il2Cpp;
using UnityEngine;

namespace DebugPanels;

static partial class CommandsDebug
{
    // ===== add: группы → вещи (решение пользователя, 2026-11-05). Группа — вкладка инвентаря игры (GearItemData.m_Type);
    // еда делится по признакам FoodItem (напитки, рыба, мясо, природная), одежда — по месту и слою ClothingItem
    // (носки ≠ обувь, кальсоны ≠ штаны, кофты ≠ куртки). Всё — со свойств самой вещи, не по названию. =====

    static List<(string group, List<(string gear, string name, bool stackable, string desc)> gear)> s_Add;
    static int s_AddCount = 1;

    /// <summary>Выбор перешёл на другую строку — количество снова 1, оно не запоминается.</summary>
    static void ResetAddCount() => s_AddCount = 1;

    /// <summary>Добавить вещь: стакаемую — одной командой с количеством, нестакаемую — столько раз по одной
    /// (носки, одежда: у игры `add` без числа кладёт ровно одну вещь).</summary>
    static void AddRun(string gear, bool stackable)
    {
        try
        {
            var n = Mathf.Clamp(s_AddCount, 1, 99);
            if (stackable)
            {
                var cmd = n > 1 ? $"add {gear} {n}" : $"add {gear}";
                var r = GameConsole.Run(cmd);
                s_Result["add"] = cmd + (string.IsNullOrWhiteSpace(r) ? "" : ": " + r);
                return;
            }

            string last = null;
            for (var i = 0; i < n; i++) last = GameConsole.Run($"add {gear}");
            s_Result["add"] = (n > 1 ? $"add {gear} ×{n}" : $"add {gear}") + (string.IsNullOrWhiteSpace(last) ? "" : ": " + last);
        }
        catch (Exception ex) { s_Result["add"] = "ошибка " + ex.Message; }
    }

    static string TabName(string type)
    {
        // Вкладок бывает несколько («Tool, Firestarting») — берём первую, как её указывает игра.
        var t = type.Split(',')[0].Trim().ToLowerInvariant();
        if (t == "other") return "Прочее";
        if (t.Contains("food")) return "Еда";
        if (t.Contains("cloth")) return "Одежда";
        if (t.Contains("firstaid") || t.Contains("medic")) return "Лекарства";
        if (t.Contains("firestart") || t.Contains("fire")) return "Розжиг";
        if (t.Contains("tool")) return "Инструменты";
        if (t.Contains("material")) return "Материалы";
        return type;
    }

    /// <summary>Тип вещи по её свойствам (как группы add): вкладка инвентаря, у еды и одежды — подгруппа; рецепты и чертежи — свои.
    /// wood — ещё и «Дрова» (панель лута F2, решение пользователя, 2026-11-05): топливо, не растопка, горит от 45 минут.</summary>
    internal static string TypeOf(GearItem gi, bool wood = false)
    {
        var go = gi.gameObject;
        if (go.GetComponent<Il2CppTLD.Cooking.RecipeItem>() != null || go.GetComponent<BlueprintItemUnlock>() != null) return "Рецепты и чертежи";
        var food = go.GetComponent<FoodItem>();
        if (food != null) return "Еда: " + FoodSub(food, gi);
        var cloth = go.GetComponent<ClothingItem>();
        if (cloth != null) return "Одежда: " + ClothingSub(cloth);
        var tab = TabName(gi.GearItemData != null ? gi.GearItemData.m_Type.ToString() : "Прочее");
        if (wood)
        {
            // Берёзовая кора — к лекарствам (из неё чай; решение пользователя, 2026-11-05): своего признака у неё нет, по заготовке.
            if (go.name.Replace("(Clone)", "").Trim() == "GEAR_BarkTinder") return "Лекарства";
            if (go.GetComponent<FlareItem>() != null) return "Розжиг";   // фальшфейеры (решение пользователя, 2026-11-05)
            // Дрова (решение пользователя, 2026-11-05): всё топливо из материалов и розжига — древесина, поленья, трут;
            // огниво и спички (то, чем разжигают) остаются в «Розжиге»; книги (вкладка инструментов) — не дрова.
            if (go.GetComponent<FuelSourceItem>() != null && go.GetComponent<FireStarterItem>() == null && (tab == "Материалы" || tab == "Розжиг"))
                return "Дрова";
        }
        return tab;
    }

    /// <summary>Мясо и рыба — сырые отдельно от приготовленных (решение пользователя, 2026-11-05): сырое — флаг игры
    /// «сырое мясо» или вещь, которую можно приготовить (Cookable с готовой заготовкой).</summary>
    static string FoodSub(FoodItem f, GearItem gi)
    {
        if (f.m_IsDrink) return "напитки";
        bool raw = f.m_IsRawMeat || (gi.m_Cookable != null && gi.m_Cookable.m_CookedPrefab != null);
        if (f.m_IsFish) return raw ? "рыба сырая" : "рыба готовая";
        if (f.m_IsMeat || f.m_IsRawMeat) return raw ? "мясо сырое" : "мясо готовое";
        return f.m_IsNatural ? "дикоросы" : "прочая еда";
    }

    static readonly string[] s_DebugWords = { "test", "debug", "dummy", "placeholder", "template" };

    /// <summary>Почему вещь не годится для add (отладочная, без тела, без названия, несъедобная еда); null — годится.
    /// Решение пользователя, 2026-11-05: такой мусор в панели не показывать. Отсеянное — в UserData/DebugPanels/add-hidden.txt.</summary>
    static string JunkReason(string gear, GameObject go, GearItem gi)
    {
        if (s_DebugWords.Any(wd => gear.IndexOf(wd, StringComparison.OrdinalIgnoreCase) >= 0)) return "отладочное имя";
        if (go.GetComponentsInChildren<Renderer>(true).Length == 0) return "нет тела (модели)";
        string dn = null;
        try { dn = gi.DisplayName; } catch (Exception ex) { DebugPanelsMod.WarnOnce("DP add: название вещи: " + ex.Message); }
        if (string.IsNullOrWhiteSpace(dn) || dn.Contains('_')) return "нет названия в игре";
        var f = go.GetComponent<FoodItem>();
        if (f != null && !f.m_IsDrink && f.m_CaloriesTotal <= 0f) return "несъедобная еда (0 калорий)";
        return null;
    }

    static string ClothingSub(ClothingItem c)
    {
        var region = c.m_Region.ToString();
        // Слои в игре (по логу): ноги и ступни — Base/Top по нижнему слою; у торса нижний слой у кофт тоже Base,
        // поэтому торс — по верхнему: Base — нательное, Mid — кофты, выше — куртки.
        var layer = c.m_MinLayer.ToString();
        var top = c.m_MaxLayer.ToString();
        bool baseLayer = layer.StartsWith("Base", StringComparison.OrdinalIgnoreCase);
        return region switch
        {
            "Feet" => baseLayer ? "носки" : "обувь",
            "Legs" => baseLayer ? "кальсоны" : "штаны",
            "Chest" => top.StartsWith("Base", StringComparison.OrdinalIgnoreCase) ? "нательное"
                     : top.StartsWith("Mid", StringComparison.OrdinalIgnoreCase) ? "кофты и свитеры" : "куртки и пальто",
            "Hands" => "перчатки и рукавицы",
            "Head" => "головные уборы",
            "Neck" => "шарфы",
            "Accessory" or "Accessories" => "аксессуары",
            _ => region + "/" + layer,
        };
    }

    static readonly List<(string group, List<(string gear, string name, bool stackable, string desc)> gear)> s_AddEmpty = new();

    // Разбор идёт по кадрам (аудит 13.12): синхронная загрузка сотен заготовок в одном кадре вешала игру на F5.
    static List<string> s_AddNames;    // что ещё не разобрано
    static Dictionary<string, List<(string gear, string name, bool stackable, string desc)>> s_AddBuilding;
    static List<string> s_AddHidden;
    static HashSet<string> s_AddSeen;
    static int s_AddAt, s_AddTotal;
    static float s_AddRetryAt;
    static readonly System.Diagnostics.Stopwatch s_AddClock = new();
    const float AddBudgetMs = 3f;   // сколько миллисекунд кадра отдать разбору, остальное — игре

    /// <summary>Готовый список add. Пока разбор идёт — пустой: строки появятся, когда он закончится.
    /// Разбор начинается при первом раскрытии «add» и продолжается порциями в AddStep.</summary>
    static List<(string group, List<(string gear, string name, bool stackable, string desc)> gear)> AddGroups()
    {
        SelectList.SelectionChanged = ResetAddCount; // «крутилка» количества сбрасывается при смене строки
        if (s_Add != null) return s_Add;
        // Имена не собрались в прошлый раз — не долбим список игры каждую секунду, а ждём.
        if (s_AddNames == null && Time.unscaledTime >= s_AddRetryAt) StartAdd();
        return s_Add ?? s_AddEmpty;
    }

    /// <summary>Сколько уже разобрано — для строки «add · собираю N из M»; null — готово или ещё не начинали.</summary>
    internal static string AddProgress => s_Add == null && s_AddNames != null ? $" · собираю {s_AddAt} из {s_AddTotal}" : null;

    /// <summary>Собрать имена вещей для add и начать разбор; сам разбор — AddStep, по кадрам.</summary>
    static void StartAdd()
    {
        var all = new HashSet<string>();
        try
        {
            if (ConsoleManager.m_SearchStringToGearNames == null || ConsoleManager.m_SearchStringToGearNames.Count == 0) ConsoleManager.StoreAutoCompleteGearNames();
            foreach (var kv in ConsoleManager.m_SearchStringToGearNames) all.Add(kv.Value);
        }
        catch (Exception ex) { MelonLoader.MelonLogger.Warning("[DebugPanels] вещи для add: " + ex.Message); }
        s_AddNames = all.ToList();
        s_AddTotal = s_AddNames.Count;
        s_AddAt = 0;
        s_AddBuilding = new Dictionary<string, List<(string gear, string name, bool stackable, string desc)>>();
        s_AddHidden = new List<string>();
        s_AddSeen = new HashSet<string>();   // для лога: какие значения вкладок/мест/слоёв встретились
        s_AddClock.Restart();
    }

    /// <summary>Порция разбора за кадр (зовётся из OnUpdate): панель не должна замирать на сотнях загрузок.</summary>
    internal static void AddStep()
    {
        if (s_AddNames == null || s_Add != null) return;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (s_AddAt < s_AddNames.Count && sw.Elapsed.TotalMilliseconds < AddBudgetMs) Classify(s_AddNames[s_AddAt++]);
        if (s_AddAt >= s_AddNames.Count) FinishAdd();
    }

    /// <summary>Одна вещь: загрузка заготовки, отсев мусора; годная — в группы (Add).</summary>
    static void Classify(string g)
    {
        GameObject go = null;
        try { go = UnityEngine.AddressableAssets.Addressables.LoadAssetAsync<GameObject>((Il2CppSystem.Object)(Il2CppSystem.String)g).WaitForCompletion(); }
        catch (Exception ex)
        {
            // Вещь не прочиталась — пишем в отсев, чтобы она не пропала молча (одна из причин файла add-hidden.txt).
            DebugPanelsMod.WarnOnce("DP add: вещь не прочитана: " + ex.Message);
            s_AddHidden.Add($"{g}\tне прочитана: {ex.Message}");
            return;
        }
        var gi = go?.GetComponent<GearItem>();
        if (gi == null) { s_AddHidden.Add($"{g}\tнет вещи"); return; }
        var why = JunkReason(g, go, gi);
        if (why != null) { s_AddHidden.Add($"{g}\t{ContainerDebug.Human(go, g)}\t{why}"); return; }
        Add(g, go, gi);
    }

    /// <summary>Группа вещи и описание строки: вкладка инвентаря игры, у еды и одежды — подгруппа.</summary>
    static void Add(string g, GameObject go, GearItem gi)
    {
        string grp = "Прочее";
        bool stackable = false;   // количество в `add` нужно только стакаемым вещам (решение пользователя, 2026-11-07)
        string desc = null;       // описание строки: команда и компоненты вещи
        try
        {
            try { stackable = go.GetComponent<StackableItem>() != null; } catch (Exception ex) { DebugPanelsMod.WarnOnce("DP add: стакаемость: " + ex.Message); }
            var type = gi.GearItemData != null ? gi.GearItemData.m_Type.ToString() : "?";
            s_AddSeen.Add("вкладка " + type);
            grp = TabName(type);
            var food = go.GetComponent<FoodItem>();
            var cloth = go.GetComponent<ClothingItem>();
            var region = cloth != null ? cloth.m_Region.ToString() : null;
            // Аксессуары (рюкзак, сумка, кошки) проверяем раньше еды: у части таких вещей в игре висит
            // ещё и FoodItem, и они улетали в «дикоросы» (замечание пользователя, 2026-11-07).
            var accessory = region != null && region.StartsWith("Accessor", StringComparison.OrdinalIgnoreCase);
            // Бумажки, открывающие рецепт или чертёж, — своя группа (решение пользователя, 2026-11-05).
            if (go.GetComponent<Il2CppTLD.Cooking.RecipeItem>() != null || go.GetComponent<BlueprintItemUnlock>() != null) grp = "Рецепты и чертежи";
            else if (accessory) { s_AddSeen.Add($"одежда {region}/{cloth.m_MinLayer}-{cloth.m_MaxLayer}"); grp = "Одежда: " + ClothingSub(cloth); }
            else if (food != null) grp = "Еда: " + FoodSub(food, gi);
            else if (cloth != null) { s_AddSeen.Add($"одежда {region}/{cloth.m_MinLayer}-{cloth.m_MaxLayer}"); grp = "Одежда: " + ClothingSub(cloth); }

            // Что за вещь по компонентам — в описание строки: сразу видно, почему она в этой группе.
            var parts = new List<string>();
            if (food != null) parts.Add("FoodItem" + (food.m_IsNatural ? " (дикорос)" : ""));
            if (cloth != null) parts.Add("ClothingItem " + region);
            if (stackable) parts.Add("StackableItem");
            desc = $"add {g}\nкомпоненты: " + (parts.Count == 0 ? "—" : string.Join(", ", parts));
        }
        catch (Exception ex) { DebugPanelsMod.WarnOnce("DP add: вещь не прочитана: " + ex.Message); }
        if (!s_AddBuilding.TryGetValue(grp, out var l)) s_AddBuilding[grp] = l = new List<(string gear, string name, bool stackable, string desc)>();
        l.Add((g, ContainerDebug.Human(go, g), stackable, desc));
    }

    /// <summary>Разбор закончен: порядок групп и вещей, файл отсеянного, строка в лог, панель — сразу с готовым списком.</summary>
    static void FinishAdd()
    {
        if (s_AddTotal == 0)
        {
            // Имён вещей не собралось (список игры не отвечал): пустой результат не запоминаем — попробуем позже,
            // иначе «add» останется пустым до конца сессии (замечание ревью).
            s_AddNames = null;
            s_AddBuilding = null;
            s_AddRetryAt = Time.unscaledTime + 10f;
            DebugPanelsMod.WarnOnce("DP add: имена вещей не собрались — попробую при следующем раскрытии");
            return;
        }
        var cmp = StringComparer.CurrentCultureIgnoreCase;
        s_Add = s_AddBuilding.OrderBy(kv => kv.Key == "Прочее" ? 1 : 0).ThenBy(kv => kv.Key, cmp)
            .Select(kv => (kv.Key, kv.Value.OrderBy(x => x.Item2, cmp).ToList())).ToList();
        try
        {
            var dir = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "DebugPanels");
            Directory.CreateDirectory(dir);
            File.WriteAllLines(Path.Combine(dir, "add-hidden.txt"), s_AddHidden.OrderBy(x => x.Split('\t').Last()).ThenBy(x => x));
        }
        catch (Exception ex) { DebugPanelsMod.WarnOnce("DP add-hidden.txt не записан: " + ex.Message); }
        MelonLoader.MelonLogger.Msg($"[DebugPanels] вещей для add: {s_AddTotal}, скрыто {s_AddHidden.Count} (UserData/DebugPanels/add-hidden.txt), групп {s_Add.Count}, {s_AddClock.ElapsedMilliseconds} мс; " + string.Join(", ", s_AddSeen.OrderBy(x => x)));
        s_AddNames = null;
        s_AddBuilding = null;
        Panel.Refresh();   // список готов — показать сразу, не ждать перестройки раз в секунду
    }
    /// <summary>Строки add: команда [+] → группы [+] → вещи (названия как в игре — при первом раскрытии группы).</summary>
    /// <param name="filter">В «Избранном»: только добавленные подгруппы (целиком) и вещи (с их подгруппой).</param>
    static void AddRows(SelectList l, List<ListRow> rows, string parentKey, string px, int depth, Action<bool> fav, string star, bool filter, FavPath path = null)
    {
        var subKey = px + "sub:add";
        bool open = l.IsOpen(subKey);
        rows.Add(new ListRow { Id = px + "c:add", Group = parentKey, Child = true, Sign = open ? "[−]" : "[+]", Fav = fav,
            Text = $"{Ind(depth)}add{star}{Res("add")}{AddProgress}", Expand = subKey, Hint = "раскрыть/свернуть группы вещей" });
        if (!open) return;
        var f = Fav();
        var addPath = new FavPath(path, "c:add", () => AddGroups().Select(x => "ac:" + x.group));
        foreach (var (group, all) in AddGroups())
        {
            bool whole = !filter || f.Contains("ac:" + group);
            var gear = whole ? all : all.Where(x => f.Contains("ai:" + x.gear)).ToList();
            if (gear.Count == 0) continue;
            var catKey = px + "add:" + group;
            bool catOpen = l.IsOpen(catKey);
            var cat = new ListRow { Id = px + "a:" + group, Group = subKey, Child = true, Sign = catOpen ? "[−]" : "[+]",
                Text = $"{Ind(depth + 1)}{group} ({gear.Count}){Star("ac:" + group)}", Expand = catKey, Hint = "раскрыть/свернуть группу",
                Fav = FavAction("ac:" + group, addPath) };
            var catPath = new FavPath(addPath, "ac:" + group, () => all.Select(x => "ai:" + x.gear));
            Green(cat, "ac:" + group, filter);
            rows.Add(cat);
            if (!catOpen) continue;
            foreach (var (g, name, stackable, desc) in gear)
            {
                var a = g;
                var isStack = stackable;
                // Количество — у всех вещей; стрелки и число видны лишь на выбранной строке, число не запоминается
                // (решения пользователя, 2026-11-07). Стакаемую вещь добавляем одной командой с числом,
                // нестакаемую (носки, одежда) — столько раз по одной.
                var item = new ListRow { Id = px + "ai:" + g, Group = catKey, Child = true, Sign = "└",
                    Text = Ind(depth + 2) + name + Star("ai:" + g),
                    Hint = "добавить · ← → — сколько",
                    Desc = desc,
                    Fav = FavAction("ai:" + g, catPath),
                    Param = () => s_AddCount.ToString(),
                    Step = (d, shift) => s_AddCount = Mathf.Clamp(s_AddCount + d * (shift ? 10 : 1), 1, 99),
                    Teleport = () => AddRun(a, isStack) };
                Green(item, "ai:" + g);
                rows.Add(item);
            }
        }
    }
}
