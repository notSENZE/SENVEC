using System;

namespace Senvec.Client.VitalSurgery;

internal static class VitalSurgeryInstaller
{
    internal static void Install()
    {
        BoneTreatmentGate.SetRestorePatchAvailable(false);

        try
        {
            new BoneRestorePatch().Enable();
            if (!BoneTreatmentGate.RestorePatchAvailable)
            {
                return;
            }

            new BoneEffectContextPatch().Enable();
            new BoneBodyPartPatch().Enable();
        }
        catch (Exception ex)
        {
            BoneTreatmentGate.SetRestorePatchAvailable(false);
            SenvecPlugin.Log.LogError($"B.O.N.E. vital surgery was disabled: {ex}");
        }
    }
}
