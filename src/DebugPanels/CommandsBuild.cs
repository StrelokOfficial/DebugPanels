using Il2Cpp;
using UnityEngine;

namespace DebugPanels;

static partial class CommandsDebug
{
    static string Res(string name) => s_Result.TryGetValue(name, out var r) && r.Length > 0 ?"\n" + (r.Length > 120 ? r[..120] + "…" : r) : "";

    /// <summary>Группа команд. Верхний уровень — обычная стопка (Group); вложенная (в «Избранном») — раскрывается через Expand.
    /// px — приставка ключей: копия в «Избранном» раскрывается и выбирается отдельно от основного списка.</summary>
    /// <summary>В «Избранном» есть вещи add (подгруппа или отдельная вещь).</summary>
    static bool AddHasFav() => Fav().Any(f => f.StartsWith("ac:") || f.StartsWith("ai:"));

    /// <param name="filter">«Избранное» (решение пользователя, 2026-11-05): та же иерархия, но только добавленное — группа
    /// целиком, если добавлена она, иначе только добавленные команды (и add, если в нём добавлены подгруппы или вещи).
    /// Группа без добавленного не показывается.</param>
    static void EmitGroup(SelectList l, List<ListRow> rows, string group, List<string> cmds, string px, string parentKey, int depth, bool filter = false)
    {
        bool all = !filter || Fav().Contains("g:" + group);
        var shown = all ? cmds : cmds.Where(c => Fav().Contains("c:" + c) || (c == "add" && AddHasFav())).ToList();
        if (shown.Count == 0) return;
        var key = px + "cmd:" + group;
        bool open = l.IsOpen(key);
        var row = new ListRow { Id = key, Sign = open ? "[−]" : "[+]", Text = $"{Ind(depth)}{group} ({shown.Count}){Star("g:" + group)}", Fav = FavAction("g:" + group) };
        if (parentKey == null) row.Group = key;
        else { row.Group = parentKey; row.Child = true; row.Expand = key; }
        Green(row, "g:" + group, filter);
        rows.Add(row);
        if (!open) return;
        foreach (var name in shown.OrderBy(n => n, StringComparer.Ordinal))
            EmitCommand(l, rows, name, key, px, depth + 1, !all && !Fav().Contains("c:" + name),
                new FavPath(null, "g:" + group, () => cmds.Select(c => "c:" + c)));
    }

    /// <summary>Команда: add — группы вещей; teleport/scene — список; с параметром — стрелки ← →; остальные — Enter выполняет сразу.</summary>
    static void EmitCommand(SelectList l, List<ListRow> rows, string name, string parentKey, string px, int depth, bool filter = false, FavPath path = null)
    {
        int at = rows.Count;
        EmitCommandRows(l, rows, name, parentKey, px, depth, filter, path);
        if (at < rows.Count) Green(rows[at], "c:" + name, filter);   // первая строка — сама команда (filter — add как родитель в «Избранном»)
        // Описание внизу панели — у команды и у всех её пунктов (вещи add, сцены, места teleport).
        var desc = CommandInfo.Describe(name);
        for (int i = at; i < rows.Count; i++) rows[i].Desc ??= desc;
    }

