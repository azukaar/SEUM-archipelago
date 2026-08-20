using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SeumArchipelago
{
    /// <summary>
    /// Fires when a campaign level is finished. Game.currentLevel holds the
    /// game level index at this point, and the original method has already
    /// updated skullWonTier (1 = silver/normal time, 2 = gold/uber time).
    /// </summary>
    [HarmonyPatch(typeof(GameManager), "finishRegularLevel")]
    internal static class FinishLevelPatch
    {
        private static void Postfix()
        {
            if (!Game.isSinglePlayer() || Game.startedFrom != StartedFrom.DEFAULT) return;
            Plugin.Client?.OnLevelCompleted(Game.currentLevel, Game.getCurrentLevelData().skullWonTier);
        }
    }

    /// <summary>
    /// Fires when the hidden beer can of a level is picked up.
    /// </summary>
    [HarmonyPatch(typeof(GameManager), "collectTaunt")]
    internal static class CollectTauntPatch
    {
        private static void Postfix()
        {
            if (!Game.isSinglePlayer() || Game.startedFrom != StartedFrom.DEFAULT) return;
            Plugin.Client?.OnBeerCollected(Game.currentLevel);
        }
    }

    /// <summary>
    /// Fires when the peak flag of a level is claimed.
    /// </summary>
    [HarmonyPatch(typeof(Peak), "activatePeek")]
    internal static class PeakPatch
    {
        private static void Postfix()
        {
            if (!Game.isSinglePlayer() || Game.startedFrom != StartedFrom.DEFAULT) return;
            Plugin.Client?.OnPeakActivated(Game.currentLevel);
        }
    }

    /// <summary>
    /// Let the player travel to every floor with the elevator; the
    /// randomizer gates individual levels instead of floors.
    /// </summary>
    [HarmonyPatch(typeof(LevelSelector), "canGoToNextFloor")]
    internal static class FloorTravelPatch
    {
        private static void Postfix(ref bool __result)
        {
            if (Plugin.Client != null && Plugin.Client.Enabled) __result = true;
        }
    }

    /// <summary>
    /// Shared gating decision: a campaign level may start only with its AP unlock;
    /// boss/taunt levels additionally keep their vanilla skull/taunt requirement,
    /// mirroring the world logic. Speedrun/endless and non-campaign levels are free.
    /// </summary>
    internal static class LevelGate
    {
        public static bool MayStart(ApClient client, int levelIndex, out string reason)
        {
            reason = null;
            if (client == null || !client.Enabled) return true;
            if (Game.isSpeedrun() || Game.isEndless()) return true;
            if (!client.IsCampaignLevel(levelIndex)) return true;

            int zone = LevelSelector.zoneForLevel(levelIndex);
            int slot = LevelSelector.slotForLevel(levelIndex);
            if (slot == 9 && LevelSelector.skullsForZone(zone) < 8)
                reason = "needs 8 skulls";
            else if (slot == 10 && LevelSelector.tauntsForZone(zone) < 8)
                reason = "needs 8 taunts";
            else if (!client.IsUnlocked(levelIndex))
                reason = "unlock item not received";

            if (reason == null) return true;
            reason = $"level index {levelIndex} blocked ({reason})";
            return false;
        }
    }

    /// <summary>
    /// Blocks the escape-menu "next level" flow (Game.startLevel) before any
    /// transition starts. Blocking later (in changeLevel) would fade out and
    /// freeze the game waiting for a level that never loads.
    /// </summary>
    [HarmonyPatch(typeof(Game), "startLevel")]
    internal static class StartLevelPatch
    {
        private static bool Prefix(int levelIndex)
        {
            if (LevelGate.MayStart(Plugin.Client, levelIndex, out string reason)) return true;
            Plugin.Log.LogInfo("AP: " + reason);
            return false;
        }
    }

    /// <summary>
    /// Gates playLevel, the single funnel through which hub doors start levels.
    /// (The playSelected patch below proved unreliable on this old mono runtime;
    /// this one fires for every hub door regardless of how it was triggered.)
    /// </summary>
    [HarmonyPatch(typeof(LevelSelector), "playLevel")]
    internal static class PlayLevelPatch
    {
        private static readonly MethodInfo LockedAnimation =
            AccessTools.Method(typeof(LevelSelector), "lockedAnimation");

        private static bool Prefix(LevelSelector __instance, int level)
        {
            if (LevelGate.MayStart(Plugin.Client, level, out string reason))
            {
                Plugin.Log.LogInfo($"AP: hub door opens level index {level}");
                return true;
            }
            Plugin.Log.LogInfo("AP: " + reason);
            try { LockedAnimation.Invoke(__instance, null); } catch { }
            return false;
        }
    }

    /// <summary>
    /// Choke-point gate: every level start in the game (hub doors, escape-menu
    /// "next level", restarts) goes through Game.changeLevel. Last-resort backstop
    /// behind StartLevelPatch and the hub door patches; on a block it sends the
    /// player back to the hub scene instead of freezing on an empty level.
    /// </summary>
    [HarmonyPatch(typeof(Game), "changeLevel")]
    internal static class ChangeLevelPatch
    {
        private static bool Prefix(int levelIndex)
        {
            if (LevelGate.MayStart(Plugin.Client, levelIndex, out string reason))
            {
                Plugin.Log.LogInfo($"AP: entering level index {levelIndex}");
                return true;
            }
            Plugin.Log.LogInfo("AP: " + reason + " (changeLevel backstop, returning to hub)");
            UnityEngine.SceneManagement.SceneManager.LoadScene("LevelSelector");
            return false;
        }
    }

    /// <summary>
    /// Draws lock icons and a dark tint over hub slider slots whose AP unlock
    /// item has not been received yet. Runs after the vanilla selector OnGUI;
    /// the slider math mirrors LevelSelector.OnGUI (slots start at x=88 and
    /// advance by sliderOffsets; the vanilla boss lock sits at slot 9's offset).
    /// </summary>
    [HarmonyPatch(typeof(LevelSelector), "OnGUI")]
    internal static class HubLockOverlayPatch
    {
        private static readonly FieldInfo ZoneField =
            AccessTools.Field(typeof(LevelSelector), "zone");
        private static readonly FieldInfo SliderOffsetsField =
            AccessTools.Field(typeof(LevelSelector), "sliderOffsets");

        private static void Postfix(LevelSelector __instance)
        {
            if (Event.current.type != EventType.Repaint) return;
            ApClient client = Plugin.Client;
            if (client == null || !client.Enabled) return;
            if (LevelSelector.selectorEp != -1 || LevelSelector.selectorDlc != -1) return;
            if (Accounts.current == null || Accounts.current.introData < 3) return;

            int zone = (int)ZoneField.GetValue(__instance);
            int[] mapping = LevelSelector.levelMapping[zone];
            int[] sliderOffsets = (int[])SliderOffsetsField.GetValue(null);

            // x offset of the vanilla boss-lock icon (= slot 9's slot offset).
            const float bossLockOffset = 883f;

            SeumUI.stashAndReplaceMatrix(SeumUI.responsiveBottomCenter);
            try
            {
                float x = 88f;
                for (int i = 0; i < 11 && i < mapping.Length; i++)
                {
                    int gameIndex = mapping[i];
                    if (client.IsCampaignLevel(gameIndex) && !client.IsUnlocked(gameIndex))
                    {
                        Rect slotRect = UnityUtils.moveRect(LevelSelectorPsd.slider_slot_area_rect, x, 0f);
                        Color previous = GUI.color;
                        GUI.color = new Color(0f, 0f, 0f, 0.55f);
                        GUI.DrawTexture(slotRect, Texture2D.whiteTexture);
                        GUI.color = previous;
                        LevelSelectorPsd.draw_slider_lockBoss(x - bossLockOffset);
                    }
                    x += sliderOffsets[i];
                }
            }
            finally
            {
                SeumUI.unstashMatrix();
            }
        }
    }

    /// <summary>
    /// Replaces the campaign level-select gating with Archipelago unlocks:
    /// every floor slot is playable exactly when its unlock item was received.
    /// EP/DLC selectors and the elevator keep vanilla behaviour.
    /// </summary>
    [HarmonyPatch(typeof(LevelSelector), "playSelected")]
    internal static class PlaySelectedPatch
    {
        private static readonly MethodInfo PlayLevel =
            AccessTools.Method(typeof(LevelSelector), "playLevel");
        private static readonly MethodInfo LockedAnimation =
            AccessTools.Method(typeof(LevelSelector), "lockedAnimation");
        private static readonly MethodInfo CurrentlySelectedLevel =
            AccessTools.Method(typeof(LevelSelector), "currentlySelectedLevel");
        private static readonly FieldInfo SelectedSlot =
            AccessTools.Field(typeof(LevelSelector), "selectedSlot");
        private static readonly FieldInfo Zone =
            AccessTools.Field(typeof(LevelSelector), "zone");

        private static bool Prefix(LevelSelector __instance)
        {
            ApClient client = Plugin.Client;
            if (client == null || !client.Enabled) return true;

            // EP / DLC selectors: leave untouched.
            if (LevelSelector.selectorEp != -1 || LevelSelector.selectorDlc != -1) return true;

            int slot = (int)SelectedSlot.GetValue(__instance);
            if (slot == 11) return true; // elevator

            int level = (int)CurrentlySelectedLevel.Invoke(__instance, null);
            int zone = (int)Zone.GetValue(__instance);

            // The randomizer logic models these too: boss doors keep their
            // 8-skull requirement, taunt doors their 8-taunt requirement.
            bool sideRequirementMet = slot switch
            {
                9 => LevelSelector.skullsForZone(zone) >= 8,
                10 => LevelSelector.tauntsForZone(zone) >= 8,
                _ => true,
            };

            if (client.IsUnlocked(level) && sideRequirementMet)
            {
                Plugin.Log.LogInfo($"AP: playing level index {level} (slot {slot})");
                PlayLevel.Invoke(__instance, new object[] { level });
            }
            else
            {
                LockedAnimation.Invoke(__instance, null);
                client.NotifyLocked(level);
            }
            return false;
        }
    }
}
