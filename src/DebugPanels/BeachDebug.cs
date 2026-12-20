using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Il2Cpp;
using UnityEngine;
using Il2CppTLD.Gameplay;

namespace DebugPanels;

/// <summary>Отладочная панель прибоя (F4, команда debug_beachcombing): что сейчас лежит вынесенным прибоем в этой локации —
/// крупные предметы с содержимым, затем мелочь стопками, всё по алфавиту. Работает в любом режиме.</summary>
static class BeachDebug
{
    internal static readonly SelectList List = new("debug_beachcombing", KeyCode.F4, Source, BuildLog);

    /// <summary>В лог при включении: режим, отладочная строка игры, состояние раскладчиков (на экране их нет — оформление как у F3).</summary>
    static string BuildLog()
    {
        var sb = new StringBuilder("ПРИБОЙ (debug_beachcombing)");
        try { sb.Append($"\nРежим: {ExperienceModeManager.s_CurrentGameMode?.name}, тип для правил игры: {ExperienceModeManager.GetCurrentExperienceModeType()}"); } catch (Exception ex) { DebugPanelsMod.WarnOnce("DP прибой: режим: " + ex.Message); }
        try { var s = BeachcombingManager.GetDebugString()?.Trim(); if (!string.IsNullOrEmpty(s)) sb.Append("\n" + s); } catch (Exception ex) { DebugPanelsMod.WarnOnce("DP прибой: строка игры: " + ex.Message); }
        var all = BeachcombingSpawner.s_Instances;
        if (all != null) foreach (var b in all) if (b != null) sb.Append($"\n{b.name}: {(b.IsActive ? "активен" : "не активен")}");
        var (_, rows) = Source(List);
        foreach (var r in rows) sb.Append("\n" + System.Text.RegularExpressions.Regex.Replace(r.Text, "<[^>]+>", "").Replace('\v', '|').Replace("\n", " | "));
        return sb.ToString();
    }
    internal static DebugPanel Panel => List.Panel;

    static readonly Dictionary<string, string> s_Names = new()
    {
        ["backpack"] = "рюкзак", ["canoe"] = "каноэ", ["fishingboat"] = "рыбацкая лодка", ["rowboat"] = "гребная лодка",
        ["locker1"] = "шкафчик", ["locker2"] = "шкафчик", ["pallet"] = "поддон", ["planks"] = "доски",
        ["suitcase1"] = "чемодан", ["suitcase2"] = "чемодан", ["trunk"] = "сундук",
        ["corpse1"] = "ТРУП человека", ["corpse2"] = "ТРУП человека", ["corpse3"] = "ТРУП человека",
        ["carcass1"] = "ТУША зверя", ["carcass2"] = "ТУША зверя",
    };

    static string Short(string n)
    {
        n = n.Replace("(Clone)", "").Replace("CustomSpawnedItem_", "").Trim();
        return s_Names.TryGetValue(n, out var ru) ? ru : n;
    }

    /// <summary>Как человек назвал бы вещь: имя без служебных приписок («(1)», «(Холодно)», «(Разрушено)»), число штук в пачке, состояние.</summary>
    internal static string Gear(GearItem g)
    {
        string name;
        try { name = g.DisplayName; } catch { name = null; }
        if (string.IsNullOrWhiteSpace(name)) name = g.GetDisplayNameWithoutConditionForInventoryInterfaces();
        name = System.Text.RegularExpressions.Regex.Replace(name ?? g.name, @"\s*\([^)]*\)", "").Trim();
        try { name = ContainerDebug.RecipeName(name, g.GetComponent<Il2CppTLD.Cooking.RecipeItem>() != null); } catch (Exception ex) { DebugPanelsMod.WarnOnce("DP вещь: рецепт: " + ex.Message); }
        int units = 0;
        try { units = g.m_StackableItem != null ? g.m_StackableItem.m_Units : 0; } catch (Exception ex) { DebugPanelsMod.WarnOnce("DP вещь: количество: " + ex.Message); }
        // Состояние — только у одежды, аксессуаров (тоже ClothingItem) и еды (просьба пользователя, 2026-11-05).
        bool cond = g.GetComponent<ClothingItem>() != null || g.GetComponent<FoodItem>() != null;
        return $"{name}{(units > 1 ? $" ×{units} шт" : "")}{(cond ? $" {Mathf.RoundToInt(g.GetNormalizedCondition() * 100)}%" : "")}";
    }

