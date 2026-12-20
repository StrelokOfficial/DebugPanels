using Il2Cpp;
using UnityEngine;

namespace DebugPanels;

/// <summary>
/// Осмотр вещи (поднял с земли): левый Ctrl — состояние −1%, левый Shift — +1%; зажатая клавиша ускоряется.
/// Для проверки масок повреждений модели и куклы. Шейдер повреждений обновляется сразу, текущее состояние — надписью вверху.
/// </summary>
static class InspectCondition
{
    static float s_HeldSince, s_NextStep;
    static int s_Dir;
    static GearItem s_Gear;

    static GearItem Inspected()
    {
        var pm = GameManager.GetPlayerManagerComponent();
        return pm != null && pm.m_InspectModeActive ? pm.m_Gear : null;
    }

    /// <summary>Сцена сменилась: осматриваемая вещь и найденная панель HUD — объекты прежней сцены (аудит 13.12).</summary>
    public static void Reset()
    {
        s_Gear = null;
        s_Hud = null;
        s_Dir = 0;
        s_HeldSince = 0;
        s_NextStep = 0;
    }

    public static void Update()
    {
        s_Gear = Inspected();
        if (s_Gear == null) { s_Dir = 0; return; }
        int dir = Input.GetKey(KeyCode.LeftControl) ? -1 : Input.GetKey(KeyCode.LeftShift) ? 1 : 0;
        float now = Time.unscaledTime;
        if (dir == 0) { s_Dir = 0; return; }
        if (dir != s_Dir) { s_Dir = dir; s_HeldSince = now; Step(dir); s_NextStep = now + 0.35f; return; }
        if (now < s_NextStep) return;
        // Ускорение: шаг каждые 0,12 с, через 2 с удержания — каждые 0,02 с.
        float held = now - s_HeldSince - 0.35f;
        s_NextStep = now + Mathf.Max(0.02f, 0.12f / (1f + held * 2.5f));
        Step(dir);
    }

    static void Step(int dir)
    {
        var gi = s_Gear;
        float max = gi.GearItemData != null ? gi.GearItemData.m_MaxHP : 100f;
        if (max <= 0f) return;
        float pct = Mathf.Clamp(Mathf.Round(gi.CurrentHP / max * 100f) + dir, 0f, 100f);
        var before = NameOf(gi);
        // Состояние меняем прямой записью HP: SetNormalizedHP у части вещей не срабатывает.
        gi.CurrentHP = pct / 100f * max;
        // Игра ставит защёлку «Разрушено» (m_WornOut) при нуле и сама её не снимает.
        // Подняли состояние из нуля — снимаем метку, чтобы вещь снова можно было надеть и починить.
        if (pct > 0f && gi.m_WornOut)
        {
            gi.m_WornOut = false;
            MelonLoader.MelonLogger.Msg($"[DebugPanels] метка «Разрушено» снята: {gi.name} ({pct}%)");
        }
        gi.m_LastUpdateDamageShaderCondition = -1f; // иначе шейдер ждёт изменения на 5%
        gi.UpdateDamageShader();
        SyncInspectMesh(gi);
        UpdateHudLabel(gi);
        UpdateNameLabel(gi, before);
    }

    /// <summary>Название предмета вместе со словом состояния.</summary>
    static string NameOf(GearItem gi)
    {
        try { return gi == null ? null : gi.DisplayNameWithCondition; } catch { return null; }
    }

    static Transform InspectRoot()
    {
        if (s_Hud == null) s_Hud = UnityEngine.Object.FindObjectOfType<Panel_HUD>();
        if (s_Hud == null) return null;
        return s_Hud.m_InspectMode_StandardElementsParent != null ? s_Hud.m_InspectMode_StandardElementsParent.transform : s_Hud.transform;
    }

