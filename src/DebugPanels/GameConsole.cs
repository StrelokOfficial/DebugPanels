using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace DebugPanels;

/// <summary>Своя консоль на F1 (решение пользователя, 2026-11-05): в выпуске игры консоли нет совсем (ни заготовки, ни uConsole).
/// Движок команд — игровой: скрытый компонент uConsole (реестр команд, разбор аргументов), команды игры регистрирует ConsoleManager.
/// Окно, ввод, история, дополнение — свои (IMGUI). Пока консоль открыта, uConsole.m_On = true: игра по нему не берёт ввод персонажа.</summary>
static partial class GameConsole
{
    static uConsole s_Own;               // наш скрытый компонент (null — консоль чужая или ещё не создана)
    static bool s_Open, s_Commands;
    static string s_Input = "";
    static int s_Caret;                  // курсор в s_Input, 0..Length
    static int s_SelAnchor = -1;         // начало выделения Shift+стрелками; -1 — выделения нет
    static float s_HoldStart, s_HoldNext; // повтор ← →, как у списков панелей
    static readonly List<string> s_Lines = new();
    static readonly List<string> s_History = new();
    static int s_HistPos;
    static bool s_HistoryLoaded;
    static GUIStyle s_Text, s_Cmd, s_Err, s_Field;
    const int FontSize = 18;
    const int MaxLines = 300;
    const int MaxHistory = 50;           // в файле и в ↑↓; просьба пользователя — хотя бы 20
    static readonly Color CaretColor = new(1f, 0.62f, 0.15f); // оранжевый: виден на чёрном фоне, не сливается с белым текстом
    static readonly Color SelectColor = new(0.25f, 0.5f, 0.9f, 0.45f); // подсветка выделенного под белым текстом

    public static bool Own => s_Own != null;
    public static bool Open => s_Open;

    /// <summary>Создать скрытую консоль игры, если её нет. Возвращает, есть ли консоль (своя или чужая).</summary>
    public static bool Ensure()
    {
        LoadHistory();
        if (uConsole.m_Instance != null) { RegisterGameCommands(); return true; }
        var go = new GameObject("DebugPanels_Console");
        go.SetActive(false);   // поля до Awake
        UnityEngine.Object.DontDestroyOnLoad(go);
        var c = go.AddComponent<uConsole>();
        c.enabled = false;     // Update игры ждёт окно-заготовку, которой в выпуске нет; ввод и отрисовка — наши
        c.m_MaxHistoryLines = 50;
        c.m_MaxLogLines = MaxLines;
        c.m_LogUnityMessages = false;
        try { go.SetActive(true); }
        catch (Exception ex) { DebugPanelsMod.Log.Warning("DP консоль: Awake: " + ex.Message); }
        if (uConsole.m_Instance == null) uConsole.m_Instance = c;
        s_Own = c;
        DebugPanelsMod.Log.Msg($"DP консоль создана модом: {(uConsole.m_Instance != null ? "да" : "НЕТ")}");
        RegisterGameCommands();
        return uConsole.m_Instance != null;
    }