    static (string, List<ListRow>) Source(SelectList l)
    {
        // Оформление как у F3 (просьба пользователя, 2026-11-05): название, сцена и число; две группы — «Крупное» и «Мелочь».
        var rows = new List<ListRow>();
        var all = BeachcombingSpawner.s_Instances;
        if (all == null || all.Count == 0) return ($"<b>Прибой</b>\n{ContainerDebug.SceneTitle()} · прибоя нет", rows);

        var big = new List<(string name, ListRow row)>();
        var small = new List<(string name, ListRow row)>();   // мелочь: каждая вещь — своя строка
        foreach (var b in all)
        {
            if (b == null) continue;
            CollectBig(b, big);
            if (b.m_ChildSpawners == null) continue;
            CollectSmall(b, small);
        }
        var cmp = StringComparer.CurrentCultureIgnoreCase;

        // Подгруппы «Крупное» и «Мелочь» — просто подписи, не раскрываются (решение пользователя, 2026-11-05):
        // строка-разделитель, выбор её перескакивает.
        rows.Add(new ListRow { Id = "h:big", Spacer = true, Text = $"<b>Крупное ({big.Count})</b>" });
        rows.AddRange(big.OrderBy(x => x.name, cmp).ThenBy(x => x.row.Id, StringComparer.Ordinal).Select(x => x.row));
        rows.Add(new ListRow { Id = "h:small", Spacer = true, Text = $"<b>Мелочь ({small.Count})</b>" });
        // Каждая вещь — своя строка, по алфавиту (одинаковые — по месту), Enter — телепорт к ней.
        rows.AddRange(small.OrderBy(x => x.name, cmp).ThenBy(x => x.row.Pos.x).ThenBy(x => x.row.Pos.z).Select(x => x.row));
        return ($"<b>Прибой</b>\n{ContainerDebug.SceneTitle()} · крупное: {big.Count} · мелочь: {small.Count}", rows);
    }

    /// <summary>Крупное: предметы из m_BigItems с содержимым контейнеров и цветом, как у F3.</summary>
    static void CollectBig(BeachcombingSpawner b, List<(string name, ListRow row)> big)
    {
        var items = b.CurrentState?.m_BigItems;
        if (items != null)
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i]?.m_BigSpawnedItem;
                if (item == null) { big.Add(("?", new ListRow { Id = $"bn{b.GetInstanceID()}_{i}", Text = Pad + "? (ещё не загружен)" })); continue; }
                var name = Short(item.name);
                var conts = item.GetComponentsInChildren<Container>(true);
                // Содержимое каждого контейнера — один раз: раньше считалось дважды (текст и цвет).
                var insideList = conts.Select(c => ContainerDebug.Contents(c)).ToList();
                var inside = string.Join("; ", insideList);
                // Как у контейнеров F3: с лутом — зелёным, пустой — светло-красным; без контейнера (лодка, доски) — белым.
                var color = conts.Length == 0 ? null : insideList.All(s => s == "пусто") ? "#ff8a80" : "#7be07b";
                string Paint(string s) => color == null ? s : $"<color={color}>{s}</color>";
                big.Add((name, new ListRow
                {
                    Id = "b" + item.GetInstanceID(), Pos = item.transform.position,
                    Text = Pad + Paint(name) + (inside.Length > 0 ? "\v" + Paint(inside) : ""),
                    Teleport = () => SelectList.TeleportNear(item.transform.position, item.transform.position.y, item.transform.forward, $"{name} [{item.name}]", name),
                }));
            }
    }

    /// <summary>Мелочь: ожидающие спавны и уже разложенные вещи — по строке на вещь.</summary>
    static void CollectSmall(BeachcombingSpawner b, List<(string name, ListRow row)> small)
    {
        // Мелочь раскладывают массовые спавнеры (RadialObjectSpawner) в случайные места кольца и только при подходе игрока —
        // заранее её нет, список растёт по ходу. Показываем каждую вещь отдельной строкой с телепортом к ней
        // (решение пользователя, 2026-11-05; участки и спавнеры пробовали — не подошли). Ожидающие (сохранённые, игрок далеко) — тоже.
        foreach (var s in b.m_ChildSpawners)
        {
            if (s == null) continue;
            if (s.m_PendingSpawns != null)
                foreach (var p in s.m_PendingSpawns)
                {
                    if (p == null || string.IsNullOrEmpty(p.m_PrefabName)) continue;
                    var pname = ContainerDebug.Human(p.m_PrefabName); var ppos = p.m_Position;
                    small.Add((pname, new ListRow { Id = $"pd{s.GetInstanceID()}_{ppos.x:F1}_{ppos.z:F1}", Pos = ppos, Text = Pad + pname,
                        Teleport = () => SelectList.TeleportNear(ppos, ppos.y, Vector3.forward, $"{pname} [ожидает]", pname) }));
                }
            if (s.m_Spawns == null) continue;
            foreach (var go in s.m_Spawns)
            {
                if (go == null) continue;
                var g = go.GetComponent<GearItem>();
                var gname = g != null ? Gear(g) : Short(go.name);
                var gobj = go;
                small.Add((gname, new ListRow { Id = "o" + go.GetInstanceID(), Pos = go.transform.position, Text = Pad + gname,
                    Teleport = g != null ? () => SelectList.TeleportTo(g)
                        : () => SelectList.TeleportNear(gobj.transform.position, gobj.transform.position.y, Vector3.forward, $"{gname} [{gobj.name}]", gname) }));
            }
        }
    }

    const string Pad = "   ";
}
