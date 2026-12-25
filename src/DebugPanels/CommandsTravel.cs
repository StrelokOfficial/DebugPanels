using Il2Cpp;
using UnityEngine;

namespace DebugPanels;

/// <summary>travel — переход в другую локацию текущего забега штатным путём игры, а не сырой загрузкой сцены, как у
/// game-команды scene. Наружные локации: на время перехода подменяются поля одного штатного выхода LoadScene, его Activate
/// сохраняет текущую сцену и грузит целевую с её сохранённым состоянием. Подсцены (дома, пещеры): если мы не в их регионе,
/// сначала штатно переходим в регион-родитель, затем находим в нём настоящий LoadScene-вход в подсцену и вызываем его
/// Activate как есть — его GUID и exit point дают правильный ключ сохранения экземпляра, SceneSet и точку спавна.</summary>
static partial class CommandsDebug
{
    static bool s_Traveling;
    static string s_TravelTarget;
    static List<(string, string)> s_TravelTargets;
    static List<(string, string)> s_TravelSubTargets;
    static string s_PendingInterior, s_PendingParent;
    static float s_PendingReadyAt;        // когда регион-родитель стал активной сценой; ждём готовность игры не дольше InteriorReadyTimeout
    /// <summary>Регион-родитель для подсцен, которым InterfaceManager.GetRegionForScene его не даёт (или даёт не тот):
    /// по LoadScene-входам из бандлов игры (2026-12-25): Dam — LakeRegion (DamInteriorEnterPoint) и DamTransitionZone;
    /// SafeHouseA — LakeRegion (CabinEnterPoint) и MainMenu; BlackrockPrisonSurvivalZone — BlackrockRegion
    /// (BlackrockPrisonEnterPoint1), BlackrockInteriorASurvival, BlackrockSteamTunnelsASurvival. Берём основной наружный регион.</summary>
    static readonly Dictionary<string, string> s_TravelParentOverride = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Dam"] = "LakeRegion",
        ["SafeHouseA"] = "LakeRegion",
        ["BlackrockPrisonSurvivalZone"] = "BlackrockRegion",
    };
    const float TravelTimeout = 8f;       // сторож старта: Activate сказал «начат», а смена сцены (Empty/цель) не пришла за 8 с
    const float InteriorReadyTimeout = 6f; // авто-вход в подсцену: как только AllowedToSave и вход готовы — входим; не готово за 6 с → отмена
    static float s_TravelDeadline;        // Time.unscaledTime сторожа старта; 0 — не следим

    /// <summary>Наружные локации для travel: регионы (…Region), переходные зоны и участки пути — как группа «Регионы» в scene.</summary>
    internal static List<(string, string)> TravelTargets()
    {
        if (s_TravelTargets != null) return s_TravelTargets;
        var list = new List<(string, string)>();
        foreach (var (scene, _) in SceneTargets())
        {
            if (!IsRegionScene(scene) || scene == "RandomRegion" || scene == "FutureRegion") continue;
            list.Add((scene, SceneRu(scene) ?? scene));
        }
        list.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.Item2, b.Item2));
        return s_TravelTargets = list;
    }

    /// <summary>Подсцены для travel — те же, что в «Подсцены» списка scene (всё, что не регион/зона/участок), без MainMenu.</summary>
    internal static List<(string, string)> TravelSubTargets()
    {
        if (s_TravelSubTargets != null) return s_TravelSubTargets;
        var list = new List<(string, string)>();
        foreach (var (scene, _) in SceneTargets())
        {
            if (scene == "MainMenu" || IsRegionScene(scene)) continue;
            list.Add((scene, SceneRu(scene) ?? scene));
        }
        list.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.Item2, b.Item2));
        return s_TravelSubTargets = list;
    }

    /// <summary>Поля выхода, которые меняем на время перехода наружной локации; если игра отказала — возвращаем их назад.</summary>
    struct TravelCarrierState
    {
        string SceneToLoad, ExitPointName, LocationLocId;
        bool CanBeInstanced, Active, DisableInChallenge;

        public static TravelCarrierState Of(LoadScene c) => new()
        {
            SceneToLoad = c.m_SceneToLoad, ExitPointName = c.m_ExitPointName, LocationLocId = c.m_SceneLocationLocIDToShow,
            CanBeInstanced = c.m_SceneCanBeInstanced, Active = c.m_Active, DisableInChallenge = c.m_DisableInChallengeMode,
        };

        public void Restore(LoadScene c)
        {
            c.m_SceneToLoad = SceneToLoad; c.m_ExitPointName = ExitPointName; c.m_SceneLocationLocIDToShow = LocationLocId;
            c.m_SceneCanBeInstanced = CanBeInstanced; c.m_Active = Active; c.m_DisableInChallengeMode = DisableInChallenge;
        }
    }

    /// <summary>Обычный выход текущей сцены для запуска перехода: без анимации и предпочтительно не инстанс-сцена.</summary>
    static LoadScene PickTravelCarrier()
    {
        LoadScene fallback = null;
        foreach (var c in UnityEngine.Object.FindObjectsOfType<LoadScene>())
        {
            if (c == null || c.m_FadeOutStarted) continue;
            fallback ??= c;
            if (c.m_AnimatedInteraction == null && !c.m_SceneCanBeInstanced) return c;
        }
        return fallback ?? (UnityEngine.Object.FindObjectsOfType<LoadScene>().FirstOrDefault(c => c != null && !c.m_FadeOutStarted));
    }

    internal static string Travel(string[] args)
    {
        try { return TravelRun(args); }
        catch (Exception ex)
        {
            s_Traveling = false;
            s_PendingInterior = null;
            s_PendingParent = null;
            s_PendingReadyAt = 0f;
            s_TravelDeadline = 0f;
            DebugPanelsMod.Log.Warning("DP travel: " + ex);
            return "travel: ошибка — " + ex.Message;
        }
    }

    static string FindTravelTarget(List<(string, string)> list, string arg)
    {
        foreach (var (name, _) in list)
            if (string.Equals(name, arg, StringComparison.OrdinalIgnoreCase)) return name;
        return null;
    }

    static string TravelRun(string[] args)
    {
        if (args == null || args.Length == 0)
            return "travel: укажи локацию — travel LakeRegion или travel CampOffice (список: F5 → Перемещение и карта → travel)";
        if (args.Length > 1) return "travel: нужно одно имя локации, например travel LakeRegion или travel CampOffice";
        var active = GameManager.m_ActiveScene;
        if (string.IsNullOrEmpty(active) || active == "MainMenu" || active == "Empty")
            return "travel: команда работает только в текущем забеге";
        string target = FindTravelTarget(TravelTargets(), args[0]);
        bool outdoor = target != null;
        if (!outdoor) target = FindTravelTarget(TravelSubTargets(), args[0]);
        if (target == null) return $"travel: локация «{args[0]}» не найдена (список: F5 → Перемещение и карта → travel)";
        if (string.Equals(target, active, StringComparison.OrdinalIgnoreCase)) return $"travel: ты уже в {target}";
        if (s_Traveling || s_PendingInterior != null) return $"travel: переход уже идёт в {s_PendingInterior ?? s_TravelTarget}";
        return outdoor ? TravelOutdoor(target, active) : TravelInterior(target, active);
    }

    /// <summary>Наружная локация: штатный выход-носитель, сохранение текущей сцены и загрузка целевой (как в прошлой версии).</summary>
    static string TravelOutdoor(string target, string active)
    {
        var td = GameManager.m_SceneTransitionData;
        if (td == null) return "travel: игра ещё не в забеге (нет данных перехода)";
        if (string.IsNullOrEmpty(td.m_SceneSaveFilenameCurrent))
            return "travel: игра не дала ключ сохранения текущей сцены — переход отменён";
        if (GameManager.m_BlockSceneTransition)
            return "travel: переход заблокирован игрой" + (string.IsNullOrEmpty(GameManager.m_BlockedTransitionLocID) ? "" : $" ({GameManager.m_BlockedTransitionLocID})");
        var c = PickTravelCarrier();
        if (c == null) return "travel: в текущей сцене нет штатного выхода, из которого можно начать переход";
        var old = TravelCarrierState.Of(c);
        try
        {
            c.m_SceneToLoad = target;
            c.m_ExitPointName = null;              // пусто — игра берёт стартовый спавн региона
            c.m_SceneCanBeInstanced = false;       // ключ сохранения региона — его имя сцены
            c.m_SceneLocationLocIDToShow = null;   // не показывать метку чужого выхода
            c.m_DisableInChallengeMode = false;
            c.m_Active = true;
            c.Activate(false);                     // штатный фейд → PerformSceneLoad → сохранение текущей сцены → загрузка
            if (c.m_FadeOutStarted)
            {
                s_Traveling = true;
                s_TravelTarget = target;
                s_TravelDeadline = Time.unscaledTime + TravelTimeout;
                DebugPanelsMod.Log.Msg($"DP travel: {active} -> {target}; ключ сохраняемой сцены «{td.m_SceneSaveFilenameCurrent}»");
                return $"Переход в {SceneRu(target) ?? target} ({target}) начат штатным путём: текущий регион сохраняется, грузится целевая сцена. Жди загрузку.";
            }
        }
        catch (Exception ex) { DebugPanelsMod.Log.Warning("DP travel: Activate: " + ex); }
        DebugPanelsMod.Log.Warning($"DP travel: Activate не начат — {active} -> {target}; FadeOutStarted={c.m_FadeOutStarted}; AllowedToSave={GameManager.AllowedToSave((SaveState)0)}");
        old.Restore(c);
        return "travel: игра сейчас не начала переход (занята другим переходом/сохранением) — подожди пару секунд и повтори";
    }

    /// <summary>Подсцена: прямой вход, если уже в регионе-родителе, иначе двухшаговый переход — сначала в родителя.</summary>
    static string TravelInterior(string interior, string active)
    {
        string parent = s_TravelParentOverride.TryGetValue(interior, out var knownParent) ? knownParent : RegionOf(interior);
        if (string.IsNullOrEmpty(parent))
            return $"travel: для подсцены {interior} игра не указала регион — переход не поддерживается";
        if (string.Equals(active, parent, StringComparison.OrdinalIgnoreCase))
        {
            var entrance = FindInteriorEntrance(interior);
            if (entrance == null)
                return $"travel: в регионе {parent} не найден вход в подсцену {interior}";
            return EnterInterior(entrance, parent, interior);
        }
        s_PendingInterior = interior;
        s_PendingParent = parent;
        s_PendingReadyAt = 0f;
        string res = TravelOutdoor(parent, active);
        if (!s_Traveling) { s_PendingInterior = null; s_PendingParent = null; return res; }
        DebugPanelsMod.Log.Msg($"DP travel: {interior} — сначала в {parent}, затем вход в подсцену");
        return res.TrimEnd('.') + $". Затем вход в подсцену {SceneRu(interior) ?? interior}.";
    }

    /// <summary>Настоящий LoadScene-вход в подсцену в текущем регионе: m_SceneToLoad = её сцена, Start прошёл (есть GUID).
    /// Сначала выбираем обычный вход без AnimatedInteraction: анимированный вход в обход анимации упирается в
    /// AnimatedInteraction.InProgress и AllowedToSave = false (так завис WhalingShipA, 2026-12-25).</summary>
    static LoadScene FindInteriorEntrance(string interior)
    {
        LoadScene plain = null, animated = null;
        var found = new List<string>();
        foreach (var c in UnityEngine.Object.FindObjectsOfType<LoadScene>())
        {
            if (c == null || !c.m_StartHasBeenCalled || c.m_FadeOutStarted) continue;
            if (!string.Equals(c.m_SceneToLoad, interior, StringComparison.OrdinalIgnoreCase)) continue;
            if (string.IsNullOrEmpty(c.m_GUID)) continue;
            bool anim = c.m_AnimatedInteraction != null;
            found.Add($"{c.m_GUID[..8]} anim={anim} inst={c.m_SceneCanBeInstanced} active={c.m_Active} exit={c.m_ExitPointName}");
            if (anim) animated ??= c; else plain ??= c;
        }
        if (found.Count > 0)
            DebugPanelsMod.Log.Msg($"DP travel: вход в {interior} — кандидатов {found.Count}: {string.Join("; ", found)}");
        return plain ?? animated;
    }

    /// <summary>Войти в подсцену штатным входом региона: его GUID, exit point и SceneSet делают ключ сохранения и спавн.</summary>
    static string EnterInterior(LoadScene entrance, string parent, string interior)
    {
        // Как у LoadLevelWhenFadeOutComplete: при запрете сохранения игра может поставить вход в ожидание и зависнуть.
        if (!GameManager.AllowedToSave((SaveState)0))
            return $"travel: игра сейчас не разрешает сохранение — вход в подсцену {interior} отменён, попробуй после загрузки";
        bool wasActive = entrance.m_Active;
        try
        {
            entrance.m_Active = true;
            entrance.Activate(false);
            if (entrance.m_FadeOutStarted)
            {
                s_Traveling = true;
                s_TravelTarget = interior;
                s_TravelDeadline = Time.unscaledTime + TravelTimeout;
                s_PendingInterior = null;
                s_PendingParent = null;
                DebugPanelsMod.Log.Msg($"DP travel: {parent} -> {interior} (вход в подсцену, GUID входа {entrance.m_GUID})");
                return $"Переход в подсцену {SceneRu(interior) ?? interior} ({interior}) начат штатным входом из {SceneRu(parent) ?? parent}. Жди загрузку.";
            }
        }
        catch (Exception ex) { DebugPanelsMod.Log.Warning("DP travel: Activate подсцены: " + ex); }
        entrance.m_Active = wasActive;
        return $"travel: игра не начала вход в подсцену {interior} — попробуй ещё раз";
    }

    /// <summary>Сторож старта сработал: снять переходное состояние и сказать, что переход не начался.</summary>
    static void TravelTimeoutAbort()
    {
        string what = s_PendingInterior ?? s_TravelTarget ?? "локацию";
        s_Traveling = false;
        s_TravelTarget = null;
        s_PendingInterior = null;
        s_PendingParent = null;
        s_PendingReadyAt = 0f;
        s_TravelDeadline = 0f;
        DebugPanelsMod.Log.Warning($"DP travel: таймаут перехода в {what} ({TravelTimeout:0} с) — сцена не сменилась, команда разблокирована");
        Con.Log($"travel: таймаут перехода в {what} — сцена не сменилась, попробуй ещё раз");
    }

    /// <summary>Сторож старта (8 с: Activate сказал «начат», а сцена не сменилась) и автоматический второй шаг в подсцену.
    /// Как только регион-родитель загружен, сами ждём готовности игры (AllowedToSave + вход в подсцену) и входим без
    /// повторного нажатия; не готово за InteriorReadyTimeout (6 с) — отмена с сообщением, чтобы не висеть вечно.</summary>
    internal static void TravelTick()
    {
        bool parentActive = s_PendingInterior != null && !s_Traveling &&
            string.Equals(GameManager.m_ActiveScene, s_PendingParent, StringComparison.OrdinalIgnoreCase);
        if (parentActive) s_TravelDeadline = 0f;   // первый переход завершён; дальше — ожидание готовности, а не сторож старта
        if (s_TravelDeadline > 0f && Time.unscaledTime > s_TravelDeadline) { TravelTimeoutAbort(); return; }
        if (s_PendingInterior == null || s_Traveling) return;
        try
        {
            if (!parentActive) return;
            string interior = s_PendingInterior, parent = s_PendingParent;
            if (s_PendingReadyAt <= 0f)
            {
                s_PendingReadyAt = Time.unscaledTime;
                DebugPanelsMod.Log.Msg($"DP travel: {parent} загружен — ждём готовности игры для входа в {interior}");
            }
            bool ready = GameManager.AllowedToSave((SaveState)0);
            var entrance = ready ? FindInteriorEntrance(interior) : null;
            if (entrance == null)
            {
                if (Time.unscaledTime - s_PendingReadyAt > InteriorReadyTimeout)
                {
                    s_PendingInterior = null;
                    s_PendingParent = null;
                    s_PendingReadyAt = 0f;
                    s_TravelDeadline = 0f;
                    DebugPanelsMod.Log.Warning($"DP travel: {interior} — за {InteriorReadyTimeout:0} с в {parent} игра не разрешила сохранение или не найден вход; отменено");
                    Con.Log($"travel: {SceneRu(interior) ?? interior} не открылась — игра не была готова ({InteriorReadyTimeout:0} с), попробуй ещё раз");
                }
                return;
            }
            s_PendingInterior = null;
            s_PendingParent = null;
            s_PendingReadyAt = 0f;
            s_TravelDeadline = 0f;
            string res = EnterInterior(entrance, parent, interior);
            if (!s_Traveling)
            {
                DebugPanelsMod.Log.Warning("DP travel: " + res);
                Con.Log(res);
            }
        }
        catch (Exception ex)
        {
            s_PendingInterior = null;
            s_PendingParent = null;
            s_PendingReadyAt = 0f;
            s_TravelDeadline = 0f;
            DebugPanelsMod.Log.Warning("DP travel: ожидание входа в подсцену: " + ex);
        }
    }
}
