using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace SeumArchipelago
{
    [BepInPlugin(GUID, NAME, VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        public const string GUID = "dev.seum.archipelago";
        public const string NAME = "SEUM Archipelago Client";
        public const string VERSION = "0.3.0";

        public static Plugin Instance { get; private set; }
        public static ApClient Client { get; private set; }
        public static ManualLogSource Log => Instance?.Logger;

        private void Awake()
        {
            Instance = this;

            ConfigEntry<string> host = Config.Bind("Archipelago", "Host", "localhost:38281",
                "Archipelago server address, host:port");
            ConfigEntry<string> slot = Config.Bind("Archipelago", "SlotName", "Player1",
                "Your slot (player) name from the multiworld YAML");
            ConfigEntry<string> password = Config.Bind("Archipelago", "Password", "",
                "Server password, if any");
            ConfigEntry<bool> enabled = Config.Bind("Archipelago", "Enabled", true,
                "Set to false to disable Archipelago gating (vanilla behaviour)");

            var harmony = new Harmony(GUID);
            harmony.PatchAll(typeof(Plugin).Assembly);
            foreach (var method in harmony.GetPatchedMethods())
                Logger.LogInfo("Harmony patched: " + method.DeclaringType?.Name + "." + method.Name);

            Client = new ApClient { Enabled = enabled.Value };
            if (enabled.Value)
            {
                RedirectSaveFile(slot.Value);
                Client.Connect(host.Value, slot.Value, password.Value);
            }

            Logger.LogInfo($"{NAME} {VERSION} loaded, connecting to {host.Value} as {slot.Value}");
        }

        /// <summary>
        /// Point the game's save file at an Archipelago-specific one (per slot name),
        /// so randomizer progress never touches the vanilla save and vice versa.
        /// </summary>
        private void RedirectSaveFile(string slot)
        {
            try
            {
                string safeSlot = string.Join("_", slot.Split(System.IO.Path.GetInvalidFileNameChars()));
                string apSave = Application.persistentDataPath + "/SeumData-ap-" + safeSlot + ".sav";
                AccessTools.Field(typeof(Accounts), "saveDataPath").SetValue(null, apSave);
                AccessTools.Field(typeof(Accounts), "saveDataPathNeo").SetValue(null, apSave);
                Logger.LogInfo("AP save file: " + apSave);
            }
            catch (System.Exception e)
            {
                Logger.LogError("Failed to redirect save file: " + e);
            }
        }

        private void Update()
        {
            Client?.Tick();
        }

        private void OnDestroy()
        {
            Client?.Disconnect();
        }

        private void OnGUI()
        {
            if (Client == null) return;
            GUI.Label(new Rect(10, 10, 900, 24), Client.StatusLine);
            GUI.Label(new Rect(10, 34, 900, 24), Client.ProgressLine);
            Feed.Draw();
        }
    }
}
