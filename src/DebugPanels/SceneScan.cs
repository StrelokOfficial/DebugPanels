using Il2Cpp;
using UnityEngine;

namespace DebugPanels;

/// <summary>Объекты сцены — одним снимком на кадр. За одну перестройку панель спрашивает их дважды (строки и лог панели),
/// а каждый FindObjectsOfType по большой локации — обход всей сцены (аудит 13.12). Снимок живёт кадр, а не сцену:
/// мелочь прибоя и новый лут появляются по ходу игры, и кэш на всю сцену сделал бы панели слепыми к ним.
/// Смена сцены — SceneScan.Invalidate: в снимке остались бы убитые объекты.</summary>
static class SceneScan
{
    static int s_Frame = -1;
    static Container[] s_Containers;
    static GearItem[] s_GearItems;

    public static Container[] Containers() { Tick(); return s_Containers ??= UnityEngine.Object.FindObjectsOfType<Container>(); }
    public static GearItem[] GearItems() { Tick(); return s_GearItems ??= UnityEngine.Object.FindObjectsOfType<GearItem>(); }

    static void Tick()
    {
        if (s_Frame == Time.frameCount) return;
        s_Frame = Time.frameCount;
        s_Containers = null;
        s_GearItems = null;
    }

    /// <summary>Сцена сменилась: прошлый снимок — ссылки на убитые объекты.</summary>
    public static void Invalidate()
    {
        s_Frame = -1;
        s_Containers = null;
        s_GearItems = null;
    }
}
