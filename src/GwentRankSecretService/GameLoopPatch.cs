using GwentVisuals;
using HarmonyLib;

namespace GwentRankSecretService;

[HarmonyPatch(typeof(GwentApp), "Update")]
internal static class GameLoopPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        SecretServiceController.Instance.PostUpdate();
    }
}
