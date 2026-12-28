using System;
using System.Reflection;
using System.Diagnostics.CodeAnalysis;
using EFT.HealthSystem;
using EFT.Ballistics;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace Senvec.Client.VitalSurgery;

internal sealed class BoneRestorePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.Method(typeof(ActiveHealthController), nameof(ActiveHealthController.RestoreBodyPart),
            new[] { typeof(EBodyPart), typeof(float) });

    [PatchPrefix]
    private static bool RestoreVitalPart(ActiveHealthController __instance, EBodyPart bodyPart,
        float healthPenalty, ref bool __result)
    {
        if (!BoneTreatmentGate.TryConsume(__instance, bodyPart))
            return true;

        var state = __instance.BodyState[bodyPart];
        var previous = state.Health.CurrentAndMaximum;
        healthPenalty += (1f - healthPenalty) * (float)__instance._skills.SurgeryReducePenalty;
        var maximum = Mathf.Max(1f, Mathf.Ceil(state.Health.Maximum * healthPenalty));
        state.IsDestroyed = false;
        state.Health = new HealthValue(1f, maximum);
        __instance.NetworkSyncDestroyedBodyPart(bodyPart, EDamageType.Medicine);
        __instance.NetworkSyncBodyHealth(bodyPart);
        __instance.BodyPartRestoredEventField?.Invoke(bodyPart, previous);
        __result = true;
        return false;
    }
}

[SuppressMessage("SptIl2CppDoctor", "SPTIL009",
    Justification = "The shared postfix accepts Il2CppSystem.Object and returns unless TryCast<ActiveHealthController>() succeeds.")]
internal sealed class BoneBodyPartPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(BaseHealthController<ActiveHealthController.Effect>),
            nameof(ActiveHealthController.TryGetBodyPartToApply),
            new[] { typeof(Item), typeof(EBodyPart), typeof(Il2CppSystem.Nullable<EBodyPart>).MakeByRefType() });

    [PatchPostfix]
    private static void SelectVitalPart(Il2CppSystem.Object __instance,
        Item item, ref Il2CppSystem.Nullable<EBodyPart> damagedBodyPart, ref bool __result)
    {
        var controller = __instance.TryCast<ActiveHealthController>();
        if (controller == null || !BoneTreatmentGate.IsBone(item))
        {
            return;
        }

        if (BoneTreatmentGate.ChooseDestroyedVitalPart(controller, out var bodyPart))
        {
            damagedBodyPart = new Il2CppSystem.Nullable<EBodyPart>(bodyPart);
            __result = true;
        }
    }
}

internal sealed class BoneEffectContextPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(ActiveHealthController.MedEffect), nameof(ActiveHealthController.MedEffect.Residue));

    [PatchPrefix]
    private static void Enter(ActiveHealthController.MedEffect __instance, out BoneTreatmentGate.ActiveTreatment __state)
    {
        __state = BoneTreatmentGate.Begin(__instance);
    }

    [PatchFinalizer]
    private static Exception Exit(Exception __exception, BoneTreatmentGate.ActiveTreatment __state)
    {
        BoneTreatmentGate.End(__state);
        return __exception;
    }
}
