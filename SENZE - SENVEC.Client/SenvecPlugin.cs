using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using Senvec.Client.BarbedWire;
using Senvec.Client.StimTextures;
using Senvec.Client.Stimulants;
using Senvec.Client.VitalSurgery;

namespace Senvec.Client;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency("com.sptushonka.core", "~5")]
[BepInDependency("com.wtt.commonlib", ">=4.0.0 <5.0.0")]
[BepInProcess("EscapeFromTarkov.exe")]
public sealed class SenvecPlugin : BasePlugin
{
    internal const string PluginGuid = "com.senze.senvec";
    internal const string PluginName = "SENVEC Client";
    internal const string PluginVersion = "1.0.0";

    internal static ManualLogSource Logger { get; private set; }
    private SenvecBehaviour _behaviour;

    public override void Load()
    {
        Logger = Log;
        ClassInjector.RegisterTypeInIl2Cpp<PlacedBarbedWire>();
        ClassInjector.RegisterTypeInIl2Cpp<DeployableBarbedWireDamage>();
        _behaviour = AddComponent<SenvecBehaviour>();
        _behaviour.Initialize(Config, GetType().Assembly.Location);
        Logger.LogInfo($"{PluginName} {PluginVersion} loaded.");
    }

    public override bool Unload()
    {
        if (_behaviour != null)
        {
            _behaviour.Shutdown();
            UnityEngine.Object.Destroy(_behaviour);
        }
        return true;
    }
}

public sealed class SenvecBehaviour : MonoBehaviour
{
    public SenvecBehaviour(IntPtr pointer) : base(pointer) { }

    internal static DeployableBarbedWireConfig BarbedWireSettings { get; private set; }

    private const string LegacyBarbedWireModule = "SPTEssentials.Client.BarbedWire.DeployableBarbedWireModule";
    private DeployableBarbedWireModule _barbedWire;
    private bool _legacyConflictReported;
    private StimHandTexturePatch _stimTexturePatch;
    private StimHandTextureCleanupPatch _stimTextureCleanupPatch;

    internal void Initialize(ConfigFile config, string pluginPath)
    {
        VitalSurgeryInstaller.Install();
        RedlineHealthBuffer.Install();

        var textures = StimTextureRegistry.Load(pluginPath);
        if (textures > 0)
        {
            _stimTexturePatch = new StimHandTexturePatch();
            _stimTexturePatch.Enable();
            _stimTextureCleanupPatch = new StimHandTextureCleanupPatch();
            _stimTextureCleanupPatch.Enable();
        }

        if (LegacyEssentialsContainsBarbedWire())
        {
            ReportLegacyBarbedWireConflict();
        }
        else
        {
            BarbedWireSettings = new DeployableBarbedWireConfig(config);
            _barbedWire = new DeployableBarbedWireModule();
            try
            {
                _barbedWire.Enable();
            }
            catch (Exception exception)
            {
                SenvecPlugin.Logger.LogError($"Barbed wire initialization failed: {exception}");
                _barbedWire.Shutdown();
                _barbedWire = null;
            }
        }


    }

    private void Update()
    {
        RedlineHealthBuffer.Update(UnityEngine.Time.deltaTime);
        if (_barbedWire != null && LegacyEssentialsContainsBarbedWire())
        {
            _barbedWire.Shutdown();
            _barbedWire = null;
            ReportLegacyBarbedWireConflict();
        }

        _barbedWire?.Update();
    }

    private void OnGUI()
    {
        _barbedWire?.OnGui();
    }

    private static bool LegacyEssentialsContainsBarbedWire()
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.GetType(LegacyBarbedWireModule, false) != null)
            {
                return true;
            }
        }

        return false;
    }

    private void ReportLegacyBarbedWireConflict()
    {
        if (_legacyConflictReported)
        {
            return;
        }

        _legacyConflictReported = true;
        SenvecPlugin.Logger.LogError("SPT Essentials still contains Deployable Barbed Wire; SENVEC barbed wire client feature has been disabled.");
    }

    private void OnDestroy() => Shutdown();

    internal void Shutdown()
    {
        _barbedWire?.Shutdown();
        _barbedWire = null;
        BarbedWireSettings = null;
        _stimTexturePatch?.Disable();
        _stimTexturePatch = null;
        _stimTextureCleanupPatch?.Disable();
        _stimTextureCleanupPatch = null;
        StimHandTexturePatch.ReleaseAll();
        VitalSurgeryInstaller.Uninstall();
        RedlineHealthBuffer.Uninstall();
        StimTextureRegistry.Release();
    }
}
