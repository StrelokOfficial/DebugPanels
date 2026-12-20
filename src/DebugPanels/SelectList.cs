using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Il2Cpp;
using UnityEngine;
using Il2CppTLD.Gameplay;

namespace DebugPanels;

/// <summary>Строка списка панели.</summary>
sealed class ListRow
{
    public string Id;          // постоянный ключ: выбор держится за него
    public string Text;        // строки через '\n': первая — название, остальные (содержимое) — серым
    public string Sign = "";   // значок в левой колонке: [+] / [−] у стопки, └ у её штуки
    public Vector3 Pos;        // для «ближайшего» (Tab)
    public Action Teleport;    // Enter; null — некуда
    public string Group;       // стопка, которую можно раскрыть (у строки стопки и у её штук)
    public bool Child;         // штука раскрытой стопки
    public Action<int, bool> Step;  // ← → (−1/+1; true — с Shift): параметр команды; null — нет
    public string Hint;        // что ещё умеет строка (для подсказки внизу)
    public bool Spacer;        // пустая строка-разделитель: выбор её перескакивает
    public Action<bool> Fav;   // + (true) / − (false): в «Избранное» и из него; null — нельзя
    public Func<string> Param; // значение команды между стрелками: показывается только у выбранной строки (null — нет стрелок)
    public string Expand;      // вложенный список строки (команда teleport/scene): Enter раскрывает/сворачивает его; пункты — Child с Group = Expand
    public string Desc;        // описание выбранного (панель F5 — что сделает команда): блок над подсказкой; null у всех строк — блока нет
}

/// <summary>Список с выбором для отладочных панелей (решения пользователя, 2026-11-05): порядок по алфавиту и не меняется,
/// пока ничего не поднято; без расстояний. Выбор сразу при открытии (на ближайшем), ↑↓ (зажатая стрелка повторяет
/// и ускоряется), Enter: на стопке — раскрыть/свернуть, на предмете — телепорт (выбор остаётся). Пока открыта консоль,
/// клавиши у неё. Панель постоянного размера; значки слева в своей колонке, текст — с одной вертикали.</summary>
sealed partial class SelectList
{
    static readonly List<SelectList> s_All = new();
    public readonly DebugPanel Panel;
    readonly Func<SelectList, (string header, List<ListRow> rows)> m_Source;
    readonly string m_KeyName, m_EnterHint;
    readonly HashSet<string> m_Open = new();
    List<ListRow> m_Rows = new();
    string m_Header = "";
    bool m_RenderOnly;
    string m_SelId;
    string m_ShownSel;
    int m_SelIndex;
    float m_HoldStart, m_HoldNext;

    /// <summary>Выбор перешёл на другую строку: панели сбрасывают свои «крутилки» (например, количество в add).</summary>
    public static Action SelectionChanged;

    /// <param name="source">Заголовок и строки в нужном порядке (стопка, затем её штуки).</param>
    /// <param name="log">Что писать в лог при включении; по умолчанию — заголовок и строки без разметки.</param>
    /// <param name="enterHint">Что делает Enter (для подсказки внизу); по умолчанию — стопки и телепорт.</param>
    public SelectList(string cmd, KeyCode key, Func<SelectList, (string, List<ListRow>)> source, Func<string> log = null, string enterHint = null)
    {
        m_Source = source;
        m_KeyName = key.ToString();
        m_EnterHint = enterHint;
        Panel = new DebugPanel(cmd, Build, log ?? PlainLog, Draw, key);
        s_All.Add(this);
    }

    public bool IsOpen(string group) => m_Open.Contains(group);

    int Index() => m_SelId == null ? -1 : m_Rows.FindIndex(r => r.Id == m_SelId);

    void Render() { m_RenderOnly = true; Panel.Refresh(); }

    string PlainLog()
    {
        var (h, rows) = m_Source(this);
        var text = h + "\n" + string.Join("\n", rows.Select(r => "  " + r.Text.Replace("\v", " — ").Replace("\n", "\n      ")));
        return System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", "");
    }

