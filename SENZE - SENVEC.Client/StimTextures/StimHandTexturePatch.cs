using System;
using System.Collections.Generic;
using System.Reflection;
using EFT;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace Senvec.Client.StimTextures;

internal sealed class StimHandTexturePatch : ModulePatch
{
    private static readonly Dictionary<IntPtr, HandTextureState> States =
        new Dictionary<IntPtr, HandTextureState>();

    private static bool _reportedError;

    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(Player.MedsController),
            nameof(Player.MedsController.ManualUpdate),
            new[] { typeof(float) });
    }

    [PatchPostfix]
    private static void RefreshTexture(Player.MedsController __instance)
    {
        try
        {
            if (__instance == null)
            {
                return;
            }

            var pointer = __instance.Pointer;
            var item = __instance?.GetItem();
            if (item == null || !StimTextureRegistry.TryGet(item.TemplateId, out var texture))
            {
                ReleaseState(pointer);
                return;
            }

            if (!States.TryGetValue(pointer, out var state))
            {
                state = new HandTextureState();
                States.Add(pointer, state);
            }

            state.Set(__instance.ControllerGameObject, item.TemplateId, texture);
        }
        catch (Exception ex)
        {
            if (_reportedError)
            {
                return;
            }

            _reportedError = true;
            SenvecPlugin.Logger.LogError($"Stim hand texture replacement failed and further errors are muted: {ex}");
        }
    }

    internal static void ReleaseState(IntPtr pointer)
    {
        if (States.Remove(pointer, out var state))
        {
            state.Restore();
        }
    }

    internal static void ReleaseAll()
    {
        foreach (var state in States.Values)
        {
            state.Restore();
        }

        States.Clear();
        _reportedError = false;
    }

    private sealed class HandTextureState
    {
        private static readonly HashSet<string> RendererNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "syringe_LOD0",
                "syringe_needle_LOD0",
                "syringe_cap_LOD0"
            };

        private readonly Dictionary<Material, Texture> _original = new Dictionary<Material, Texture>();
        private int _controllerId;
        private string _templateId;
        private Texture2D _activeTexture;

        internal void Set(GameObject controller, string templateId, Texture2D texture)
        {
            if (controller == null || texture == null)
            {
                Restore();
                return;
            }

            var controllerId = controller.GetInstanceID();
            if (_controllerId != controllerId
                || !string.Equals(_templateId, templateId, StringComparison.OrdinalIgnoreCase)
                || _activeTexture != texture)
            {
                Restore();
                _controllerId = controllerId;
                _templateId = templateId;
                _activeTexture = texture;
                CaptureMaterials(controller);
            }

            RemoveDestroyedMaterials();
            foreach (var material in _original.Keys)
            {
                if (material != null && material.mainTexture != texture)
                {
                    material.mainTexture = texture;
                }
            }
        }

        internal void Restore()
        {
            foreach (var pair in _original)
            {
                if (pair.Key != null && pair.Key.mainTexture == _activeTexture)
                {
                    pair.Key.mainTexture = pair.Value;
                }
            }

            _original.Clear();
            _controllerId = 0;
            _templateId = null;
            _activeTexture = null;
        }

        private void CaptureMaterials(GameObject controller)
        {
            foreach (var renderer in controller.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || !RendererNames.Contains(renderer.name))
                {
                    continue;
                }

                foreach (var material in renderer.materials)
                {
                    if (material != null && !_original.ContainsKey(material))
                    {
                        _original.Add(material, material.mainTexture);
                    }
                }
            }
        }

        private void RemoveDestroyedMaterials()
        {
            var destroyed = new List<Material>();
            foreach (var material in _original.Keys)
            {
                if (material == null)
                {
                    destroyed.Add(material);
                }
            }

            foreach (var material in destroyed)
            {
                _original.Remove(material);
            }
        }
    }
}

internal sealed class StimHandTextureCleanupPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.DeclaredMethod(typeof(Player.MedsController), nameof(Player.MedsController.Destroy));
    }

    [PatchPrefix]
    private static void ReleaseTexture(Player.MedsController __instance)
    {
        StimHandTexturePatch.ReleaseState(__instance.Pointer);
    }
}