    /// <summary>Название в окне осмотра игра пишет один раз при входе — подменяем, когда состояние изменилось.</summary>
    static void UpdateNameLabel(GearItem gi, string before)
    {
        var after = NameOf(gi);
        if (string.IsNullOrEmpty(after)) return;
        var root = InspectRoot();
        if (root == null) return;
        foreach (var label in root.GetComponentsInChildren<UILabel>(false))
        {
            var text = label.text;
            if (string.IsNullOrEmpty(text)) continue;
            // Надпись осмотра — «Label_InspectMode_Title» и она капсом; её и правим.
            var isTitle = label.transform.name == "Label_InspectMode_Title";
            var same = !string.IsNullOrEmpty(before) && text.Trim().Equals(before.Trim(), System.StringComparison.OrdinalIgnoreCase);
            if (!isTitle && !same) continue;
            var upper = text == text.ToUpperInvariant();
            label.text = upper ? after.ToUpperInvariant() : after;
        }
    }

    static Panel_HUD s_Hud;

    /// <summary>Процент состояния в окне осмотра игра пишет один раз при входе в осмотр — подменяем число и цвет в надписи.</summary>
    static void UpdateHudLabel(GearItem gi)
    {
        var root = InspectRoot();
        if (root == null) return;
        // m_Label_Condition — не надпись осмотра (проверено в игре): ищем видимую надпись с «N%» в элементах осмотра.
        var pct = gi.GetRoundedCondition() + "%";
        UnityEngine.Color color;
        try { color = gi.GetColorBasedOnCondition(); } catch { color = UnityEngine.Color.white; }
        foreach (var label in root.GetComponentsInChildren<UILabel>(false))
        {
            var text = label.text;
            if (string.IsNullOrEmpty(text) || !System.Text.RegularExpressions.Regex.IsMatch(text, @"\d+\s*%")) continue;
            label.text = System.Text.RegularExpressions.Regex.Replace(text, @"\d+\s*%", pct);
            label.color = color;
            // Значок состояния — родительский спрайт ico_inv_ItemCondition (за ним чёрная тень, её не трогаем).
            var icon = label.transform.parent != null ? label.transform.parent.GetComponent<UISprite>() : null;
            if (icon != null && icon.spriteName == "ico_inv_ItemCondition") icon.color = color;
        }
    }

    /// <summary>
    /// Игра обновляет повреждения только у m_MeshRenderers (модель «на земле»); модель осмотра (Inspect.m_InspectModeMesh)
    /// остаётся со старым видом. Переносим числовые свойства шейдера (степень повреждения), текстуры не трогаем.
    /// </summary>
    static void SyncInspectMesh(GearItem gi)
    {
        var list = gi.m_MeshRenderers;
        if (list == null || list.Length == 0 || list[0] == null) return;
        var src = list[0].sharedMaterial;
        if (src == null) return;
        var block = new MaterialPropertyBlock();
        list[0].GetPropertyBlock(block);
        foreach (var r in gi.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || list.Contains(r)) continue;
            r.SetPropertyBlock(block);
            var dst = r.sharedMaterial;
            if (dst == null || dst == src || dst.shader != src.shader) continue;
            var sh = src.shader;
            for (int i = 0; i < sh.GetPropertyCount(); i++)
            {
                var t = sh.GetPropertyType(i);
                if (t == UnityEngine.Rendering.ShaderPropertyType.Float || t == UnityEngine.Rendering.ShaderPropertyType.Range)
                {
                    var id = sh.GetPropertyNameId(i);
                    dst.SetFloat(id, src.GetFloat(id));
                }
            }
        }
    }

    static GUIStyle s_Style;

    public static void OnGUI()
    {
        if (s_Gear == null) return;
        // Рисуем только на Repaint: IMGUI зовёт OnGUI на каждое событие ввода, а картинка нужна раз за кадр.
        if (Event.current != null && Event.current.type != EventType.Repaint) return;
        // Стиль — один раз: раньше новый GUIStyle создавался на каждый кадр открытого осмотра.
        if (s_Style == null)
        {
            s_Style = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.UpperCenter };
            s_Style.normal.textColor = Color.yellow;
        }
        GUI.Label(new Rect(0, 20, Screen.width, 40), $"Состояние {Mathf.Round(s_Gear.GetNormalizedCondition() * 100f)}%   (Ctrl −1%, Shift +1%)", s_Style);
    }
}
