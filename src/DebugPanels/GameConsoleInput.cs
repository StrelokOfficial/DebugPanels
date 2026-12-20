using Il2Cpp;
using UnityEngine;

namespace DebugPanels;

/// <summary>Ввод консоли F1: клавиатура, курсор в строке, буфер обмена, дополнение по Tab.
/// Вынесен из GameConsole.cs, чтобы тот не перерос 400 строк.</summary>
static partial class GameConsole
{
    static void AutoComplete()
    {
        var word = s_Input.Trim();
        if (word.Length == 0 || word.Contains(' ')) return;
        var all = new List<string>();
        try { foreach (var c in uConsole.m_CommandsList) if (c.StartsWith(word, StringComparison.OrdinalIgnoreCase)) all.Add(c); }
        catch (Exception ex) { DebugPanelsMod.WarnOnce("DP дополнение по Tab: " + ex.Message); return; }
        if (all.Count == 1) { s_Input = all[0] + " "; s_Caret = s_Input.Length; s_SelAnchor = -1; return; }
        if (all.Count == 0) return;
        // Общее начало и список вариантов.
        var common = all[0];
        foreach (var c in all) while (!c.StartsWith(common, StringComparison.OrdinalIgnoreCase)) common = common[..^1];
        s_Input = common;
        s_Caret = s_Input.Length;
        s_SelAnchor = -1;
        Add(string.Join("   ", all.OrderBy(c => c).Take(40)) + (all.Count > 40 ? $"   … ещё {all.Count - 40}" : ""));
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr owner);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool CloseClipboard();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint format);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h);

    /// <summary>Текст из буфера обмена Windows напрямую (GUIUtility.systemCopyBuffer в IL2CPP может быть вырезан).</summary>
    static string Clipboard()
    {
        if (!OpenClipboard(IntPtr.Zero)) return null;
        try
        {
            var h = GetClipboardData(13); // CF_UNICODETEXT
            if (h == IntPtr.Zero) return null;
            var p = GlobalLock(h);
            try { return p == IntPtr.Zero ? null : System.Runtime.InteropServices.Marshal.PtrToStringUni(p); }
            finally { GlobalUnlock(h); }
        }
        catch (Exception ex) { DebugPanelsMod.WarnOnce("DP буфер обмена: " + ex.Message); return null; }
        finally { CloseClipboard(); }
    }

    /// <summary>Ввод — каждый кадр из Input.inputString (учитывает раскладку): GUI.TextField в выпуске игры вырезан
    /// (TextEditor.SaveBackup: «Method unstripping failed»). Backspace, ← →, Home, End, Delete, Enter, ↑↓ (история),
    /// Tab (дополнение) — свои; Shift+← → выделяет (просьба пользователя, 2026-11-13).</summary>
    public static void Update()
    {
        if (!s_Open) return;
        s_Caret = Mathf.Clamp(s_Caret, 0, s_Input.Length);
        foreach (var ch in Input.inputString)
        {
            if (ch == '\b') Backspace();
            else if (ch == '\n' || ch == '\r') Submit();
            else if (!char.IsControl(ch)) Insert(ch.ToString());
        }
        if (Input.GetKeyDown(KeyCode.KeypadEnter)) Submit();
        // ← → — курсор по строке, Home/End — в начало и конец, Delete — символ справа (просьба пользователя, 2026-11-13):
        // раньше текст можно было менять только с конца. Зажатая стрелка повторяет и ускоряется, как у списков панелей.
        CaretByArrows();
        if (Input.GetKeyDown(KeyCode.Home)) PlaceCaret(0);
        if (Input.GetKeyDown(KeyCode.End)) PlaceCaret(s_Input.Length);
        if (Input.GetKeyDown(KeyCode.Delete)) Delete();
        // Ctrl+V / Shift+Insert — вставка из буфера Windows (просьба пользователя, 2026-11-05); переводы строк — пробелом.
        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if ((ctrl && Input.GetKeyDown(KeyCode.V)) || (shift && Input.GetKeyDown(KeyCode.Insert)))
        {
            var text = Clipboard();
            if (!string.IsNullOrEmpty(text))
                foreach (var ch in text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' '))
                    if (!char.IsControl(ch)) Insert(ch.ToString());
        }
        if (Input.GetKeyDown(KeyCode.UpArrow) && s_History.Count > 0)
        {
            s_HistPos = Mathf.Max(0, s_HistPos - 1);
            s_Input = s_History[s_HistPos];
            s_Caret = s_Input.Length;
            s_SelAnchor = -1;
        }
        if (Input.GetKeyDown(KeyCode.DownArrow))
        {
            if (s_HistPos < s_History.Count - 1) { s_HistPos++; s_Input = s_History[s_HistPos]; }
            else { s_HistPos = s_History.Count; s_Input = ""; }
            s_Caret = s_Input.Length;
            s_SelAnchor = -1;
        }
        if (Input.GetKeyDown(KeyCode.Tab)) AutoComplete();
    }

    static bool HasSelection => s_SelAnchor >= 0 && s_SelAnchor != s_Caret;

    /// <summary>Стереть выделенное, курсор — в начало выделения.</summary>
    static void DeleteSelection()
    {
        int from = Mathf.Min(s_SelAnchor, s_Caret), to = Mathf.Max(s_SelAnchor, s_Caret);
        s_Input = s_Input.Remove(from, to - from);
        s_Caret = from;
        s_SelAnchor = -1;
    }

    /// <summary>Вставить текст в курсор; выделенное заменяется.</summary>
    static void Insert(string text)
    {
        if (HasSelection) DeleteSelection();
        s_SelAnchor = -1;   // Shift-выделение, сведённое к нулю, не должно подсветить новый символ
        s_Input = s_Input.Insert(s_Caret, text);
        s_Caret += text.Length;
    }

    /// <summary>Backspace: стереть выделенное или символ слева.</summary>
    static void Backspace()
    {
        if (HasSelection) { DeleteSelection(); return; }
        s_SelAnchor = -1;
        if (s_Caret == 0) return;
        s_Input = s_Input.Remove(s_Caret - 1, 1);
        s_Caret--;
    }

    /// <summary>Delete: стереть выделенное или символ справа.</summary>
    static void Delete()
    {
        if (HasSelection) { DeleteSelection(); return; }
        s_SelAnchor = -1;
        if (s_Caret < s_Input.Length) s_Input = s_Input.Remove(s_Caret, 1);
    }

    /// <summary>Home/End: Shift тянет выделение от прежней позиции курсора.</summary>
    static void PlaceCaret(int to)
    {
        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
        {
            if (s_SelAnchor < 0) s_SelAnchor = s_Caret;
        }
        else s_SelAnchor = -1;
        s_Caret = Mathf.Clamp(to, 0, s_Input.Length);
    }

    /// <summary>← →: один шаг курсора; зажатая стрелка повторяет и через 2,5 с разгоняется до 0,02 с — как ↑↓ в списках.
    /// С Shift — тянет выделение от места, где нажали.</summary>
    static void CaretByArrows()
    {
        float now = Time.unscaledTime;
        bool rightNow = Input.GetKeyDown(KeyCode.RightArrow), leftNow = Input.GetKeyDown(KeyCode.LeftArrow);
        int dir = rightNow || leftNow ? (rightNow ? 1 : -1)
                : Input.GetKey(KeyCode.RightArrow) ? 1 : Input.GetKey(KeyCode.LeftArrow) ? -1 : 0;
        if (rightNow || leftNow) { s_HoldStart = now; s_HoldNext = now + 0.35f; }
        else if (dir != 0)
        {
            if (now < s_HoldNext) return;
            s_HoldNext = now + Mathf.Lerp(0.12f, 0.02f, Mathf.Clamp01((now - s_HoldStart - 0.35f) / 2.5f));
        }
        else return;
        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
        {
            if (s_SelAnchor < 0) s_SelAnchor = s_Caret;
        }
        else s_SelAnchor = -1;
        s_Caret = Mathf.Clamp(s_Caret + dir, 0, s_Input.Length);
    }

    /// <summary>Снять блокировку ввода, если сцена закрылась с открытой консолью: иначе игра остаётся без клавиатуры
    /// до перезапуска. Вызывается при выгрузке сцены и выходе из игры.</summary>
    public static void ReleaseFocus()
    {
        if (!s_Open && !s_Pushed) return;
        s_Open = false;
        s_SelAnchor = -1;
        try { if (Con.Exists) uConsole.m_On = false; } catch (Exception ex) { DebugPanelsMod.WarnOnce("DP консоль: снятие сцены: " + ex.Message); }
        // s_Own мог обнулиться вместе со сценой: тогда парного Pop нет, просто забываем флаг.
        if (s_Own == null) s_Pushed = false;
        Block(false);
    }

    /// <summary>Журнал команд для описаний в F5 (план с пользователем, 2026-11-05): каждая выполненная команда
    /// (консоль F1 и панель F5) с ответом — в UserData/DebugPanels/commands-log.txt.</summary>
    static void LogCommand(string cmd, string answer)
    {
        try
        {
            var dir = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "DebugPanels");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "commands-log.txt");
            // Журнал нужен для описаний в F5, но не должен расти бесконечно: за 1 МБ новые строки не пишем.
            if (File.Exists(path) && new FileInfo(path).Length > 1024 * 1024)
            {
                DebugPanelsMod.WarnOnce("DP журнал команд: достиг 1 МБ, новые строки не пишутся");
                return;
            }
            File.AppendAllText(path,
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\t{cmd}\t{answer.Replace("\r", "").Replace('\n', ' ')}\n");
        }
        catch (Exception ex) { DebugPanelsMod.WarnOnce("DP журнал команд не записан: " + ex.Message); }
    }
}
