using Il2Cpp;
using UnityEngine;

namespace DebugPanels;

/// <summary>Панель команд консоли (F5, команда debug_commands; решение пользователя, 2026-11-05): все команды игры
/// в раскрывающихся группах по алфавиту. Enter на группе — раскрыть/свернуть; на команде — выполнить сразу, в фоне
/// (в консоли — «> команда» и ответ, ответ ещё и под строкой). Параметры — стрелками ← →.</summary>
static partial class CommandsDebug
{
    /// <summary>Выбор на F5 переживает смену сцены: после travel/scene курсор остаётся на выбранной локации (просьба STRELOK, 2026-12-25).</summary>
    internal static readonly SelectList List = new("debug_commands", KeyCode.F5, Source, enterHint: "раскрыть/свернуть группу, на команде — выполнить")
    {
        KeepSelectionOnScene = true,
    };
    internal static DebugPanel Panel => List.Panel;

    /// <summary>Группы по порядку проверки: первая подходящая. Шаблон «x*» — начало имени, иначе имя целиком. Не подошло — «Прочее».</summary>
    static readonly (string group, string[] patterns)[] s_Rules =
    {
        ("Торговец", new[] { "trader_*" }),
        ("Отладка", new[] { "debug_*", "ai_*", "almanac_debug", "misery_debug", "traincar_debug", "traincar_steamtrain_debug", "container_test",
            "exception_test", "crow_flyover_test", "ai_feeding_test", "collect_materialsets_stats", "dump_*", "knowledge_dump", "printlookat",
            "json_net_serialization", "stagger_nodecanvasupdate", "character_splitstep_optimization", "outdoorsceneroot_cache", "force_gc*" }),
        ("Болезни", new[] { "afflictions*", "blood_loss*", "brokenbody*", "brokenrib*", "burns*", "cabinfever*", "chemhazard_*", "diminished_state*",
            "dysentery*", "food_poison*", "frostbite*", "hypothermia*", "infection*", "insomnia*", "parasites*", "poorcirculation*",
            "severe_lacerations*", "sourstomach*", "sprain_*", "suffocating", "unsettledsleep*", "weakconstitution*", "weakjoints*",
            "scurvy_enable", "nutrient_vitaminc", "suppress_frostbite", "suppress_hypothermia", "force_no_random_sprain", "force_no_sprainwrist" }),
        ("Навыки и подвиги", new[] { "skill_*", "feat_*", "badges*", "achievement_*", "challenge_*", "knowledge_*", "episode_*", "reset_steam_achievements" }),
        ("Звери", new[] { "spawn_aurora*", "spawn_bear*", "spawn_cougar", "spawn_doe", "spawn_grey_wolf*", "spawn_moose", "spawn_ptarmigan",
            "spawn_rabbit", "spawn_stag", "spawn_wolf*", "kill_all_animals", "disable_ai", "disable_invalid_ai", "enable_ai_frustum_culling",
            "force_howl", "bear_hunt_redux", "bearhuntredux_*", "carrion_stagger", "makestrugglepartnerflee" }),
        ("Предметы", new[] { "add", "add_*", "gear_*", "drop_*", "stow_item", "use_best_gearitem", "unequip_immediate", "force_gear_weight",
            "reset_forced_gear_weight", "set_object_*", "clear_junk", "breakdown_all", "bow", "rifle", "revolver", "shotgun", "flaregun",
            "bearspear", "lamp_infinite", "blueprint_*", "recipe_*", "toughclothes", "force_jam", "force_no_jam", "respirator_canister_expire",
            "spawn_travois", "force_fire_starting_success", "buffs_*", "well_fed" }),
        ("Погода и время", new[] { "*weather*", "set_wind*", "lock_wind", "aurora", "force_aurora*", "set_aurora_*", "enable_aurorafields",
            "set_time", "pass_time", "set_elapsed_hours", "set_hours_played", "timeaccelarate", "timescale", "lock_temperature", "set_min_airtemp",
            "suppress_blizzards", "beachcombing_force_blizzard", "fog_scale", "toxicfog_*", "force_electrostatic_fog", "inhibit_toxicfog_stunned",
            "timeofday_display", "show_tod_slider", "validate_time", "show_unknown_timeofday", "decayscale", "snowpatch", "show_temperature",
            "show_running_temp_bonus" }),
        ("Перемещение и карта", new[] { "teleport", "warp", "travel", "scene", "scene_*", "jump_to_*", "rejump", "create_jump", "set_jump_creation",
            "unlock_region", "lock_region", "map_*", "mapmarker_*", "set_spawn", "list_unexplored_interiors", "survey*", "show_coords",
            "show_location_reveal", "*faithful_cartographer", "debug_position" }),
        ("Персонаж", new[] { "set_cold", "set_condition", "set_fatigue", "set_hunger", "set_thirst", "get_*", "god", "invulnerable", "neverdie",
            "cheat_death*", "fatigue_locked", "unlimited_sprint", "force_crouch", "force_limp*", "force_walk", "force_mobility_reduction",
            "player_stunned", "lock_player", "fly", "ghost", "enableghost", "life_after_death", "pulse_*", "effort_tap*", "damage_multiplier",
            "xpmode*", "force_sleep_length", "clear_force_sleep_length", "snowshelter", "infection_risk*", "insomnia_risk", "parasites_risk*",
            "fphands*", "show_calories", "show_days_survived", "voice_female", "voice_male" }),
        ("Задания и сюжет", new[] { "mission_*", "is_mission_active", "story", "hunted2_endgame", "dialogue_*", "skip_next_conversation", "npc_*",
            "phone_*", "invisibleentity_*", "set_nowhere_to_hide*", "random_voice", "play_voice", "repair_transmitters", "traincar_*" }),
        ("Игра и сохранения", new[] { "save", "autosave", "sandbox", "enable_saveload", "misery_force_stage", "lang", "close_ui", "popup", "safezone",
            "trialmode", "dlc_*", "loadfadeout", "loadpriority", "use_legacyloading", "skip_fade_on_load", "input_*", "enable_customizing",
            "toggle_customizing" }),
        ("Экран и интерфейс", new[] { "show_*", "ui_*", "set_hud_display_mode", "hide_testbuild_watermark", "menublur", "set_blur_level",
            "fade_*", "cinematic_*", "set_image_filter", "list_photos" }),
        ("Графика и звук", new[] { "camera", "capture*", "lock_camera", "restore_view", "save_view", "shake_camera", "ultimatecamera_*",
            "chroma_key_mode", "graphics_version", "*rendering*", "enable_*", "disable_*", "*shadows*", "shadow_cascades", "lod_bias", "farclip",
            "vsync", "framerate_cap", "record_fps", "texture_*", "texel_density", "terrain_*", "shader_toggle", "fancy", "dynamic_resolution_*",
            "set_quality", "lighting_preview", "atlas_sd", "postprocess_*", "physics_autosync", "set_fixeddeltatime", "set_slowdown_hold",
            "set_cinematicproperty", "play_*", "audio*", "show_audiobuckets", "skip_delay_spawn_audio", "rumble", "mj", "radialspawn_*",
            "stop_timeline_on" }),
    };

