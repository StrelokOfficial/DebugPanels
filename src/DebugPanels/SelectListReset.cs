using System.Collections.Generic;

namespace DebugPanels;

sealed partial class SelectList
{
    /// <summary>Не сбрасывать выбор при смене сцены (F5: после выбора локации travel/scene курсор остаётся на ней).</summary>
    public bool KeepSelectionOnScene;

    /// <summary>Сцена сменилась: строки держат замыкания на убитые объекты (телепорт), выбор — на их Id (аудит 13.12).
    /// Раскрытые списки (m_Open) не трогаем: это ключи строк, а не объекты сцены, — панель остаётся в том же виде.
    /// Списки с KeepSelectionOnScene (F5) сохраняют выбор: строки там строятся из имён и команд, Id живёт между сценами;
    /// после travel/scene курсор остаётся на выбранной локации, а не прыгает в начало (просьба STRELOK, 2026-12-25).</summary>
    public static void ResetAll()
    {
        foreach (var l in s_All)
        {
            bool keep = l.KeepSelectionOnScene;
            string selId = keep ? l.m_SelId : null;
            int selIdx = l.m_SelIndex;
            l.m_Rows = new List<ListRow>();
            l.m_Header = "";
            l.m_SelId = selId;
            l.m_ShownSel = null;
            l.m_SelIndex = keep ? selIdx : 0;
            l.m_RenderOnly = false;
            l.m_HoldStart = 0;
            l.m_HoldNext = 0;
        }
    }
}
