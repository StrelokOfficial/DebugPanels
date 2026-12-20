using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Il2Cpp;
using UnityEngine;
using Il2CppTLD.Gameplay;

namespace DebugPanels;


/// <summary>Отладочная панель контейнеров (F3, команда debug_containers): все контейнеры сцены по алфавиту,
/// под каждым — содержимое. Пометки: прибой, труп, обыскан. Работает в любом режиме.</summary>
static class ContainerDebug
{
    internal static readonly SelectList List = new("debug_containers", KeyCode.F3, Source, BuildLog);
    internal static DebugPanel Panel => List.Panel;

    static (string, List<ListRow>) Source(SelectList l)
    {
        var rows = new List<ListRow>();
        // Снимок объектов — один на кадр (SceneScan): лог панели и строки берут его же, второй обход сцены не нужен.
        var all = SceneScan.Containers().Where(c => c != null)
            .OrderBy(c => Name(c), StringComparer.CurrentCultureIgnoreCase).ThenBy(c => c.GetInstanceID()).ToList();
        // Пустые — в конце, одним раскрываемым списком «Пустые» (решение пользователя, 2026-11-05).
        const string EmptyKey = "g:empty";
        var empty = new List<(Container c, string contents)>();
        int n = 0;
        foreach (var c in all)
        {
            n++;
            // Содержимое считается один раз: раньше пустой контейнер просчитывался дважды (проверка «пусто» и текст).
            var contents = Contents(c);
            if (contents == "пусто") { empty.Add((c, contents)); continue; }
            rows.Add(new ListRow { Id = "c" + c.GetInstanceID(), Text = ContainerText(c, contents), Pos = c.transform.position, Teleport = () => Teleport(c) });
        }
        if (empty.Count > 0)
        {
            bool open = l.IsOpen(EmptyKey);
            rows.Add(new ListRow { Id = EmptyKey, Group = EmptyKey, Sign = open ? "[−]" : "[+]", Text = $"<color=#ff8a80>Пустые ({empty.Count})</color>" });
            if (open)
                foreach (var (c, contents) in empty)
                    rows.Add(new ListRow { Id = "c" + c.GetInstanceID(), Group = EmptyKey, Child = true, Sign = "└", Text = ContainerText(c, contents),
                        Pos = c.transform.position, Teleport = () => Teleport(c) });
        }
        // Заголовок (просьба пользователя, 2026-11-05): название панели, ниже — сцена (как на экране загрузки) и число контейнеров.
        return ($"<b>Контейнеры</b>\n{SceneTitle()} · контейнеров: {n}", rows);
    }

    /// <summary>Сцена для заголовка панели: русское название (как на экране загрузки), серым — имя сцены.</summary>
    internal static string SceneTitle()
    {
        var scene = GameManager.m_ActiveScene ?? "";
        var sceneRu = CommandsDebug.SceneRu(scene);
        return sceneRu == null ? $"<color=#ffffff>{scene}</color>" : $"<color=#ffffff>{sceneRu}</color> <color=#9a9a9a>({scene})</color>";
    }

    /// <summary>Содержимое контейнера: его собственный список m_Items (созданная вещь или пока имя) и ещё не разыгранные имена.
    /// m_NotPopulated после открытия не сбрасывается — состояние берём из IsInspected().</summary>
    internal static string Contents(Container c)
    {
        var inside = new List<string>();
        var later = new List<string>();
        if (c.m_Items != null)
            foreach (var o in c.m_Items)
            {
                if (o == null) continue;
                if (o.m_GearItem != null) inside.Add(BeachDebug.Gear(o.m_GearItem));
                else if (!string.IsNullOrEmpty(o.m_GearItemName)) later.Add(Planned(o.m_GearItemName));
            }
        if (c.m_GearToInstantiate != null) foreach (var n in c.m_GearToInstantiate) later.Add(Planned(n));
        // Без пометок «появится/наполнится при открытии» (решение пользователя, 2026-11-05): что запланировано, то и выпадает,
        // а «не обысканный» пустой контейнер ничем не наполняется.
        inside.AddRange(later);
        return inside.Count > 0 ? Group(inside) : "пусто";
    }

    static readonly Dictionary<string, string> s_Human = new();
    /// <summary>Заготовки одежды, аксессуаров и еды (состояние показываем только у них — просьба пользователя, 2026-11-05).</summary>
    static readonly HashSet<string> s_WithCondition = new();
    static readonly HashSet<string> s_Queued = new();
    static readonly Queue<string> s_Warm = new();

    /// <summary>Не созданная ещё вещь контейнера: имя, у одежды и еды — «?%» (состояние игра бросит при открытии).</summary>
    static string Planned(string n)
    {
        var h = Human(n);
        return s_WithCondition.Contains(n.Replace("(Clone)", "").Trim()) ? h + " ?%" : h;
    }

    /// <summary>Название вещи по имени заготовки, как в игре. Сама заготовка здесь не грузится: панель собирает строки
    /// раз в секунду, и синхронная загрузка в этом месте останавливала игру (аудит 13.12). Не готова — имя без «GEAR_»,
    /// заготовку догрузит Warm по кадрам, и в следующей перестройке название будет как в игре.</summary>
    internal static string Human(string name)
    {
        name = name.Replace("(Clone)", "").Trim();
        if (s_Human.TryGetValue(name, out var v)) return v;
        Queue(name);
        return Cheap(name);
    }

    /// <summary>Название уже загруженной вещи — без загрузки: список add вещь уже держит в руках, ждать нечего.</summary>
    internal static string Human(GameObject go, string name)
    {
        name = name.Replace("(Clone)", "").Trim();
        if (s_Human.TryGetValue(name, out var v)) return v;
        return s_Human[name] = FromObject(go, name);
    }

