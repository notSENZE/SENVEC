using System;
using BepInEx;
using BepInEx.Logging;
using Senvec.Client.BarbedWire;
using Senvec.Client.StimTextures;
using Senvec.Client.VitalSurgery;

namespace Senvec.Client;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency("com.wtt.commonlib", "3.0.6")]
[BepInDependency("com.wtt.contentbackport", "2.0.4")]
internal sealed class SenvecPlugin : BaseUnityPlugin
{
    internal const string PluginGuid = "com.senze.senvec";
    internal const string PluginName = "SENVEC Client";
    internal const string PluginVersion = "1.0.0";

    internal static ManualLogSource Log { get; private set; }
    internal static DeployableBarbedWireConfig BarbedWireSettings { get; private set; }

    private const string LegacyBarbedWireModule = "SPTEssentials.Client.BarbedWire.DeployableBarbedWireModule";
    private DeployableBarbedWireModule _barbedWire;
    private bool _legacyConflictReported;

    private void Awake()
    {
        Log = Logger;
        VitalSurgeryInstaller.Install();

        var textures = StimTextureRegistry.Load(Info.Location);
        if (textures > 0)
        {
            new StimHandTexturePatch().Enable();
        }

        if (LegacyEssentialsContainsBarbedWire())
        {
            ReportLegacyBarbedWireConflict();
        }
        else
        {
            BarbedWireSettings = new DeployableBarbedWireConfig(Config);
            _barbedWire = new DeployableBarbedWireModule();
            try
            {
                _barbedWire.Enable();
            }
            catch (Exception exception)
            {
                Log.LogError($"Barbed wire initialization failed: {exception}");
                _barbedWire.Shutdown();
                _barbedWire = null;
            }
        }

        Log.LogInfo($"{PluginName} {PluginVersion} loaded.");
    }

    private void Update()
    {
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
        Log.LogError("SPT Essentials still contains Deployable Barbed Wire; SENVEC barbed wire client feature has been disabled.");
    }

    private void OnDestroy()
    {
        _barbedWire?.Shutdown();
        _barbedWire = null;
        BarbedWireSettings = null;
        StimTextureRegistry.Release();
    }
}
