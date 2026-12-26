using System;
using System.Collections.Generic;
using System.Linq;
using SPTushonka.Reflection.Patching;

using EFT;
using EFT.Ballistics;
using EFT.HealthSystem;

namespace Senvec.Client.Stimulants;

internal static class RedlineHealthBuffer
{
    internal const string TemplateId = "6a81ed749398178f71bba5e2";
    private const float Duration = 45f;
    private static readonly Dictionary<ActiveHealthController, ActiveBuffer> Buffers =
        new Dictionary<ActiveHealthController, ActiveBuffer>();


    private static bool _enabled;
    private static ModulePatch[] _patches;

    internal static void Install()
    {
        try
        {
            _patches = new ModulePatch[] { new RedlineHealthSnapshotPatch(), new RedlineStimulatorPatch() };
            foreach (var patch in _patches)
                patch.Enable();
            _enabled = true;
        }
        catch (Exception exception)
        {
            Uninstall();
            SenvecPlugin.Logger.LogError($"REDLINE health buffer was disabled: {exception}");
        }
    }

    internal static void TryApply(ActiveHealthController controller, string templateId)
    {
        if (!_enabled || !string.Equals(templateId, TemplateId, StringComparison.OrdinalIgnoreCase)
            || controller == null || !controller.IsAlive || controller.Player == null || Buffers.ContainsKey(controller))
            return;

        var buffer = new ActiveBuffer();
        foreach (var pair in controller.BodyState)
        {
            var state = pair.Value;
            if (pair.Key == EBodyPart.Common || state == null || state.IsDestroyed
                || state.Health == null || state.Health.Current <= 0f || state.Health.Maximum <= 0f)
                continue;

            buffer.Parts.Add(pair.Key, new RedlinePartBuffer(state.Health));
        }

        if (buffer.Parts.Count == 0)
            return;

        Buffers.Add(controller, buffer);
        foreach (var bodyPart in buffer.Parts.Keys)
            NotifyHealthChanged(controller, bodyPart);
    }

    internal static void Update(float deltaTime)
    {
        if (Buffers.Count == 0)
            return;

        foreach (var pair in Buffers.ToArray())
        {
            bool alive = pair.Key.IsAlive && pair.Key.Player != null;
            pair.Value.Elapsed += Math.Max(0f, deltaTime);
            if (!alive || pair.Value.Elapsed >= Duration)
                End(pair.Key, pair.Value, alive);
        }
    }

    internal static void NormalizeSnapshot(ActiveHealthController controller, Profile.HealthInfo health)
    {
        if (health?.BodyParts == null || !Buffers.TryGetValue(controller, out var buffer))
            return;

        foreach (var pair in buffer.Parts)
        {
            if (!controller.BodyState.TryGetValue(pair.Key, out var state)
                || !pair.Value.Matches(state.Health)
                || !health.BodyParts.TryGetValue(pair.Key, out var saved) || saved.Health == null)
                continue;

            saved.Health.Maximum = pair.Value.BaseMaximum;
            saved.Health.Current = Math.Min(saved.Health.Current, saved.Health.Maximum);
        }
    }

    internal static void Uninstall()
    {
        _enabled = false;
        foreach (var pair in Buffers.ToArray())
            End(pair.Key, pair.Value, false);
        if (_patches == null)
            return;
        foreach (var patch in _patches)
            patch.Disable();
        _patches = null;
    }

    private static void End(ActiveHealthController controller, ActiveBuffer buffer, bool notify)
    {
        Buffers.Remove(controller);
        foreach (var pair in buffer.Parts)
        {
            if (!controller.BodyState.TryGetValue(pair.Key, out var state) || !pair.Value.Matches(state.Health))
                continue;

            pair.Value.Restore();
            if (notify)
                NotifyHealthChanged(controller, pair.Key);
        }
    }

    private static void NotifyHealthChanged(ActiveHealthController controller, EBodyPart bodyPart)
    {
        controller.NetworkSyncBodyHealth(bodyPart);
        // Refresh health displays without reporting temporary HP as ordinary healing.
        var changed = controller.HealthChangedEventField;
        changed?.Invoke(bodyPart, 0f, DamageHelper.StimulatorUse);
    }

    private sealed class ActiveBuffer
    {
        internal float Elapsed;
        internal readonly Dictionary<EBodyPart, RedlinePartBuffer> Parts = new Dictionary<EBodyPart, RedlinePartBuffer>();
    }
}