    static void EmitCommandRows(SelectList l, List<ListRow> rows, string name, string parentKey, string px, int depth, bool filter, FavPath path)
    {
        var n = name;
        var fav = FavAction("c:" + name, path);
        var star = Star("c:" + name);
        var id = px + "c:" + name;
        if (name == "add") { AddRows(l, rows, parentKey, px, depth, fav, star, filter, path); return; }

        // teleport, scene и travel — раскрываемые списки (решение пользователя, 2026-11-05): Enter на пункте выполняет.
        // scene и travel — одинаковая структура: «Регионы» и «Подсцены» по регионам (просьба STRELOK, 2026-12-25).
        if (name == "scene" || name == "travel") { LocationRows(l, rows, parentKey, px, depth, fav, star, name); return; }
        var sub = name switch
        {
            "teleport" => TeleportTargets(),
            "set_weather" => s_Weather ??= Ru(EnumNames(typeof(WeatherStage)), s_WeatherRu),   // списком (решение пользователя, 2026-11-05)
            "set_wind" => s_Wind ??= Ru(EnumNames(typeof(WindStrength)), s_WindRu),
            _ => null,
        };
        if (sub != null)
        {
            var subKey = px + "sub:" + name;
            bool subOpen = l.IsOpen(subKey);
            rows.Add(new ListRow { Id = id, Group = parentKey, Child = true, Sign = subOpen ? "[−]" : "[+]", Fav = fav,
                Text = $"{Ind(depth)}{name} ({sub.Count}){star}{Res(name)}", Expand = subKey, Hint = "раскрыть/свернуть список, на пункте — выполнить" });
            if (!subOpen) return;
            foreach (var (arg, shown) in sub)
            {
                var a = arg;
                rows.Add(new ListRow { Id = $"{px}s:{name}:{arg}", Group = subKey, Child = true, Sign = "└", Text = Ind(depth + 1) + shown,
                    Hint = "выполнить", Teleport = () => s_Result[n] = GameConsole.Run($"{n} {a}") });
            }
            return;
        }

        var p = ParamOf(name);
        if (p != null)
        {
            // Параметр стрелками ← → — только на выбранной строке, Enter — выполнить; ниже — ответ команды.
            rows.Add(new ListRow { Id = id, Group = parentKey, Child = true, Sign = "└", Fav = fav,
                Text = $"{Ind(depth)}{name}{star}{Res(name)}",
                Param = p.Shown, Step = p.Step, Hint = "выполнить · ← → — " + p.What,
                Teleport = () => s_Result[n] = GameConsole.Run(n + " " + p.Arg()) });
            return;
        }

        // Enter — выполнить сразу, без консоли (решение пользователя, 2026-11-05); в консоли остаётся «> команда» и ответ.
        var help = Help(name);
        rows.Add(new ListRow { Id = id, Group = parentKey, Child = true, Sign = "└", Fav = fav,
            Text = $"{Ind(depth)}{name}{star}" + (string.IsNullOrEmpty(help) ? "" : "\n" + Ind(depth) + help.Replace('\n', ' ')) + Res(name),
            Teleport = () => s_Result[n] = GameConsole.Run(n) });
    }
    static (string, List<ListRow>) Source(SelectList l)
    {
        var rows = new List<ListRow>();
        if (!Con.Exists) return ("<b>Команды</b>\nКонсоль ещё не готова", rows);
        var names = new List<string>();
        // Пустые в выпуске команды торговца — скрыты, вместо них свои (просьба пользователя, 2026-11-05).
        foreach (var c in uConsole.m_CommandsList) if (!GameConsole.HiddenInPanel(c)) names.Add(c);
        var cmp = StringComparer.CurrentCultureIgnoreCase;
        var groups = names.GroupBy(GroupOf).OrderBy(g => g.Key == "Прочее" ? 1 : 0).ThenBy(g => g.Key, cmp).ToList();

        // «Избранное» — первым: сначала группы, затем команды, по алфавиту.
        const string favKey = "fav";
        bool favOpen = l.IsOpen(favKey);
        var favs = Fav();
        rows.Add(new ListRow { Id = favKey, Group = favKey, Sign = favOpen ? "[−]" : "[+]", Text = $"<color=#7be07b>Избранное ({favs.Count})</color>" });   // зелёным (решение пользователя); выбранная строка — жёлтая
        if (favOpen)
        {
            if (favs.Count == 0)
                rows.Add(new ListRow { Id = "fav:empty", Group = favKey, Child = true, Text = Ind(1) + "пусто — нажми + на группе, команде или вещи" });
            // Та же иерархия, что в основном списке, но только добавленное (решение пользователя, 2026-11-05).
            foreach (var grp in groups) EmitGroup(l, rows, grp.Key, grp.ToList(), "f:", favKey, 1, filter: true);
        }

        // «Избранное» отделено от остальных групп пустой строкой (решение пользователя, 2026-11-05).
        rows.Add(new ListRow { Id = "sp1", Text = "", Spacer = true });
        foreach (var grp in groups) EmitGroup(l, rows, grp.Key, grp.ToList(), "", null, 0);
        return ($"<b>Команды</b>\nкоманд игры: {names.Count}", rows);
    }
}
