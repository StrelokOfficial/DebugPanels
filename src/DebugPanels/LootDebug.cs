using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Il2Cpp;
using UnityEngine;
using Il2CppTLD.Gameplay;

namespace DebugPanels;

/// <summary>Отладочная панель лута на земле (F2, команда debug_loot): весь лут сцены не в инвентаре, не в контейнерах,
/// не в сумке. Одинаковые вещи с одинаковым состоянием — стопкой по алфавиту. Пометки: прибой, был у игрока.</summary>
static class LootDebug
{
    internal static readonly SelectList List = new("debug_loot", KeyCode.F2, Source);
    internal static DebugPanel Panel => List.Panel;

    static (string, List<ListRow>) Source(SelectList l)
    {
        var stacks = new Dictionary<string, List<GearItem>>();
        Collect(stacks, out int total);
        var rows = new List<ListRow>();
        var cmp = StringComparer.CurrentCultureIgnoreCase;
        // Колонка справа — тип вещи; список по типам, затем по названию; у каждого типа свой цвет (решение пользователя, 2026-11-05).
        var typed = stacks.Select(kv => (key: kv.Key, items: kv.Value, type: Type(kv.Value[0]))).ToList();
        const string WoodKey = "g:wood";
        bool woodDone = false;
        foreach (var x in typed.OrderBy(x => x.type, cmp).ThenBy(x => x.key, cmp))
        {
            var color = ColorOf(x.type);
            if (x.type == "Дрова")
            {
                // Дрова — одна раскрываемая подгруппа «Дрова» (решение пользователя, 2026-11-05); внутри — стопки как обычно.
                bool open = l.IsOpen(WoodKey);
                if (!woodDone)
                {
                    woodDone = true;
                    int n = typed.Where(t => t.type == "Дрова").Sum(t => t.items.Count);
                    rows.Add(new ListRow { Id = WoodKey, Group = WoodKey, Sign = open ? "[−]" : "[+]",
                        Text = $"<color={color}>Дрова ×{n}</color>\v<color={color}>Дрова</color>" });
                }
                if (!open) continue;
                int at = rows.Count;
                SelectList.AddStack(rows, l, "g:", x.key, x.items);
                if (at >= rows.Count) continue;
                var s = rows[at];
                if (s.Group != null) s.Expand = s.Group; else s.Sign = "└";
                s.Group = WoodKey; s.Child = true;
                for (int k = at; k < rows.Count; k++) rows[k].Text = $"   <color={color}>{rows[k].Text}</color>\v<color={color}>Дрова</color>";
                continue;
            }
            int a = rows.Count;
            SelectList.AddStack(rows, l, "g:", x.key, x.items);
            for (int k = a; k < rows.Count; k++) rows[k].Text = $"<color={color}>{rows[k].Text}</color>\v<color={color}>{x.type}</color>";
        }
        WriteTypes(typed.Select(x => (x.items[0].name.Replace("(Clone)", "").Trim(), x.type)));
        return ($"<b>Лут на земле</b>\n{ContainerDebug.SceneTitle()} · вещей: {total}", rows);
    }

    static readonly Dictionary<string, string> s_Type = new();

    /// <summary>Тип вещи (по заготовке — один раз): классификатор add из F5 плюс «Дрова».</summary>
    static string Type(GearItem g)
    {
        var name = g.name.Replace("(Clone)", "").Trim();
        if (s_Type.TryGetValue(name, out var t)) return t;
        try { t = CommandsDebug.TypeOf(g, wood: true); } catch { t = "Прочее"; }
        // В F2 еда и одежда — без подгрупп (решение пользователя, 2026-11-05): вся еда, напитки, сырое и готовое,
        // ингредиенты — «Еда»; одежда и обувь — «Одежда».
        t = t.Split(':')[0].Trim();
        return s_Type[name] = t;
    }

    /// <summary>Цвет типа — по вкладке (часть до «:»), одинаковый для названия и колонки типа.</summary>
    static string ColorOf(string type) => type.Split(':')[0] switch
    {
        "Еда" => "#ffb36b",
        "Одежда" => "#c9a7ff",
        "Лекарства" => "#ff8fb1",
        "Розжиг" => "#ffe066",
        "Дрова" => "#d9a066",
        "Инструменты" => "#7fd8ff",
        "Материалы" => "#b8d98a",
        "Рецепты и чертежи" => "#9fb8ff",
        _ => "#d0d0d0",
    };

    /// <summary>Какой тип получила каждая вещь — в UserData/DebugPanels/loot-types.txt (проверить «Дрова» и прочее).</summary>
    static void WriteTypes(IEnumerable<(string gear, string type)> list)
    {
        try
        {
            var path = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "DebugPanels", "loot-types.txt");
            if (s_TypeLines == null) s_TypeLines = File.Exists(path) ? new HashSet<string>(File.ReadAllLines(path)) : new HashSet<string>();
            int before = s_TypeLines.Count;
            foreach (var (gear, type) in list) s_TypeLines.Add($"{gear}\t{type}");
            if (s_TypeLines.Count != before) File.WriteAllLines(path, s_TypeLines.OrderBy(s => s));
        }
        catch (Exception ex) { DebugPanelsMod.WarnOnce("DP типы лута не записаны: " + ex.Message); }
    }

    static HashSet<string> s_TypeLines;

    /// <summary>Неинтересное, не показываем (решение пользователя): камни и палки. Ветви на дрова — объекты сцены, не лут.</summary>
    static readonly HashSet<string> s_Hidden = new() { "GEAR_Stone", "GEAR_Stick" };

    /// <summary>Вещи на земле по стопкам: название + состояние + пометки → вещи.</summary>
    static void Collect(Dictionary<string, List<GearItem>> stacks, out int total)
    {
        // Мелочь прибоя — по спискам его раскладчиков.
        var beach = new HashSet<int>();
        if (BeachcombingSpawner.s_Instances != null)
            foreach (var b in BeachcombingSpawner.s_Instances)
                if (b?.m_ChildSpawners != null)
                    foreach (var s in b.m_ChildSpawners)
                        if (s?.m_Spawns != null) foreach (var go in s.m_Spawns) if (go != null) beach.Add(go.GetInstanceID());

        total = 0;
        foreach (var g in SceneScan.GearItems())
        {
            if (g == null || g.m_InPlayerInventory || g.m_InsideContainer || g.m_IsInSatchel) continue;
            if (s_Hidden.Contains(g.name.Replace("(Clone)", "").Trim())) continue;
            var marks = (beach.Contains(g.gameObject.GetInstanceID()) ? " · прибой" : "") + (g.m_BeenInPlayerInventory ? " · был у игрока" : "");
            var key = BeachDebug.Gear(g) + marks;
            total++;
            if (!stacks.TryGetValue(key, out var list)) stacks[key] = list = new List<GearItem>();
            list.Add(g);
        }
    }
}
