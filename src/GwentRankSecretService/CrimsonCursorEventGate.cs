using CrimsonUI;
using HarmonyLib;

namespace GwentRankSecretService;

/// <summary>
/// Full-screen modal gate for our own panel. Gwent does not use Unity's
/// EventSystem, so a UGUI raycast blocker cannot stop its Crimson controls.
/// Instead of changing the active input layer/device/cursor state, only skip
/// cursor-event resolution for the frames in which our panel is visible.
/// Pointer state, cursor textures, layers and Rewired controllers stay intact.
/// </summary>
[HarmonyPatch(typeof(CrimsonInputLayer), "ResolveCursorEvents")]
internal static class CrimsonCursorEventGate
{
    private static bool _loggedFirstBlock;
    private static bool _suppressUntilPointersReleased;

    /// <summary>
    /// The click that closes the panel must not leak to whatever is under the
    /// close button. Keep suppressing cursor events until every mouse button
    /// has been released, then swallow one extra frame for the release itself.
    /// </summary>
    internal static void ArmUntilPointersReleased()
    {
        _suppressUntilPointersReleased = true;
    }

    private static bool AnyPointerButtonDown()
    {
        return UnityEngine.Input.GetMouseButton(0) ||
               UnityEngine.Input.GetMouseButton(1) ||
               UnityEngine.Input.GetMouseButton(2) ||
               UnityEngine.Input.mouseScrollDelta.sqrMagnitude > 0.001f;
    }

    [HarmonyPrefix]
    private static bool Prefix()
    {
        if (SecretServiceUi.Instance.PanelVisible)
        {
            if (!_loggedFirstBlock)
            {
                _loggedFirstBlock = true;
                SecretServicePlugin.Logger.LogInfo("[RSS] Crimson cursor events gated while panel is visible.");
            }
            return false;
        }
        if (_suppressUntilPointersReleased)
        {
            if (AnyPointerButtonDown())
                return false;
            // Also swallow the frame in which the last button is released.
            _suppressUntilPointersReleased = false;
            return false;
        }
        return true;
    }
}