    static void Queue(string name)
    {
        if (s_Human.ContainsKey(name) || !s_Queued.Add(name)) return;
        s_Warm.Enqueue(name);
    }

    /// <summary>Догрузить имена заготовок порцией по времени за кадр: первое открытие панели не замирает.</summary>
    internal static void Warm(float budgetMs)
    {
        if (s_Warm.Count == 0) return;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (s_Warm.Count > 0 && sw.Elapsed.TotalMilliseconds < budgetMs) Load(s_Warm.Dequeue());
    }

    static void Load(string name)
    {
        GameObject go = null;
        try
        {
            go = UnityEngine.AddressableAssets.Addressables.LoadAssetAsync<GameObject>((Il2CppSystem.Object)(Il2CppSystem.String)name).WaitForCompletion();
        }
        catch (Exception ex) { DebugPanelsMod.WarnOnce("DP название заготовки: " + ex.Message); }
        s_Human[name] = FromObject(go, name);
    }

    /// <summary>Название из заготовки: «как в игре», без пометки состояния; заготовки нет — имя без «GEAR_».</summary>
    static string FromObject(GameObject go, string name)
    {
        string v = null;
        bool recipe = false;
        if (go != null)
        {
            try
            {
                v = go.GetComponent<GearItem>()?.DisplayName;
                recipe = go.GetComponent<Il2CppTLD.Cooking.RecipeItem>() != null;
                if (go.GetComponent<ClothingItem>() != null || go.GetComponent<FoodItem>() != null) s_WithCondition.Add(name);
            }
            catch (Exception ex) { DebugPanelsMod.WarnOnce("DP название заготовки: " + ex.Message); }
        }
        if (string.IsNullOrWhiteSpace(v)) return Cheap(name);
        v = System.Text.RegularExpressions.Regex.Replace(v, @"\s*\([^)]*\)", "").Trim();
        return RecipeName(v, recipe);
    }

    static string Cheap(string name) => name.Replace("GEAR_", "");

    /// <summary>Название | лут — две колонки (решение пользователя, 2026-11-05). Пустой — название и «пусто» светло-красные,
    /// с лутом — название и лут зелёные (лут зелёным — просьба пользователя, 2026-11-05).</summary>
    static string ContainerText(Container c, string contents)
    {
        var color = contents == "пусто" ? "#ff8a80" : "#7be07b";
        return $"<color={color}>{Name(c)}{Marks(c)}</color>\v<color={color}>{contents}</color>";
    }

    /// <summary>Рецепт (бумажка) — «Рецепт «Пирог ловчего»», чтобы не путать с блюдом (решение пользователя, 2026-11-05).</summary>
    internal static string RecipeName(string name, bool recipe) =>
        !recipe || name.StartsWith("Рецепт", StringComparison.OrdinalIgnoreCase) ? name : $"Рецепт «{name}»";

    /// <summary>Одинаковые — одной записью со счётчиком, по алфавиту.</summary>
    static string Group(List<string> items) =>
        string.Join(", ", items.GroupBy(s => s).OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase)
            .Select(g => g.Count() > 1 ? $"{g.Key} ×{g.Count()}" : g.Key));

    /// <summary>Имя как в игре («Шкафчик»); нет перевода — имя объекта без приставок, номеров и «(Clone)».</summary>
    static string Name(Container c)
    {
        try
        {
            var t = c.m_LocalizedDisplayName?.Text();
            if (!string.IsNullOrWhiteSpace(t) && !t.Contains('_')) return t;
        }
        catch (Exception ex) { DebugPanelsMod.WarnOnce("DP имя контейнера: " + ex.Message); }
        var n = c.name.Replace("(Clone)", "").Replace("CONTAINER_", "").Replace("CORPSE_", "Труп ");
        n = System.Text.RegularExpressions.Regex.Replace(n, @"[_\s]*\d+$", "").Replace('_', ' ').Trim();
        return n.Length == 0 ? c.name : n;
    }

    static string Marks(Container c) =>
        (IsBeach(c) ? " · прибой" : "") + (c.m_IsCorpse && Name(c).IndexOf("труп", StringComparison.OrdinalIgnoreCase) < 0 ? " · труп" : "") + (c.IsInspected() ? " · обыскан" : "");

    // GetComponentInParent<T>(true) на типах прибоя падает в Il2CppInterop (VerificationException) — только вариант без флага.
    static bool IsBeach(Component c) =>
        c != null && (c.GetComponentInParent<BeachcombingSpawner>() != null || c.GetComponentInParent<BeachcombingBigItemLocation>() != null);

    /// <summary>В лог при включении: все контейнеры подробно, с именем объекта и расстоянием.</summary>
    static string BuildLog()
    {
        var me = GameManager.GetPlayerTransform();
        var rows = SceneScan.Containers().Where(c => c != null)
            .Select(c => (d: me == null ? 0f : Vector3.Distance(me.position, c.transform.position), c)).OrderBy(r => r.d).ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"КОНТЕЙНЕРЫ (debug_containers): всего {rows.Count}");
        foreach (var (d, c) in rows)
            sb.AppendLine($"{Name(c)} [{c.name}]{Marks(c)} — {Mathf.RoundToInt(d)} м: {Contents(c)}");
        return sb.ToString().TrimEnd();
    }

    static void Teleport(Container c)
    {
        var target = c.transform.position;
        var cols = c.GetComponentsInChildren<Collider>();
        if (cols != null && cols.Length > 0) target = cols[0].bounds.center;
        SelectList.TeleportNear(target, c.transform.position.y, c.transform.forward, $"{Name(c)} [{c.name}]", Name(c));
    }
}
