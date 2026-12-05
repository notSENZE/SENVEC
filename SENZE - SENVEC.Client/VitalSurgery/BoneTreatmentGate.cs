using System;
using System.Reflection;
using EFT.HealthSystem;
using EFT.InventoryLogic;

namespace Senvec.Client.VitalSurgery;

internal static class BoneTreatmentGate
{
    internal const string TemplateId = "6a81ef91caec7365a945be3f";

    [ThreadStatic]
    private static ActiveTreatment _treatment;

    private static FieldInfo _itemField;
    private static FieldInfo _controllerField;
    private static FieldInfo _bodyPartField;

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

    internal static bool AllowRestore(ActiveHealthController controller, EBodyPart bodyPart)
    {
        if (bodyPart != EBodyPart.Head && bodyPart != EBodyPart.Chest)
        {
            return true;
        }

        var active = _treatment;
        if (!RestorePatchAvailable
            || controller == null
            || !controller.IsAlive
            || active == null
            || active.Used
            || !ReferenceEquals(active.Controller, controller)
            || active.BodyPart != bodyPart
            || !controller.IsBodyPartDestroyed(bodyPart))
        {
            return false;
        }

        active.Used = true;
        return true;
    }

    internal static bool BindMedEffect(Type medEffectType)
    {
        _itemField = FindField(medEffectType, "_medItem", "Item_0");
        _controllerField = FindField(medEffectType, "_healthController", "ActiveHealthController_0");
        _bodyPartField = FindField(medEffectType, "_bodyPart", "EbodyPart_0");
        return _itemField != null && _controllerField != null && _bodyPartField != null;
    }

    internal static ActiveTreatment Begin(object medEffect)
    {
        var previous = _treatment;
        _treatment = null;

        if (medEffect != null
            && _itemField.GetValue(medEffect) is Item item
            && IsBone(item)
            && _controllerField.GetValue(medEffect) is ActiveHealthController controller
            && _bodyPartField.GetValue(medEffect) is EBodyPart bodyPart
            && (bodyPart == EBodyPart.Head || bodyPart == EBodyPart.Chest)
            && controller.IsAlive
            && controller.IsBodyPartDestroyed(bodyPart))
        {
            _treatment = new ActiveTreatment(controller, bodyPart);
        }

        return previous;
    }

    internal static void End(ActiveTreatment previous)
    {
        _treatment = previous;
    }

    private static FieldInfo FindField(Type type, params string[] names)
    {
        for (var current = type; current != null; current = current.BaseType)
        {
            foreach (var name in names)
            {
                var field = current.GetField(
                    name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null)
                {
                    return field;
                }
            }
        }

        return null;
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
