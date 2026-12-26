using System;
using SPTushonka.Reflection.Patching;

namespace Senvec.Client.VitalSurgery;

internal static class VitalSurgeryInstaller
{
    private static ModulePatch[] _patches;

    internal static void Install()
    {
        _patches = new ModulePatch[] { new BoneRestorePatch(), new BoneEffectContextPatch(), new BoneBodyPartPatch() };
        try
        {
            foreach (var patch in _patches)
                patch.Enable();
            BoneTreatmentGate.SetRestorePatchAvailable(true);
        }
        catch (Exception exception)
        {
            Uninstall();
            SenvecPlugin.Logger.LogError($"B.O.N.E. vital surgery was disabled: {exception}");
        }
    }

    internal static void Uninstall()
    {
        BoneTreatmentGate.SetRestorePatchAvailable(false);
        if (_patches == null)
            return;
        foreach (var patch in _patches)
            patch.Disable();
        _patches = null;
    }
}
