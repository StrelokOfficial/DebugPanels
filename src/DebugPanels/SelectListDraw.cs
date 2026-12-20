using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Il2Cpp;
using UnityEngine;
using Il2CppTLD.Gameplay;

namespace DebugPanels;

sealed partial class SelectList
{
    // ── Отрисовка: панель постоянного размера справа, на всю высоту; длинные строки обрезаются краем ──
    static GUIStyle s_Line, s_Wrap, s_Desc;
    static int s_ListLines = 30;
    const int HintLines = 2, DescLines = 3;

    static void Draw(string text)
    {
        // IMGUI зовёт OnGUI несколько раз за кадр (Layout на каждое событие ввода и один Repaint): раньше панель
        // рисовалась каждый раз, и открытый список съедал до трети кадра (замер 14.12: OnGUI 34 с за 30 с игры).
        // Рисуем только на Repaint — картинка та же, вызовов в 3–5 раз меньше.
        if (Event.current != null && Event.current.type != EventType.Repaint) return;
        EnsureStyles();
        // AppendLine в Windows ставит \r\n: строка с \r на конце в IMGUI этой сборки имеет ширину 0 и не рисуется вовсе.
        var parts = text.Replace("\r", "").Split('\f');
        // Шаг строки — от размера шрифта: lineHeight стиля в этой сборке игры врёт (бывает почти 0 — строки обрезаются целиком).
        float lh = s_Line.fontSize * 1.5f;
        float w = Mathf.Clamp(Screen.width * 0.36f, 420f, 900f), h = Screen.height - 40f, x = Screen.width - w - 20f, y = 20f;
        var box = new Rect(x, y, w, h);
        GUI.Box(box, GUIContent.none); GUI.Box(box, GUIContent.none);
        // parts: список \f [описание \f] подсказка. Описание — постоянные DescLines строк над подсказкой, под чертой.
        bool hasDesc = parts.Length > 2;
        float hintH = lh * HintLines, descH = hasDesc ? lh * DescLines : 0f, listH = h - hintH - descH - 20f;
        s_ListLines = Mathf.Max(6, (int)(listH / lh));
        // Строки списка «стрелка \t значок \t текст» — тремя колонками; строки без \t (заголовок, ↑↓ ещё) — во всю ширину.
        const float arrowW = 22f, signW = 34f;
        var lines = parts[0].Split('\n');
        // Левая из двух колонок («название \v вторая») — по самому длинному названию всего списка (строка \u0001 от Build),
        // не больше 70% строки: при постоянных 42% длинные русские названия сцен обрезались (скриншот пользователя, 2026-11-05).
        float textW = w - 20 - arrowW - signW, leftW = 0f;
        if (lines.Length > 0 && lines[0].StartsWith("\u0001"))
        {
            leftW = s_Line.CalcSize(new GUIContent(s_Tag.Replace(lines[0][1..], ""))).x;
            lines = lines[1..];
        }
        float nameW = Mathf.Clamp(leftW + 16f, textW * 0.25f, textW * 0.7f);
        DrawLines(lines, x, y, w, lh, nameW, arrowW, signW);
        DrawHint(parts, x, y, w, h, lh, hintH, descH);
    }

