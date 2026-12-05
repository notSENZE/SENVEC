using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace Senvec.Client.VitalSurgery;

internal sealed class BoneRestorePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(ActiveHealthController),
            nameof(ActiveHealthController.RestoreBodyPart),
            new[] { typeof(EBodyPart), typeof(float) });
    }

    [PatchTranspiler]
    private static IEnumerable<CodeInstruction> RewriteVitalPartGuard(
        IEnumerable<CodeInstruction> original)
    {
        var code = original.ToList();
        var index = FindGuard(code);
        if (index < 0)
        {
            BoneTreatmentGate.SetRestorePatchAvailable(false);
            SenvecPlugin.Log.LogError("B.O.N.E. vital surgery could not find the expected RestoreBodyPart guard.");
            return code;
        }

        var rejectTarget = code[index + 1].operand;
        var continueTarget = code[index + 4].operand;
        var first = new CodeInstruction(OpCodes.Ldarg_0);
        first.labels.AddRange(code[index].labels);
        first.blocks.AddRange(code[index].blocks);

        var replacement = new List<CodeInstruction>
        {
            first,
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(
                typeof(BoneTreatmentGate),
                nameof(BoneTreatmentGate.AllowRestore))),
            new CodeInstruction(OpCodes.Brtrue, continueTarget),
            new CodeInstruction(OpCodes.Br, rejectTarget)
        };

        code.RemoveRange(index, 6);
        code.InsertRange(index, replacement);
        BoneTreatmentGate.SetRestorePatchAvailable(true);
        return code;
    }

    private static int FindGuard(IReadOnlyList<CodeInstruction> code)
    {
        for (var index = 0; index <= code.Count - 6; index++)
        {
            if (code[index].opcode == OpCodes.Ldarg_1
                && IsFalseBranch(code[index + 1].opcode)
                && code[index + 2].opcode == OpCodes.Ldarg_1
                && code[index + 3].opcode == OpCodes.Ldc_I4_1
                && IsNotEqualBranch(code[index + 4].opcode)
                && IsBranch(code[index + 5].opcode))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool IsFalseBranch(OpCode code) => code == OpCodes.Brfalse || code == OpCodes.Brfalse_S;
    private static bool IsNotEqualBranch(OpCode code) => code == OpCodes.Bne_Un || code == OpCodes.Bne_Un_S;
    private static bool IsBranch(OpCode code) => code == OpCodes.Br || code == OpCodes.Br_S;
}

internal sealed class BoneBodyPartPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        var owner = typeof(ActiveHealthController).BaseType
            ?? throw new MissingMemberException("ActiveHealthController has no base type.");

        return owner.GetMethod(
            nameof(ActiveHealthController.TryGetBodyPartToApply),
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly,
            null,
            new[] { typeof(Item), typeof(EBodyPart), typeof(EBodyPart?).MakeByRefType() },
            null)
            ?? throw new MissingMethodException(owner.FullName, nameof(ActiveHealthController.TryGetBodyPartToApply));
    }

    [PatchPostfix]
    private static void SelectVitalPart(
        object __instance,
        Item item,
        ref EBodyPart? damagedBodyPart,
        ref bool __result)
    {
        if (BoneTreatmentGate.IsBone(item)
            && __instance is ActiveHealthController controller
            && BoneTreatmentGate.ChooseDestroyedVitalPart(controller, out var bodyPart))
        {
            damagedBodyPart = bodyPart;
            __result = true;
        }
    }
}

internal sealed class BoneEffectContextPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        var effectType = typeof(ActiveHealthController).GetNestedType(
            "MedEffect",
            BindingFlags.Public | BindingFlags.NonPublic);

        if (effectType == null || !BoneTreatmentGate.BindMedEffect(effectType))
        {
            throw new MissingMemberException("ActiveHealthController.MedEffect is not compatible.");
        }

        return AccessTools.Method(effectType, "Residue")
            ?? throw new MissingMethodException(effectType.FullName, "Residue");
    }

    [PatchPrefix]
    private static void Enter(object __instance, out BoneTreatmentGate.ActiveTreatment __state)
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