    string Build()
    {
        int sel = Refresh();
        int headLines = HeaderLines();
        Window(sel, headLines, out int start, out int end);
        return BuildText(start, end, sel, headLines);
    }

    /// <summary>Строки от источника (кроме перерисовки), выбор на ближайшем или на прежнем месте, сброс «крутилок».</summary>
    int Refresh()
    {
        if (!m_RenderOnly)
        {
            var (h, rows) = m_Source(this);
            m_Header = h ?? "";
            m_Rows = rows;
        }
        m_RenderOnly = false;

        // Первое открытие — выбор на ближайшем; выбранный пропал (подобран) — выбор встаёт на то же место списка.
        int sel = Index();
        if (sel < 0 && m_Rows.Count > 0)
        {
            sel = m_SelId == null ? Nearest() : Mathf.Clamp(m_SelIndex, 0, m_Rows.Count - 1);
            m_SelId = m_Rows[sel].Id;
        }
        if (sel >= 0) m_SelIndex = sel;
        // Выбор ушёл на другую строку — сбрасываем «крутилки» (количество в add не запоминается).
        if (sel >= 0 && m_SelId != m_ShownSel) { m_ShownSel = m_SelId; SelectionChanged?.Invoke(); }
        return sel;
    }

    int HeaderLines() => m_Header.Length == 0 ? 0 : m_Header.Split('\n').Length;

    /// <summary>Окно списка вокруг выбранного, по числу строк экрана.</summary>
    void Window(int sel, int headLines, out int start, out int end)
    {
        int budget = Mathf.Max(4, s_ListLines - headLines - 2);
        int Lines(int i) => m_Rows[i].Text.Split('\n').Length;
        start = 0; int used = 0;
        if (sel >= 0)
        {
            start = sel; used = Lines(sel);
            while (start > 0 && used + Lines(start - 1) <= budget / 2) { start--; used += Lines(start); }
        }
        end = start; used = 0;
        while (end < m_Rows.Count && used + Lines(end) <= budget) { used += Lines(end); end++; }
        while (start > 0 && used + Lines(start - 1) <= budget) { start--; used += Lines(start); }
    }

