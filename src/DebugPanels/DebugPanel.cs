using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Il2Cpp;
using UnityEngine;
using Il2CppTLD.Gameplay;

namespace DebugPanels;

/// <summary>Отладочная панель: консольная команда или клавиша включает и выключает её (как debug_weather). Текст обновляется
/// раз в секунду, при включении — ещё в лог. Открыта только одна панель: включение новой выключает прежнюю.</summary>
sealed class DebugPanel
{
    static readonly List<DebugPanel> s_All = new();
    readonly string m_Cmd;
    readonly Func<string> m_Build;
    readonly Func<string> m_LogBuild;
    readonly Action<string> m_Draw;
    readonly KeyCode m_Key;
    bool m_On, m_Registered, m_DrawLogged, m_DrawFailed;
    float m_Next;
    string m_Text = "";

    public bool On => m_On;
    /// <summary>Перестроить текст в ближайшем кадре (после действия пользователя).</summary>
    public void Refresh() => m_Next = 0;

    /// <param name="logBuild">Что писать в лог при включении.</param>
    /// <param name="draw">Отрисовка текста на экране.</param>
    /// <param name="key">Клавиша, открывающая и закрывающая панель.</param>
    public DebugPanel(string cmd, Func<string> build, Func<string> logBuild, Action<string> draw, KeyCode key)
    { m_Cmd = cmd; m_Build = build; m_LogBuild = logBuild ?? build; m_Draw = draw; m_Key = key; s_All.Add(this); }

    public static void DrawAll() { foreach (var p in s_All) p.OnGUI(); }

    /// <summary>Каждый кадр: клавиши панелей (F2 — лут, F3 — контейнеры, F4 — прибой), только в забеге.</summary>
    public static void UpdateKeys()
    {
        if (GameManager.GetPlayerTransform() == null) return;
        // Esc закрывает любую открытую панель и консоль (решение пользователя, 2026-11-05).
        if (EatEscape()) return;
        foreach (var p in s_All)
            if (p.m_Key != KeyCode.None && Input.GetKeyDown(p.m_Key)) { p.Toggle(); return; }
    }

    static int s_EscFrame = -1;

    /// <summary>Esc в этом кадре закрыл панель или консоль — true (и игра этот Esc уже не получит). Зовут и наш Update,
    /// и перехват чтения Esc игрой: кто первый в кадре, тот и закрывает.</summary>
    internal static bool EatEscape()
    {
        if (s_EscFrame == Time.frameCount) return true;
        if (!Input.GetKeyDown(KeyCode.Escape) || !(s_All.Any(p => p.m_On) || Con.IsOn)) return false;
        s_EscFrame = Time.frameCount;
        CloseAll(); Con.Close();
        return true;
    }

    /// <summary>Esc, закрывший панель, не открывает паузу (решение пользователя, 2026-11-05).</summary>
    [HarmonyLib.HarmonyPatch(typeof(InputManager), nameof(InputManager.GetPauseMenuTogglePressed))]
    static class NoPauseOnEsc { static void Postfix(ref bool __result) { if (__result && EatEscape()) __result = false; } }

    [HarmonyLib.HarmonyPatch(typeof(InputManager), nameof(InputManager.GetEscapePressed))]
    static class NoEscOnEsc { static void Postfix(ref bool __result) { if (__result && EatEscape()) __result = false; } }

    public void Register()
    {
        if (m_Registered) return;
        m_Registered = true;
        try { uConsole.RegisterCommand(m_Cmd, new Action(Toggle)); }
        catch (Exception ex) { DebugPanelsMod.Log.Error($"CHI {m_Cmd}: не зарегистрирована: {ex.Message}"); }
    }

    string SafeBuild(Func<string> f)
    {
        try { return f(); } catch (Exception ex) { return $"{m_Cmd}: ошибка {ex.Message}"; }
    }

    void Toggle()
    {
        m_On = !m_On;
        m_Next = 0;
        m_DrawLogged = false;
        if (!m_On) { Con.Log($"{m_Cmd}: выключено"); return; }
        foreach (var p in s_All) if (p != this) p.m_On = false;
        Con.Log($"{m_Cmd}: включено");
        // Консоль — тоже «панель»: открытая панель закрывает её (решение пользователя, 2026-11-05).
        Con.Close();
        DebugPanelsMod.Log.Msg($"DP {m_Cmd}:\n{SafeBuild(m_LogBuild)}");
    }

    /// <summary>Закрыть все панели (открывается консоль).</summary>
    public static void CloseAll() { foreach (var p in s_All) p.m_On = false; }

    /// <summary>Сцена сменилась: текст прошлой сцены держать нельзя — перестроить в ближайшем кадре (аудит 13.12).</summary>
    void Forget() { m_Text = ""; m_Next = 0; m_DrawLogged = false; m_DrawFailed = false; }

    public static void ForgetAll() { foreach (var p in s_All) p.Forget(); }

    void OnGUI()
    {
        if (!m_On) return;
        if (Time.unscaledTime >= m_Next) { m_Next = Time.unscaledTime + 1f; m_Text = SafeBuild(m_Build); }
        // Отладка пустых панелей (2026-11-05): ошибка отрисовки и первый кадр — в лог, по разу на открытие.
        try
        {
            if (!m_DrawLogged) { m_DrawLogged = true; DebugPanelsMod.Log.Msg($"DP рисую {m_Cmd}: экран {Screen.width}x{Screen.height}, символов {m_Text?.Length ?? -1}, начало «{(m_Text ?? "").Split('\n')[0]}»"); }
            m_Draw(m_Text);
        }
        catch (Exception ex) { if (!m_DrawFailed) { m_DrawFailed = true; DebugPanelsMod.Log.Error($"DP {m_Cmd}: отрисовка упала: {ex}"); } }
    }
}

/// <summary>Консоль игры может отсутствовать (нет мода, который её создаёт, или ещё не создана) — все обращения через проверку.</summary>
static class Con
{
    public static bool Exists => uConsole.m_Instance != null;
    /// <summary>Открыта своя консоль (GameConsole) или чужая (мод DeveloperConsole).</summary>
    public static bool IsOn => GameConsole.Open || (!GameConsole.Own && Exists && uConsole.IsOn());
    public static void Log(string s) { if (Exists) uConsole.Log(s); }

    /// <summary>Закрыть консоль (открылась панель).</summary>
    public static void Close()
    {
        if (GameConsole.Own) GameConsole.SetOpen(false);
        else if (Exists && uConsole.IsOn()) uConsole.TurnOff();
    }
}
