using Il2Cpp;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(DebugPanels.DebugPanelsMod), "DebugPanels", "0.1.1", "STRELOK")]
[assembly: MelonGame("Hinterland", "TheLongDark")]

namespace DebugPanels;

/// <summary>Отладочные панели для The Long Dark (решение пользователя, 2026-11-05): отдельный мод, все новые панели — сюда.
/// F1 — консоль игры, F2 — лут на земле, F3 — контейнеры, F4 — прибой; команды консоли: debug_loot, debug_containers,
/// debug_beachcombing. Открыто что-то одно: консоль или одна панель. Ни от каких модов не зависит: в выпуске игры консоли нет —
/// мод создаёт свою (GameConsole); если стоит мод DeveloperConsole, консоль даёт он, а наш F1 молчит.</summary>
public sealed class DebugPanelsMod : MelonMod
{
    internal static MelonLogger.Instance Log;
    internal static bool OtherConsoleMod;
    float m_NextCheck;

    static readonly HashSet<string> s_Warned = new();

    /// <summary>Проглоченную ошибку — в лог, но одну и ту же строку только раз: иначе панель, обновляемая раз в секунду,
    /// забивает лог повторами. Список ограничен: за долгую сессию разные сообщения не должны копиться без предела.</summary>
    internal static void WarnOnce(string message)
    {
        if (s_Warned.Count >= 256) return;
        if (s_Warned.Add(message)) Log.Warning(message);
    }

    public override void OnInitializeMelon()
    {
        Log = LoggerInstance;
        // Панели создаём сразу: клавиши F2–F4 не зависят от консоли.
        _ = LootDebug.Panel; _ = ContainerDebug.Panel; _ = BeachDebug.Panel; _ = CommandsDebug.Panel;
        OtherConsoleMod = RegisteredMelons.Any(m => m.Info.Name == "DeveloperConsole");
        SkipIntro.Initialize(); // пропуск стартовых экранов: своя замена SkipIntroRedux
        Log.Msg("DebugPanels загружено: F1 — консоль, F2 — лут, F3 — контейнеры, F4 — прибой"
            + (OtherConsoleMod ? ". Стоит DeveloperConsole — консоль на F1 даёт он" : ""));
    }

    public override void OnUpdate()
    {
        try
        {
            if (!OtherConsoleMod && Input.GetKeyDown(KeyCode.F1) && GameConsole.Own)
            {
                bool open = !GameConsole.Open;
                if (open) DebugPanel.CloseAll();   // консоль — тоже «панель»: закрывает открытую
                GameConsole.SetOpen(open);
            }
            GameConsole.Update();     // ввод в открытую консоль
            DebugPanel.UpdateKeys();
            SelectList.UpdateAll();   // открытая панель управляет выбором
            InspectCondition.Update(); // осмотр: Ctrl/Shift меняют состояние вещи
        }
        catch (Exception ex) { WarnOnce("Панели: " + ex.Message); }
        // Порционные шаги — каждый в своём try: ошибка осмотра или панели не должна останавливать разбор add и очередь имён.
        try { ContainerDebug.Warm(2f); } catch (Exception ex) { WarnOnce("DP имена заготовок: " + ex.Message); }
        try { CommandsDebug.AddStep(); } catch (Exception ex) { WarnOnce("DP список add: " + ex.Message); }
        try { CommandsDebug.TravelTick(); } catch (Exception ex) { WarnOnce("DP travel: " + ex.Message); }
        // Раз в 2 с: нет консоли — создаём свою; есть — регистрируем команды панелей (повторно не регистрируются).
        if (Time.unscaledTime < m_NextCheck) return;
        m_NextCheck = Time.unscaledTime + 2f;
        try { if (!OtherConsoleMod) GameConsole.Ensure(); } catch (Exception ex) { Log.Warning("DP консоль: " + ex.Message); }
        if (!Con.Exists) return;
        LootDebug.Panel.Register();
        ContainerDebug.Panel.Register();
        BeachDebug.Panel.Register();
        CommandsDebug.Panel.Register();
    }

    public override void OnGUI()
    {
        DebugPanel.DrawAll();
        GameConsole.OnGUI();
        InspectCondition.OnGUI();
    }

    /// <summary>Сцена выгружается: снять блокировку ввода, если консоль осталась открытой.</summary>
    public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
    {
        try { GameConsole.ReleaseFocus(); } catch (Exception ex) { Log.Warning("DP сцена: " + ex.Message); }
    }

    /// <summary>Сцена загрузилась: выбросить всё, что держало ссылки на объекты прошлой сцены (аудит 13.12) —
    /// строки списков с телепортом, текст панелей, осматриваемую вещь и найденный HUD, снимок объектов сцены.</summary>
    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        try
        {
            SceneScan.Invalidate();
            SelectList.ResetAll();
            DebugPanel.ForgetAll();
            InspectCondition.Reset();
            CommandsDebug.ResetScene();
            // Строка для проверки «смен сцены без вчерашних данных»: по ней в логе видно, что сброс был.
            Log.Msg($"DP сцена: {sceneName} — данные прежней сцены сброшены");
        }
        catch (Exception ex) { Log.Warning("DP сцена: " + ex.Message); }
    }

    public override void OnApplicationQuit()
    {
        try { GameConsole.ReleaseFocus(); } catch (Exception ex) { Log?.Warning("DP выход: " + ex.Message); }
    }
}