    /// <summary>Свои команды вместо пустых в выпуске игры (2026-11-05): имя → обработчик с аргументами. Перехватываются до команд игры,
    /// поэтому trader_trust игры (пустая) заменена своей.</summary>
    static readonly Dictionary<string, Action<string[]>> s_OwnCmds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["trader_trust_max"] = _ => SetTrust(null),
        ["trader_trust"] = a =>
        {
            if (a.Length == 0 || !int.TryParse(a[0], out var v)) { Add("Укажи доверие числом: trader_trust 50 (от −100 до 500)", Kind.Err); return; }
            SetTrust(v);
        },
        // Предметы заданий торговца (имена — из прохождения пользователя, 2026-11-05; журнал ЧИСТИЛИЩА).
        ["trader_quest_docs1"] = _ => Give("GEAR_HiddenWallCache", "GEAR_BunkerPapers1", "GEAR_BunkerSchematic_A"),
        ["trader_quest_docs2"] = _ => Give("GEAR_HiddenWallCache2", "GEAR_BunkerPapers2", "GEAR_BunkerSchematic_B"),
        ["trader_quest_docs3"] = _ => Give("GEAR_HiddenWallCache3", "GEAR_BunkerPapers3", "GEAR_BunkerSchematic_C"),
        ["trader_quest_bones"] = _ => Give("GEAR_TraderWyattBonesNote", "GEAR_BunkerPapers4"),
        ["trader_quest_wheel"] = _ => Give("GEAR_HatchWheel", "GEAR_TraderWyattBones"),
        // Переход в другой наружный регион текущего забега штатным путём игры (см. CommandsTravel.cs).
        ["travel"] = a => Add(CommandsDebug.Travel(a)),
        // Как mf_clear из ModForge (просьба пользователя, 2026-11-05): всё из инвентаря методом игры Inventory.DestroyAllGear.
        ["inventory_clear"] = _ =>
        {
            var inv = GameManager.GetInventoryComponent();
            var n = inv?.m_Items?.Count ?? 0;
            inv?.DestroyAllGear();
            var msg = $"inventory_clear: убрано предметов {n}";
            DebugPanelsMod.Log.Msg(msg);
            Add(msg);
        },
    };

    /// <summary>Пустые в выпуске команды торговца (trader_* игры) в панели F5 не показываем — только свои.</summary>
    public static bool HiddenInPanel(string name) => name.StartsWith("trader_") && !s_OwnCmds.ContainsKey(name);

    /// <summary>Выдать вещи командой игры add (она работает в выпуске).</summary>
    static void Give(params string[] gear)
    {
        foreach (var g in gear)
        {
            string r;
            try { r = uConsole.RunCommand("add " + g)?.ToString(); } catch (Exception ex) { r = "ошибка " + ex.Message; }
            Add($"add {g}{(string.IsNullOrWhiteSpace(r) ? "" : ": " + r)}");
        }
    }

    /// <summary>Доверие торговца — обычным путём игры (TraderManager.AddTrust), чтобы сработали открытия по порогам
    /// (обмены, разговоры, улучшения). null — максимум. Просьба пользователя, 2026-11-05.</summary>
    static void SetTrust(int? target)
    {
        var tm = UnityEngine.Object.FindObjectOfType<Il2CppTLD.Trader.TraderManager>();
        if (tm == null) { Add("Торговца нет: команда работает только в забеге", Kind.Err); return; }
        if (!tm.IsSystemEnabled) { Add("Торговец в этом забеге выключен", Kind.Err); return; }
        int was = tm.CurrentTrust, max = tm.MaxTrust, min = tm.MinTrust;
        int to = Mathf.Clamp(target ?? max, min, max);
        // Список всех обменов игра грузит не сразу; без него AddTrust падает внутри UnlockImprovement (GetPossibleExchanges, 2026-11-05)
        // и открытые по пути улучшения теряются: открываются только при превышении рекорда доверия (m_HighestTrust).
        try
        {
            var h = Il2CppTLD.Trader.TraderManager.s_AllTradeExchanges;
            if (h.IsValid()) { if (!h.IsDone) h.WaitForCompletion(); }
            else if (tm.m_TradeExchangeLabel != null)
            {
                Il2CppTLD.Trader.TraderManager.s_AllTradeExchanges = UnityEngine.AddressableAssets.Addressables.LoadAssetsAsync<Il2CppTLD.Trader.TradeExchange>(
                    (Il2CppSystem.Object)(Il2CppSystem.String)tm.m_TradeExchangeLabel.labelString, null);
                Il2CppTLD.Trader.TraderManager.s_AllTradeExchanges.WaitForCompletion();
            }
        }
        catch (Exception ex) { DebugPanelsMod.Log.Warning("DP доверие: список обменов: " + ex.Message); }
        if (to != was) tm.AddTrust(to - was);
        // Догон улучшений: пороги 250/350/450; какой порог какое улучшение даёт, из игры не прочитать (поле перечисления
        // в обобщённой структуре читается мусором) — когда доверие прошло все пороги, открываем оба вида.
        try
        {
            var st = tm.m_CurrentState;
            int top = int.MinValue;
            foreach (var u in tm.m_TraderImprovementUnlocks) top = Math.Max(top, u.TrustThreshold);
            if (st != null && top != int.MinValue && tm.CurrentTrust >= top)
                foreach (var imp in new[] { Il2CppTLD.Trader.TraderImprovement.MoreRareExchanges, Il2CppTLD.Trader.TraderImprovement.CheaperPrice })
                    if (!st.m_UnlockedTraderImprovements.Contains(imp)) tm.UnlockImprovement(imp);
        }
        catch (Exception ex) { DebugPanelsMod.Log.Warning("DP доверие: улучшения: " + ex.Message); }
        var s = tm.m_CurrentState;
        string opened = s == null ? "" : $"; открыто обменов {s.m_UnlockedExchangeNames?.Count}, разговоров {s.m_UnlockedConversations?.Count}, улучшений {s.m_UnlockedTraderImprovements?.Count}";
        Add($"Доверие торговца: было {was}, стало {tm.CurrentTrust} (от {min} до {max}){opened}");
        DebugPanelsMod.Log.Msg($"DP доверие торговца: было {was}, стало {tm.CurrentTrust} (от {min} до {max}){opened}");
    }

    /// <summary>Выполнить свою команду, если это она.</summary>
    static bool TryOwn(string cmd)
    {
        var parts = cmd.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !s_OwnCmds.TryGetValue(parts[0], out var h)) return false;
        try { h(parts.Skip(1).ToArray()); } catch (Exception ex) { Add("Ошибка: " + ex.Message, Kind.Err); }
        return true;
    }

    /// <summary>Команды игры (add, …) — ConsoleManager.RegisterCommands. Не Initialize: он ещё грузит названия вещей
    /// для дополнения (StoreAutoCompleteGearNames) и в меню падает на Addressables, до регистрации не доходя. Один раз.</summary>
    static void RegisterGameCommands()
    {
        if (s_Commands || !Own) return;
        s_Commands = true;
        int before = Count();
        try { ConsoleManager.RegisterCommands(); }
        catch (Exception ex) { DebugPanelsMod.Log.Warning("DP команды игры: " + ex.Message); }
        DebugPanelsMod.Log.Msg($"DP команды игры: было {before}, стало {Count()}; add: {uConsole.m_CommandsList.Contains("add")}; список — UserData/DebugPanels/commands.txt");
        // Свои команды: отладочные команды торговца в выпуске игры пустые (сделка не закрывается, доверие не растёт — 2026-11-05).
        // Имя в списке команд игры — для дополнения Tab и панели F5; выполняет TryOwn.
        foreach (var n in s_OwnCmds.Keys)
            try { if (!uConsole.m_CommandsList.Contains(n)) uConsole.RegisterCommand(n, new Action(() => { })); }
            catch (Exception ex) { DebugPanelsMod.Log.Warning($"DP {n}: " + ex.Message); }
        try
        {
            var dir = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "DebugPanels");
            Directory.CreateDirectory(dir);
            var names = new List<string>();
            // Имя и через табуляцию справка игры (если есть).
            foreach (var c in uConsole.m_CommandsList)
            {
                string h = null;
                try { if (uConsole.m_CommandsHelp.ContainsKey(c)) h = uConsole.m_CommandsHelp[c]; } catch (Exception ex) { DebugPanelsMod.WarnOnce("DP справка команд: " + ex.Message); }
                names.Add(string.IsNullOrWhiteSpace(h) ? c : c + "\t" + h.Replace("\r", "").Replace("\n", " "));
            }
            names.Sort(StringComparer.Ordinal);
            File.WriteAllLines(Path.Combine(dir, "commands.txt"), names);
        }
        catch (Exception ex) { DebugPanelsMod.Log.Warning("DP список команд: " + ex.Message); }
    }

    /// <summary>Список команд игры для дополнения и панели F5 (перенесено из GameConsole.cs, чтобы не перерастал 400 строк).</summary>
    static int Count()
    {
        try { return uConsole.m_CommandsList?.Count ?? -1; }
        catch (Exception ex) { DebugPanelsMod.WarnOnce("DP список команд: " + ex.Message); return -1; }
    }

    /// <summary>Открыть консоль с набранным текстом (панель команд: дописать параметры и нажать Enter).</summary>
    public static void OpenWith(string text)
    {
        DebugPanel.CloseAll();
        if (!Own) { if (Con.Exists) uConsole.TurnOn(); return; }   // чужая консоль: набрать за неё не можем
        SetOpen(true);
        s_Input = text;
        s_Caret = s_Input.Length;
        s_SelAnchor = -1;
    }

    public static void SetOpen(bool open)
    {
        if (!Own) return;
        s_Open = open;
        s_SelAnchor = -1;   // при закрытии/открытии выделение не переживает потерю фокуса

        try { uConsole.m_On = open; } catch (Exception ex) { DebugPanelsMod.WarnOnce("DP консоль: состояние: " + ex.Message); }
        Block(open);
    }

    static bool s_Pushed;

    /// <summary>Пока консоль открыта, игра не берёт клавиатуру и мышь (просьба пользователя, 2026-11-05): свой контекст
    /// ввода игры (InputManager.PushContext, как у её меню) — персонаж и камера читают ввод только в своём контексте.</summary>
    static void Block(bool on)
    {
        if (on == s_Pushed || s_Own == null) return;
        try
        {
            if (on) InputManager.PushContext(s_Own); else InputManager.PopContext(s_Own);
            s_Pushed = on;
        }
        catch (Exception ex) { DebugPanelsMod.Log.Warning("DP консоль: контекст ввода: " + ex.Message); }
    }

    /// <summary>Вывод консоли: всё, что игра и команды пишут через uConsole.Log. Ловим ДО вызова: у нашей консоли нет окна-заготовки,
    /// и сам Log игры до вывода не доходит. Своя консоль — текст берём себе и игре не отдаём; чужая (DeveloperConsole) — не мешаем.</summary>
    [HarmonyPatch(typeof(uConsole), nameof(uConsole.Log))]
    static class CaptureLog
    {
        static bool Prefix(string __0)
        {
            if (!Own) return true;
            Add(__0);
            return false;
        }
    }

    enum Kind { Out, Cmd, Err }
    static readonly List<Kind> s_Kinds = new();

    static void Add(string text, Kind kind = Kind.Out)
    {
        if (text == null) return;
        foreach (var l in text.Replace("\r", "").Split('\n')) { s_Lines.Add(l); s_Kinds.Add(kind); }
        if (s_Lines.Count > MaxLines) { int n = s_Lines.Count - MaxLines; s_Lines.RemoveRange(0, n); s_Kinds.RemoveRange(0, n); }
    }

    /// <summary>Выполнить: строка команды — жёлтым; ответ команды; ничего не напечатала — «выполнено»; нет такой — красным.</summary>
    static void Submit()
    {
        var cmd = s_Input.Trim();
        s_Input = "";
        s_Caret = 0;
        s_SelAnchor = -1;
        Exec(cmd);
    }

    /// <summary>Выполнить команду без окна (панель команд F5): в консоли она тоже видна. Возвращает ответ команды.</summary>
    public static string Run(string cmd)
    {
        if (!Own)
        {
            string r;
            try { r = uConsole.RunCommand(cmd)?.ToString() ?? ""; } catch (Exception ex) { r = "Ошибка: " + ex.Message; }
            LogCommand(cmd, r);
            return r;
        }
        Exec(cmd);
        var res = Answer(cmd);
        return res == "выполнено" ? "" : res;   // «выполнено» — только в консоли, в панели не нужно (решение пользователя, 2026-11-05)
    }

    /// <summary>Ответ последней выполненной команды — строки после «> команда».</summary>
    static string Answer(string cmd)
    {
        int at = s_Lines.LastIndexOf("> " + cmd);
        return at < 0 ? "" : string.Join(" ", s_Lines.Skip(at + 1));
    }

    /// <summary>История команд — в UserData/DebugPanels/command-history.txt (просьба пользователя, 2026-11-13):
    /// раньше жила только до выхода из игры, и однотипные тесты приходилось набирать заново.</summary>
    static string HistoryPath => Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "DebugPanels", "command-history.txt");

    static void LoadHistory()
    {
        if (s_HistoryLoaded) return;
        s_HistoryLoaded = true;
        try
        {
            if (!File.Exists(HistoryPath)) return;
            foreach (var line in File.ReadAllLines(HistoryPath))
            {
                var cmd = line.Trim();
                if (cmd.Length == 0 || (s_History.Count > 0 && s_History[^1] == cmd)) continue;
                s_History.Add(cmd);
            }
            if (s_History.Count > MaxHistory) s_History.RemoveRange(0, s_History.Count - MaxHistory);
            s_HistPos = s_History.Count;
        }
        catch (Exception ex) { DebugPanelsMod.WarnOnce("DP история команд: " + ex.Message); }
    }

    static void SaveHistory()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(HistoryPath));
            File.WriteAllLines(HistoryPath, s_History);
        }
        catch (Exception ex) { DebugPanelsMod.WarnOnce("DP история команд не записана: " + ex.Message); }
    }

    static void Exec(string cmd)
    {
        if (cmd.Length == 0) return;
        Add("> " + cmd, Kind.Cmd);
        if (s_History.Count == 0 || s_History[^1] != cmd)
        {
            s_History.Add(cmd);
            if (s_History.Count > MaxHistory) s_History.RemoveRange(0, s_History.Count - MaxHistory);
            SaveHistory();
        }
        s_HistPos = s_History.Count;
        // Имя команды — без учёта регистра (просьба пользователя, 2026-12-17): uConsole хранит имена в нижнем регистре
        // и сам приводит к нему имя перед поиском, поэтому сверяем так же; аргументы после имени не трогаем.
        var name = cmd.Split(' ')[0].ToLowerInvariant();
        if (TryOwn(cmd)) { LogCommand(cmd, Answer(cmd)); return; }
        bool known;
        try { known = uConsole.m_CommandsList.Contains(name); } catch { known = true; }
        if (!known) { Add("Нет такой команды", Kind.Err); return; }
        int before = s_Lines.Count;
        try
        {
            var result = uConsole.RunCommand(cmd);
            if (result != null) Add(result.ToString());
        }
        catch (Exception ex) { Add("Ошибка: " + ex.Message, Kind.Err); }
        if (s_Lines.Count == before) Add("выполнено");
        LogCommand(cmd, Answer(cmd));
    }

    /// <summary>Окно сверху на 45% экрана: вывод и строка ввода (надпись с мигающим оранжевым курсором).</summary>
    public static void OnGUI()
    {
        if (!s_Open) return;
        // Рисуем только на Repaint: IMGUI зовёт OnGUI на каждое событие ввода, а картинка нужна раз за кадр.
        if (Event.current != null && Event.current.type != EventType.Repaint) return;
        // Шаг строки — от размера шрифта: lineHeight стиля в этой сборке игры меньше реального, строки налезали.
        if (s_Text == null)
        {
            s_Text = new GUIStyle(GUI.skin.label) { fontSize = FontSize, richText = false, wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft };
            s_Text.normal.textColor = Color.white;
            s_Cmd = new GUIStyle(s_Text); s_Cmd.normal.textColor = new Color(1f, 0.85f, 0.3f);
            s_Err = new GUIStyle(s_Text); s_Err.normal.textColor = new Color(1f, 0.45f, 0.4f);
            s_Field = new GUIStyle(s_Text) { fontSize = FontSize + 2 };
        }
        float lh = FontSize * 1.5f, fieldH = (FontSize + 2) * 1.8f, h = Screen.height * 0.45f;
        var box = new Rect(0, 0, Screen.width, h);
        GUI.Box(box, GUIContent.none); GUI.Box(box, GUIContent.none); GUI.Box(box, GUIContent.none); GUI.Box(box, GUIContent.none);

        int visible = Mathf.Max(1, (int)((h - fieldH - 20) / lh));
        int from = Mathf.Max(0, s_Lines.Count - visible);
        for (int i = from; i < s_Lines.Count; i++)
        {
            var st = s_Kinds[i] == Kind.Cmd ? s_Cmd : s_Kinds[i] == Kind.Err ? s_Err : s_Text;
            GUI.Label(new Rect(12, 8 + (i - from) * lh, Screen.width - 24, lh), s_Lines[i], st);
        }

        var field = new Rect(5, h - fieldH - 5, Screen.width - 10, fieldH);
        GUI.Box(field, GUIContent.none);
        var line = new Rect(field.x + 8, field.y, field.width - 16, fieldH);
        // Выделение Shift+стрелками — полупрозрачная синяя полоса под текстом.
        if (HasSelection)
        {
            int selFrom = Mathf.Min(s_SelAnchor, s_Caret), selTo = Mathf.Max(s_SelAnchor, s_Caret);
            float x1 = Mathf.Min(line.x + s_Field.CalcSize(new GUIContent("> " + s_Input[..selFrom])).x, line.xMax);
            float x2 = Mathf.Min(line.x + s_Field.CalcSize(new GUIContent("> " + s_Input[..selTo])).x, line.xMax);
            var keep = GUI.color;
            GUI.color = SelectColor;
            GUI.DrawTexture(new Rect(x1, field.y + (fieldH - FontSize * 1.25f) / 2f, Mathf.Max(0, x2 - x1), FontSize * 1.25f), Texture2D.whiteTexture);
            GUI.color = keep;
        }
        GUI.Label(line, "> " + s_Input, s_Field);
        // Курсор — оранжевая полоса в месте s_Caret: белая «_» сливалась с белым текстом (просьба пользователя, 2026-11-13).
        if (((int)(Time.unscaledTime * 2)) % 2 == 0)
        {
            string prefix = "> " + s_Input[..Mathf.Clamp(s_Caret, 0, s_Input.Length)];
            float x = Mathf.Min(line.x + s_Field.CalcSize(new GUIContent(prefix)).x, line.xMax - 3);
            float cy = field.y + (fieldH - FontSize * 1.1f) / 2f;
            var keep = GUI.color;
            GUI.color = CaretColor;
            GUI.DrawTexture(new Rect(x, cy, 3, FontSize * 1.1f), Texture2D.whiteTexture);
            GUI.color = keep;
        }
    }
}