    static readonly Dictionary<string, string> s_GroupOf = new();

    static bool Match(string name, string p)
    {
        bool head = p.StartsWith("*"), tail = p.EndsWith("*");
        var core = p.Trim('*');
        if (head && tail) return name.Contains(core);
        if (tail) return name.StartsWith(core, StringComparison.Ordinal);
        if (head) return name.EndsWith(core, StringComparison.Ordinal);
        return name == p;
    }

    static string GroupOf(string name)
    {
        if (s_GroupOf.TryGetValue(name, out var g)) return g;
        g = "Прочее";
        foreach (var (group, patterns) in s_Rules)
            if (patterns.Any(p => Match(name, p))) { g = group; break; }
        return s_GroupOf[name] = g;
    }

    static string Help(string name)
    {
        try { return uConsole.m_CommandsHelp != null && uConsole.m_CommandsHelp.ContainsKey(name) ? uConsole.m_CommandsHelp[name]?.Trim() : null; }
        catch { return null; }
    }

    // ===== Параметры команд стрелками ← → (решение пользователя, 2026-11-05). Форматы проверяются в игре: справки у команд нет. =====

    /// <summary>Параметр команды: текущее значение, шаг стрелкой, что подставить в команду.</summary>
    sealed class Param
    {
        public Func<string> Shown;     // как показать в строке
        public Func<string> Arg;       // что дописать к команде
        public Action<int, bool> Step; // ← → (с Shift)
        public string What;            // что меняют стрелки (подсказка)
    }

    static readonly Dictionary<string, Param> s_Params = new();
    static readonly Dictionary<string, string> s_Result = new();

    static Param ParamOf(string name)
    {
        if (s_Params.TryGetValue(name, out var p)) return p;
        p = name switch
        {
            "set_time" => Range(0, 23, 12, 1, v => $"{v}:00", "час"),
            "trader_trust" => Range(-100, 500, 50, 50, v => $"{v}", "доверие (Shift — по 1)"),
            "pass_time" => Range(1, 48, 1, 1, v => $"{v} ч", "часы"),
            "set_condition" or "set_hunger" or "set_thirst" or "set_fatigue" or "set_cold" => Range(0, 100, 100, 5, v => $"{v}%", "проценты (Shift — по 1)"),
            _ when name.StartsWith("skill_") && name.EndsWith("_level") => Range(1, 5, 5, 1, v => $"ур. {v}", "уровень"),
            _ => null,
        };
        return s_Params[name] = p;
    }

    /// <summary>Число от min до max; Shift — шаг 1 вместо обычного.</summary>
    static Param Range(int min, int max, int def, int step, Func<int, string> fmt, string what)
    {
        int v = def;
        return new Param { Shown = () => fmt(v), Arg = () => v.ToString(), What = what,
            Step = (d, shift) => v = Mathf.Clamp(v + d * (shift ? 1 : step), min, max) };
    }

    /// <summary>Выбор из списка (по кругу); список строится при первом показе.</summary>
    static Param Pick(Func<List<(string arg, string shown)>> load, string what)
    {
        List<(string arg, string shown)> list = null;
        int i = 0;
        List<(string arg, string shown)> L() => list ??= load();
        return new Param { What = what,
            Shown = () => L().Count == 0 ? "нет вариантов" : $"{L()[i].shown}  ({i + 1}/{L().Count})",
            Arg = () => L().Count == 0 ? "" : L()[i].arg,
            Step = (d, shift) => { if (L().Count > 0) i = ((i + d * (shift ? 10 : 1)) % L().Count + L().Count) % L().Count; } };
    }

    static List<(string, string)> EnumNames(Type t) =>
        Enum.GetNames(t).Where(n => !n.Contains("Undefined") && n != "Count" && n != "None" && !n.StartsWith("Num")).Select(n => (n, n)).ToList();
}