    /// <summary>Текст панели: шапка, окно строк, описание и подсказка; служебные символы — для Draw.</summary>
    string BuildText(int start, int end, int sel, int headLines)
    {
        var sb = new StringBuilder();
        // Самое длинное название левой колонки — по ВСЕМ строкам списка, не только видимым: иначе граница колонки
        // скачет при каждом сдвиге выбора (замечание пользователя, 2026-11-05). Draw берёт её из первой строки (\u0001…).
        var longest = m_Rows.Select(r => r.Text.Split('\n')[0]).Where(t => t.IndexOf('\v') > 0).Select(t => t[..t.IndexOf('\v')])
            .OrderByDescending(t => s_Tag.Replace(t, "").Length).FirstOrDefault();
        if (longest != null) sb.Append('\u0001').Append(longest).Append('\n');
        // Шапка в цвете (просьба пользователя, 2026-11-05): название панели — золотым, строки под ним — голубым
        // (свои цвета внутри строки, например сцена, — поверх).
        if (headLines > 0)
        {
            var hl = m_Header.Split('\n');
            for (int k = 0; k < hl.Length; k++)
                sb.AppendLine(hl[k].Length == 0 ? "" : $"<color={(k == 0 ? "#ffc857" : "#9fd0ff")}>{hl[k]}</color>");
        }
        sb.AppendLine(start > 0 ? $"   ↑ ещё {start}" : "");
        // Строка списка: «стрелка \t значок \t текст» — Draw рисует их тремя колонками, текст всегда с одной вертикали.
        string Paint(string s, string color) => s.Length == 0 || color == null ? s : $"<color={color}>{s}</color>";
        for (int i = start; i < end; i++)
        {
            var row = m_Rows[i];
            var lines = row.Text.Split('\n');
            bool on = i == sel;
            for (int k = 0; k < lines.Length; k++)
            {
                string color = on ? "yellow" : k > 0 ? "#c8c8c8" : null;
                // Значение между стрелками — только у выбранной строки (решение пользователя, 2026-11-07).
                var line = lines[k];
                if (on && k == 0 && row.Param != null)
                {
                    var v = row.Param();
                    if (!string.IsNullOrEmpty(v)) line += $"   <color=#9fd0ff>◀ {v} ▶</color>";
                }
                sb.AppendLine(Paint(on && k == 0 ? "▶" : "", color) + "\t" + Paint(k == 0 ? row.Sign : "", color) + "\t" + Paint(line, color));
            }
        }
        if (end < m_Rows.Count) sb.AppendLine($"   ↓ ещё {m_Rows.Count - end}");
        sb.Append('\f');
        // Блок описания (F5): постоянной высоты, есть у списка, где описание есть хоть у одной строки.
        if (m_Rows.Any(r => r.Desc != null)) sb.Append((sel >= 0 ? m_Rows[sel].Desc : null) ?? "").Append('\f');
        bool groups = m_Rows.Any(r => r.Group != null);
        var enter = m_EnterHint ?? (groups ? "раскрыть/свернуть стопку, на предмете — телепорт" : "телепорт");
        var selHint = sel >= 0 ? m_Rows[sel].Hint : null;
        if (selHint != null) enter = selHint;
        var back = m_Rows.Any(r => r.Group != null || r.Expand != null) ? " · Backspace — свернуть" : "";
        if (sel >= 0 && m_Rows[sel].Fav != null) back += " · + / − — избранное";
        sb.Append($"<color=#9fd0ff>↑ ↓ — выбрать (держи — быстрее) · Enter — {enter}{back} · {m_KeyName}/Esc — закрыть</color>");
        return sb.ToString();
    }

    /// <summary>Ближайший к игроку пункт верхнего уровня, к которому можно телепортироваться или который можно раскрыть.</summary>
    int Nearest()
    {
        var me = GameManager.GetPlayerTransform();
        int best = 0; float bd = float.MaxValue;
        if (me == null) return 0;
        for (int i = 0; i < m_Rows.Count; i++)
        {
            var r = m_Rows[i];
            if (r.Child || (r.Teleport == null && r.Group == null)) continue;
            float d = (r.Pos - me.position).sqrMagnitude;
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    /// <summary>Каждый кадр: выбором управляет открытая панель.</summary>
    public static void UpdateAll()
    {
        foreach (var l in s_All) if (l.Panel.On) { l.Update(); return; }
    }

    /// <summary>Сцена сменилась: строки держат замыкания на убитые объекты (телепорт), выбор — на их Id (аудит 13.12).
    /// Раскрытые списки (m_Open) не трогаем: это ключи строк, а не объекты сцены, — панель остаётся в том же виде.</summary>
    public static void ResetAll()
    {
        foreach (var l in s_All)
        {
            l.m_Rows = new List<ListRow>();
            l.m_Header = "";
            l.m_SelId = null;
            l.m_ShownSel = null;
            l.m_SelIndex = 0;
            l.m_RenderOnly = false;
            l.m_HoldStart = 0;
            l.m_HoldNext = 0;
        }
    }

    void Update()
    {
        // Пока открыта консоль, стрелки и Enter — её (история, ввод команды).
        if (GameManager.GetPlayerTransform() == null || Con.IsOn || m_Rows.Count == 0) return;

        float now = Time.unscaledTime;
        // ← → — параметр выбранной строки, повтор и разгон как у ↑↓.
        var cur = Index() >= 0 ? m_Rows[Index()] : null;
        if (StepParam(cur, now)) return;
        if (MoveByHold(now)) return;

        int sel = Index();
        if (sel < 0) return;
        var row = m_Rows[sel];
        if (CollapseBackspace(row)) return;
        if (ToggleFavorite(row)) return;
        if (!(Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) return;
        ExecuteEnter(row);
    }

    /// <summary>← → по строке с параметром; true — кадр обработан (в том числе пауза между повторами).</summary>
    bool StepParam(ListRow cur, float now)
    {
        if (cur?.Step != null)
        {
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool rightNow = Input.GetKeyDown(KeyCode.RightArrow), leftNow = Input.GetKeyDown(KeyCode.LeftArrow);
            if (rightNow || leftNow) { cur.Step(rightNow ? 1 : -1, shift); Panel.Refresh(); m_HoldStart = now; m_HoldNext = now + 0.35f; return true; }
            int h = Input.GetKey(KeyCode.RightArrow) ? 1 : Input.GetKey(KeyCode.LeftArrow) ? -1 : 0;
            if (h != 0)
            {
                if (now < m_HoldNext) return true;
                cur.Step(h, shift); Panel.Refresh();
                m_HoldNext = now + Mathf.Lerp(0.12f, 0.02f, Mathf.Clamp01((now - m_HoldStart - 0.35f) / 2.5f));
                return true;
            }
        }
        return false;
    }

    /// <summary>↑ ↓ — выбор; зажатая стрелка повторяет и ускоряется; true — кадр обработан.</summary>
    bool MoveByHold(float now)
    {
        bool downNow = Input.GetKeyDown(KeyCode.DownArrow), upNow = Input.GetKeyDown(KeyCode.UpArrow);
        if (downNow || upNow) { Move(downNow ? 1 : -1); m_HoldStart = now; m_HoldNext = now + 0.35f; return true; }
        int dir = Input.GetKey(KeyCode.DownArrow) ? 1 : Input.GetKey(KeyCode.UpArrow) ? -1 : 0;
        if (dir != 0)
        {
            if (now < m_HoldNext) return true;
            Move(dir);
            // Зажатая стрелка: шаг раз в 0,12 с, за 2,5 с разгоняется до 0,02 с.
            m_HoldNext = now + Mathf.Lerp(0.12f, 0.02f, Mathf.Clamp01((now - m_HoldStart - 0.35f) / 2.5f));
            return true;
        }
        return false;
    }

    /// <summary>Backspace — свернуть список, в котором выбор; true — кадр обработан.</summary>
    bool CollapseBackspace(ListRow row)
    {
        if (!Input.GetKeyDown(KeyCode.Backspace)) return false;
        // Backspace — свернуть список, в котором выбор (решение пользователя, 2026-11-05): раскрытый под строкой — его,
        // иначе тот, в котором строка; выбор встаёт на заголовок свёрнутого.
        string key = row.Expand != null && m_Open.Contains(row.Expand) ? row.Expand
                   : !row.Child && row.Group != null && m_Open.Contains(row.Group) ? row.Group
                   : row.Child ? row.Group : null;
        if (key == null || !m_Open.Remove(key)) return true;
        var head = m_Rows.FindIndex(r => r.Expand == key || (r.Group == key && !r.Child));
        if (head >= 0) { m_SelId = m_Rows[head].Id; m_SelIndex = head; }
        Panel.Refresh();
        return true;
    }

    /// <summary>+ / − — в «Избранное» и из него; true — кадр обработан.</summary>
    bool ToggleFavorite(ListRow row)
    {
        if (row.Fav == null) return false;
        // + / − — в «Избранное» и из него (панель команд). «+» — и Shift+=, и = без Shift, и на цифровом блоке.
        bool plus = Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.KeypadPlus);
        bool minus = Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus);
        if (!plus && !minus) return false;
        row.Fav(plus); Panel.Refresh();
        return true;
    }

    /// <summary>Enter: раскрыть подсписок или стопку, иначе телепорт; панель команд сразу показывает ответ.</summary>
    void ExecuteEnter(ListRow row)
    {
        if (row.Expand != null)
        {
            if (!m_Open.Remove(row.Expand)) m_Open.Add(row.Expand);
            Panel.Refresh();
            return;
        }
        if (row.Group != null && !row.Child)
        {
            // Стопка: Enter раскрывает и сворачивает; телепорт — только к конкретной штуке.
            if (!m_Open.Remove(row.Group)) m_Open.Add(row.Group);
            Panel.Refresh();
            return;
        }
        row.Teleport?.Invoke();
        if (row.Step != null || m_EnterHint != null) Panel.Refresh(); else Render();   // панель команд: в строке сразу ответ команды
    }

    void Move(int d)
    {
        int i = Index();
        if (i < 0) i = m_SelIndex;
        int from = i;
        i = Mathf.Clamp(i + d, 0, m_Rows.Count - 1);
        while (m_Rows[i].Spacer && i + d >= 0 && i + d < m_Rows.Count) i += d;   // разделители перескакиваем
        if (m_Rows[i].Spacer) i = from;
        m_SelId = m_Rows[i].Id; m_SelIndex = i;
        Render();
    }

    /// <summary>Стопка одинаковых вещей: одна строка «[+] Название ×N»; раскрытая — ещё по строке на штуку.
    /// Штуки в постоянном порядке; одиночная вещь — обычная строка с телепортом.</summary>
    public static void AddStack(List<ListRow> rows, SelectList l, string prefix, string key, List<GearItem> items)
    {
        items = items.Where(g => g != null).OrderBy(g => g.GetInstanceID()).ToList();
        int n = items.Count;
        if (n == 0) return;
        string group = n > 1 ? prefix + key : null;
        bool open = group != null && l.IsOpen(group);
        GearItem Nearest()
        {
            var me = GameManager.GetPlayerTransform();
            var alive = items.Where(g => g != null).ToList();
            return me == null ? alive.FirstOrDefault() : alive.OrderBy(g => (g.transform.position - me.position).sqrMagnitude).FirstOrDefault();
        }
        rows.Add(new ListRow
        {
            Id = prefix + key, Group = group, Pos = Nearest().transform.position,
            Sign = n > 1 ? (open ? "[−]" : "[+]") : "",
            Text = $"{key}{(n > 1 ? $" ×{n}" : "")}",
            Teleport = n > 1 ? null : () => TeleportTo(Nearest()),
        });
        if (!open) return;
        for (int k = 0; k < n; k++)
        {
            var g = items[k];
            rows.Add(new ListRow { Id = "i" + g.GetInstanceID(), Group = group, Child = true, Pos = g.transform.position,
                Sign = "└", Text = $"{key} №{k + 1}", Teleport = () => TeleportTo(g) });
        }
    }

    public static void TeleportTo(GearItem g)
    {
        if (g == null) return;
        var name = BeachDebug.Gear(g);
        TeleportNear(g.transform.position, g.transform.position.y, Vector3.forward, $"{name} [{g.name}]", name);
    }

    /// <summary>Телепорт к точке: первая свободная точка в 1–1,5 м по кругу, на пол под ней, лицом к цели.</summary>
    public static void TeleportNear(Vector3 target, float baseY, Vector3 forward, string logName, string shownName)
    {
        Vector3 spot = target;
        bool found = false;
        foreach (float r in new[] { 1.0f, 1.5f })
        {
            for (int a = 0; a < 8 && !found; a++)
            {
                var dir = Quaternion.Euler(0, a * 45f, 0) * forward;
                var p = new Vector3(target.x, baseY, target.z) + dir * r;
                if (!Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var feet = hit.point;
                if (Physics.CheckCapsule(feet + Vector3.up * 0.4f, feet + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                spot = feet; found = true;
            }
            if (found) break;
        }
        var look = target - spot; look.y = 0;
        var rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity;
        GameManager.GetPlayerManagerComponent().TeleportPlayer(spot, rot);
        DebugPanelsMod.Log.Msg($"CHI телепорт к {logName} {(found ? "рядом" : "в точку цели")}");
        Con.Log($"Телепорт: {shownName}");
    }
}
