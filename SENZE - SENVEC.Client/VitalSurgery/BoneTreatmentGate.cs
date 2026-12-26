using System;

using EFT.HealthSystem;
using EFT.InventoryLogic;

namespace Senvec.Client.VitalSurgery;

internal static class BoneTreatmentGate
{
    internal const string TemplateId = "6a81ef91caec7365a945be3f";

    [ThreadStatic]
    private static ActiveTreatment _treatment;

    internal static bool RestorePatchAvailable { get; private set; }

    internal static bool IsBone(Item item)
    {
        return item != null
            && string.Equals(item.TemplateId, TemplateId, StringComparison.OrdinalIgnoreCase);
    }

    internal static void SetRestorePatchAvailable(bool available)
    {
        RestorePatchAvailable = available;
        if (!available)
        {
            _treatment = null;
        }
    }

    internal static bool ChooseDestroyedVitalPart(ActiveHealthController controller, out EBodyPart bodyPart)
    {
        bodyPart = EBodyPart.Common;
        if (!RestorePatchAvailable || controller == null || !controller.IsAlive)
        {
            return false;
        }

        if (controller.IsBodyPartDestroyed(EBodyPart.Head))
        {
            bodyPart = EBodyPart.Head;
            return true;
        }

        if (controller.IsBodyPartDestroyed(EBodyPart.Chest))
        {
            bodyPart = EBodyPart.Chest;
            return true;
        }

        return false;
    }

    internal static bool TryConsume(ActiveHealthController controller, EBodyPart bodyPart)
    {
        if (bodyPart != EBodyPart.Head && bodyPart != EBodyPart.Chest)
        {
            return false;
        }

        var active = _treatment;
        if (!RestorePatchAvailable
            || controller == null
            || !controller.IsAlive
            || active == null
            || active.Used
            || active.Controller.Pointer != controller.Pointer
            || active.BodyPart != bodyPart
            || !controller.IsBodyPartDestroyed(bodyPart))
        {
            return false;
        }

        active.Used = true;
        return true;
    }

    internal static ActiveTreatment Begin(ActiveHealthController.MedEffect effect)
    {
        var previous = _treatment;
        _treatment = null;

        var controller = effect?.HealthController;
        if (controller != null && controller.IsAlive && IsBone(effect.MedItem))
        {
            var bodyPart = effect.BodyPart;
            if ((bodyPart == EBodyPart.Head || bodyPart == EBodyPart.Chest)
                && controller.IsBodyPartDestroyed(bodyPart))
            {
                _treatment = new ActiveTreatment(controller, bodyPart);
            }
        }

        return previous;
    }

    internal static void End(ActiveTreatment previous)
    {
        _treatment = previous;
    }

    internal sealed class ActiveTreatment
    {
        internal ActiveTreatment(ActiveHealthController controller, EBodyPart bodyPart)
        {
            Controller = controller;
            BodyPart = bodyPart;
        }

        internal ActiveHealthController Controller { get; }
        internal EBodyPart BodyPart { get; }
        internal bool Used { get; set; }
    }
}
