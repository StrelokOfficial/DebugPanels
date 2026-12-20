using System;
using HarmonyLib;
using Il2Cpp;

namespace DebugPanels;

/// <summary>
/// Пропуск стартовых экранов (своя замена моду SkipIntroRedux, решение пользователя 2026-11-08).
/// Панель загрузки не ждёт ввода, а интро главного меню не запускается: флаг ставится при загрузке мода
/// и перед включением меню. Одного флага в этой версии игры мало — нужен и патч Panel_Boot.Initialize.
/// </summary>
static class SkipIntro
{
    public static void Initialize()
    {
        try
        {
            MoviePlayer.m_HasIntroPlayedForMainMenu = true;
            DebugPanelsMod.Log.Msg("DP интро: флаг MoviePlayer.m_HasIntroPlayedForMainMenu = true");
        }
        catch (Exception ex) { DebugPanelsMod.Log.Warning("DP интро: " + ex.Message); }
    }

    /// <summary>Стартовая панель загрузки: не ждём ввода и сразу разрешаем сцену — интро не успевает начаться.</summary>
    [HarmonyPatch(typeof(Panel_Boot), nameof(Panel_Boot.Initialize))]
    static class BootInitialize
    {
        static bool s_Logged;

        static void Prefix(ref Panel_Boot __instance)
        {
            try
            {
                __instance.m_HoldLoadingUntilInputGiven = false;
                __instance.ReadyToActivateScene = true;
                if (!s_Logged) { s_Logged = true; DebugPanelsMod.Log.Msg("DP интро: загрузка без ожидания ввода"); }
            }
            catch (Exception ex) { DebugPanelsMod.WarnOnce("DP интро: загрузка: " + ex.Message); }
        }
    }

    /// <summary>Главное меню включается — игра уже считает интро проигранным (до этого флаг сбрасывается).</summary>
    [HarmonyPatch(typeof(Panel_MainMenu), nameof(Panel_MainMenu.Enable))]
    static class MainMenuEnable
    {
        static bool s_Logged;

        static void Prefix()
        {
            try { MoviePlayer.m_HasIntroPlayedForMainMenu = true; } catch (Exception ex) { DebugPanelsMod.WarnOnce("DP интро: флаг в меню: " + ex.Message); }
            if (!s_Logged) { s_Logged = true; DebugPanelsMod.Log.Msg("DP интро: меню включается, флаг стоит"); }
        }
    }
}

