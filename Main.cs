using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using Unity.Cinemachine;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.UI;
using YizziCamModV2.Comps;
#pragma warning disable CS0618
namespace YizziCamModV2
{
    [BepInPlugin(PluginInfo.GUID, PluginInfo.Name, PluginInfo.Version)]
    public class Main : BaseUnityPlugin
    {
        void Awake()
        {
            ModPaths.MigrateLegacyFiles();
            NowPlayingInstaller.EnsureInstalledAsync();
            HarmonyPatches.ApplyHarmonyPatches();
            DontDestroyOnLoad(this);
        }
    }
}
