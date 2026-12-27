using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using UnityEngine;

namespace VoLegacy
{
    public static class ModRuntime
    {
        public static event Action Updating;
        public static event Action LateUpdating;
        public static event Action DrawingGui;

        internal static void Update() => Raise(Updating);
        internal static void LateUpdate() => Raise(LateUpdating);
        internal static void OnGui() => Raise(DrawingGui);

        private static void Raise(Action handlers)
        {
            if (handlers == null) return;
            foreach (Action handler in handlers.GetInvocationList())
            {
                try { handler(); }
                catch (Exception error) { Plugin.Logger.LogError(error); }
            }
        }
    }

    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "volt0d.volegacy";
        public const string Name = "VoLegacy";
        public const string Version = "0.1.5";

        internal static ManualLogSource Logger;
        internal static ConfigEntry<string> ShopButtonName;
        internal static ConfigEntry<string> ButtonLabel;

        public override void Load()
        {
            Logger = Log;

            ShopButtonName = Config.Bind(
                "General", "ShopButtonName", "shop",
                "Text or object name of the main-menu button the VoMods button is cloned from (case-insensitive).");
            ButtonLabel = Config.Bind(
                "General", "ButtonLabel", "VoMods",
                "Text shown on the new main-menu button.");

            // Registers the type in IL2CPP and adds it to a persistent hidden GameObject
            AddComponent<VoModsBehaviour>();

            try
            {
                ModPackages.LoadEnabled();
            }
            catch (Exception e)
            {
                Log.LogError("Could not load .legm settings: " + e);
            }
            Log.LogInfo($"{Name} {Version} loaded");
        }
    }

    /// <summary>Per-frame hook: Escape handling and periodic main-menu button check.</summary>
    public class VoModsBehaviour : MonoBehaviour
    {
        private float _nextTick;
        private bool _errorLogged;

        public VoModsBehaviour(IntPtr ptr) : base(ptr) { }

        public void Update()
        {
            ModRuntime.Update();
            try
            {
                if (VoModsUi.IsOpen && Input.GetKeyDown(KeyCode.Escape))
                {
                    VoModsUi.Close();   // back to the main menu
                    return;
                }

                if (Time.unscaledTime >= _nextTick)
                {
                    _nextTick = Time.unscaledTime + 1f;
                    VoModsUi.Tick();
                }
            }
            catch (Exception e)
            {
                if (_errorLogged) return;
                _errorLogged = true;
                Plugin.Logger.LogError("VoLegacy update error: " + e);
            }
        }

        public void LateUpdate() => ModRuntime.LateUpdate();

        public void OnGUI() => ModRuntime.OnGui();
    }
}