    /// <summary>Стили: без разметки, цвет — стилем (с richText панели в игре оказались пустыми).</summary>
    static void EnsureStyles()
    {
        if (s_Line == null)
        {
            // Как у консоли F1 (там текст виден): без разметки, цвет — стилем. С richText панели в игре оказались пустыми.
            s_Line = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = false, wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.UpperLeft };
            s_Line.normal.textColor = Color.white;
            s_Wrap = new GUIStyle(s_Line) { wordWrap = true };
            s_Wrap.normal.textColor = Color.white;
            s_Desc = new GUIStyle(s_Wrap);
            s_Desc.normal.textColor = new Color(1f, 0.92f, 0.7f);
        }
    }

    /// <summary>Строки списка: полоса выбора, три колонки, «название \v содержимое» двумя колонками.</summary>
    static void DrawLines(string[] lines, float x, float y, float w, float lh, float nameW, float arrowW, float signW)
    {
        for (int i = 0; i < lines.Length && i < s_ListLines; i++)
        {
            float ly = y + 5 + i * lh;
            var cols = lines[i].Split('\t');
            if (cols.Length < 3) { Label(new Rect(x + 10, ly, w - 20, lh), lines[i], s_Line); continue; }
            // Выбранная строка (вся, со всеми её строчками) — под полупрозрачной белой полосой (решение пользователя, 2026-11-05).
            if (lines[i].Contains("<color=yellow>"))
            {
                var keep = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.16f);
                GUI.DrawTexture(new Rect(x + 4, ly, w - 8, lh), Texture2D.whiteTexture);
                GUI.color = keep;
            }
            Label(new Rect(x + 10, ly, arrowW, lh), cols[0], s_Line);
            Label(new Rect(x + 10 + arrowW, ly, signW, lh), cols[1], s_Line);
            float tx = x + 10 + arrowW + signW, tw = w - 20 - arrowW - signW;
            // Текст «название \v содержимое» — двумя колонками (контейнеры); цвет выбора переносится и на вторую.
            var v = cols[2].IndexOf('\v');
            if (v < 0) { Label(new Rect(tx, ly, tw, lh), cols[2], s_Line); continue; }
            // Явная разметка цвета в начале строки — копируем на колонку содержимого. Раньше здесь был Regex.Match
            // на каждую строку каждый кадр; проверка по индексам делает то же самое дешевле.
            var lead = "";
            if (cols[2].StartsWith("<color="))
            {
                var close = cols[2].IndexOf('>');
                if (close > 7) lead = cols[2][..(close + 1)];
            }
            Label(new Rect(tx, ly, nameW - 8, lh), cols[2][..v], s_Line);
            Label(new Rect(tx + nameW, ly, tw - nameW, lh), lead + cols[2][(v + 1)..], s_Line);
        }
    }

    /// <summary>Описание выбранного (F5) и подсказка внизу.</summary>
    static void DrawHint(string[] parts, float x, float y, float w, float h, float lh, float hintH, float descH)
    {
        if (parts.Length > 2)
        {
            float dy = y + h - hintH - descH - 8;
            GUI.color = new Color(1f, 1f, 1f, 0.35f);
            GUI.DrawTexture(new Rect(x + 10, dy - 3, w - 20, 1), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(x + 10, dy, w - 20, descH), parts[1], s_Desc);
        }
        if (parts.Length > 1) Label(new Rect(x + 10, y + h - hintH - 5, w - 20, hintH), parts[^1], s_Wrap);
    }

    static readonly Dictionary<string, GUIStyle> s_Styles = new();
    static readonly Dictionary<string, float> s_Widths = new();
    static readonly System.Text.RegularExpressions.Regex s_Tag = new("<[^>]+>");

    static readonly System.Text.RegularExpressions.Regex s_Tok = new("<color=([^>]+)>|</color>|<b>|</b>|[^<]+|<");

    /// <summary>Ширина текста: в этой сборке CalcSize дорогой, а строки панели повторяются кадр за кадром.
    /// Ключ — текст и размер/насыщенность шрифта (цвет ширину не меняет).</summary>
    static float WidthOf(GUIStyle st, string s)
    {
        var key = s + "|" + st.fontSize + "|" + st.fontStyle;
        if (s_Widths.TryGetValue(key, out var w)) return w;
        if (s_Widths.Count > 4000) s_Widths.Clear();   // списки сменяются при смене сцены — не копим вечно
        w = st.CalcSize(new GUIContent(s)).x;
        s_Widths[key] = w;
        return w;
    }

    static GUIStyle StyleOf(GUIStyle baseStyle, string color, bool bold)
    {
        var key = color + (bold ? "|b" : "") + (baseStyle.wordWrap ? "|w" : "");
        if (!s_Styles.TryGetValue(key, out var st))
        {
            st = new GUIStyle(baseStyle) { fontStyle = bold ? FontStyle.Bold : FontStyle.Normal };
            st.normal.textColor = ParseColor(color);
            s_Styles[key] = st;
        }
        return st;
    }

    /// <summary>Надпись с нашей разметкой (&lt;color=…&gt;, &lt;b&gt;) без richText (в игре с ним текст пропадал):
    /// строка рисуется кусками, у каждого свой цвет (жёлтая звёздочка в зелёной строке). Выбранная строка (снаружи
    /// жёлтая) — вся жёлтая. Перенос по словам (подсказка внизу) — одним цветом, первым в строке.</summary>
    static void Label(Rect r, string s, GUIStyle baseStyle)
    {
        if (string.IsNullOrEmpty(s)) return;
        if (s.IndexOf('<') < 0) { GUI.Label(r, s, baseStyle); return; }
        if (baseStyle.wordWrap)
        {
            var m = System.Text.RegularExpressions.Regex.Match(s, "<color=([^>]+)>");
            GUI.Label(r, s_Tag.Replace(s, ""), StyleOf(baseStyle, m.Success ? m.Groups[1].Value : "", s.Contains("<b>")));
            return;
        }
        var colors = new List<string>();
        bool bold = false;
        float x = r.x;
        foreach (System.Text.RegularExpressions.Match t in s_Tok.Matches(s))
        {
            if (t.Groups[1].Success) { colors.Add(t.Groups[1].Value); continue; }
            var v = t.Value;
            if (v == "</color>") { if (colors.Count > 0) colors.RemoveAt(colors.Count - 1); continue; }
            if (v == "<b>") { bold = true; continue; }
            if (v == "</b>") { bold = false; continue; }
            if (x >= r.xMax) break;
            string color = colors.Count == 0 ? "" : colors[0] == "yellow" ? "yellow" : colors[^1];
            var st = StyleOf(baseStyle, color, bold);
            float wd = WidthOf(st, v);
            GUI.Label(new Rect(x, r.y, Mathf.Min(wd + 2, r.xMax - x), r.height), v, st);
            x += wd;
        }
    }

    static Color ParseColor(string c)
    {
        if (c == "yellow") return new Color(1f, 0.92f, 0.016f);
        if (c.Length == 7 && c[0] == '#')
        {
            int v = Convert.ToInt32(c.Substring(1), 16);
            return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);
        }
        return Color.white;
    }
}
