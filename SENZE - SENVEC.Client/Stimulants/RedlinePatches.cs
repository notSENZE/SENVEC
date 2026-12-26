using System.Reflection;
using EFT;
using EFT.HealthSystem;
using SPTushonka.Reflection.Patching;

namespace Senvec.Client.Stimulants;

internal sealed class RedlineStimulatorPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return typeof(ActiveHealthController.Stimulator).GetMethod(
            nameof(ActiveHealthController.Stimulator.StoreValues),
            new[] { typeof(string), typeof(string), typeof(EBodyPart) });
    }

    [PatchPostfix]
    private static void AfterStoreValues(ActiveHealthController.Stimulator __instance, string templateId)
    {
        RedlineHealthBuffer.TryApply(__instance.HealthController, templateId);
    }
}

internal sealed class RedlineHealthSnapshotPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return typeof(ActiveHealthController).GetMethod(
            nameof(ActiveHealthController.Store), new[] { typeof(Profile.HealthInfo) });
    }

    [PatchPostfix]
    private static void AfterStore(ActiveHealthController __instance, Profile.HealthInfo __result)
    {
        RedlineHealthBuffer.NormalizeSnapshot(__instance, __result);
    }
}
