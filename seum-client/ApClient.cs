using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.MessageLog.Messages;
using Archipelago.MultiClient.Net.Models;
using Archipelago.MultiClient.Net.Packets;
using Newtonsoft.Json.Linq;

namespace SeumArchipelago
{
    /// <summary>
    /// Wraps the Archipelago session. Network callbacks arrive on a background
    /// thread; everything that touches game state is queued and runs on the
    /// main thread via <see cref="Tick"/> (called from Plugin.Update).
    /// </summary>
    public class ApClient
    {
        public volatile string StatusLine = "AP: connecting...";
        public volatile string ProgressLine = "";

        private ArchipelagoSession session;
        private readonly ConcurrentQueue<Action> mainThread = new ConcurrentQueue<Action>();

        // Set from slot data after login.
        private int[] levelGameIndices;          // AP position (1-based) -> game level index
        private Dictionary<int, int> gameIndexToPosition;
        private int goalGameIndex = -1;
        private long itemCodeBase;
        private long locationCodeBase;
        private bool beerCheckEnabled = true;
        private bool goldCheckEnabled;
        private HashSet<int> peakGameIndices = new HashSet<int>();

        // Location code offsets, mirroring the world's Locations.py.
        private const long BeerOffset = 1000;
        private const long GoldOffset = 2000;
        private const long PeakOffset = 3000;

        // Main-thread only.
        private readonly HashSet<int> unlockedGameIndices = new HashSet<int>();
        private readonly HashSet<long> pendingChecks = new HashSet<long>();
        private readonly HashSet<long> sentChecks = new HashSet<long>();
        private bool goalSent;
        private bool backfillDone;
        private int itemsReceived;

        public bool Enabled = true;

        // Game index of F1-1 Labyrinth: always playable, even before slot data arrives.
        private const int FirstLevelGameIndex = 61;

        public ApClient()
        {
            unlockedGameIndices.Add(FirstLevelGameIndex);
        }

        public void Connect(string hostAndPort, string slot, string password)
        {
            string host = hostAndPort;
            int port = 38281;
            int colon = hostAndPort.LastIndexOf(':');
            if (colon > 0 && int.TryParse(hostAndPort.Substring(colon + 1), out int parsed))
            {
                host = hostAndPort.Substring(0, colon);
                port = parsed;
            }

            Thread thread = new Thread(() => ConnectBlocking(host, port, slot, password))
            {
                IsBackground = true,
                Name = "ApConnect",
            };
            thread.Start();
        }

        private void ConnectBlocking(string host, int port, string slot, string password)
        {
            try
            {
                session = ArchipelagoSessionFactory.CreateSession(host, port);
                session.Socket.SocketClosed += reason =>
                    StatusLine = "AP: disconnected (" + reason + ") — restart the game to reconnect";
                session.Socket.ErrorReceived += (exception, message) =>
                {
                    if (exception is ThreadAbortException) return; // socket thread dying on game quit
                    Plugin.Log.LogError($"AP error: [{message}] {exception}");
                };

                session.Items.ItemReceived += helper =>
                {
                    long id = helper.PeekItem().ItemId;
                    helper.DequeueItem();
                    mainThread.Enqueue(() => ProcessItem(id));
                };

                // Item send feed. The server replays the room's PrintJSON history
                // right after login; skip that burst so the feed only shows live sends.
                DateTime historyCutoff = DateTime.UtcNow.AddSeconds(3);
                session.MessageLog.OnMessageReceived += message =>
                {
                    if (!(message is ItemSendLogMessage send) || DateTime.UtcNow < historyCutoff) return;
                    string text = $"{send.Sender.Alias} found {send.Item.ItemName} for {send.Receiver.Alias}";
                    UnityEngine.Color color = send.IsReceiverTheActivePlayer ? new UnityEngine.Color(0.45f, 1f, 0.45f)
                        : send.IsSenderTheActivePlayer ? new UnityEngine.Color(1f, 0.85f, 0.4f)
                        : new UnityEngine.Color(0.8f, 0.8f, 0.8f);
                    mainThread.Enqueue(() => Feed.Add(text, color));
                };

                LoginResult result = session.TryConnectAndLogin(
                    "SEUM Speedrunners from Hell",
                    slot,
                    ItemsHandlingFlags.AllItems,
                    new Version(0, 5, 0),
                    password: string.IsNullOrEmpty(password) ? null : password,
                    requestSlotData: true);

                if (result is LoginFailure failure)
                {
                    StatusLine = "AP: login failed — " + string.Join(", ", failure.Errors);
                    return;
                }

                ReadSlotData(((LoginSuccessful)result).SlotData);
                StatusLine = $"AP: connected as {slot}";
                mainThread.Enqueue(FlushPendingChecks);
            }
            catch (Exception e)
            {
                StatusLine = "AP: connection failed — " + e.Message;
                Plugin.Log.LogError(e);
            }
        }

        private void ReadSlotData(Dictionary<string, object> slotData)
        {
            levelGameIndices = ToIntArray(slotData["level_game_indices"]);
            goalGameIndex = ToInt(slotData["goal_game_index"]);
            itemCodeBase = ToInt(slotData["item_code_base"]);
            locationCodeBase = ToInt(slotData["location_code_base"]);

            // Optional keys (absent when the server runs an older world).
            if (slotData.TryGetValue("beer_check", out object beer))
                beerCheckEnabled = JToken.FromObject(beer).ToObject<bool>();
            if (slotData.TryGetValue("gold_check", out object gold))
                goldCheckEnabled = JToken.FromObject(gold).ToObject<bool>();
            if (slotData.TryGetValue("peak_game_indices", out object peaks))
                peakGameIndices = new HashSet<int>(ToIntArray(peaks));

            gameIndexToPosition = new Dictionary<int, int>();
            for (int i = 0; i < levelGameIndices.Length; i++)
                gameIndexToPosition[levelGameIndices[i]] = i + 1;

            mainThread.Enqueue(() =>
            {
                // The first level is always available without an item.
                unlockedGameIndices.Add(levelGameIndices[0]);
            });
        }

        private static int[] ToIntArray(object value) => ((JArray)JToken.FromObject(value)).ToObject<int[]>();
        private static int ToInt(object value) => JToken.FromObject(value).ToObject<int>();

        /// <summary>Called every frame from the Unity main thread.</summary>
        public void Tick()
        {
            while (mainThread.TryDequeue(out Action action))
            {
                try { action(); }
                catch (Exception e) { Plugin.Log.LogError(e); }
            }

            if (Enabled && !backfillDone && session != null && levelGameIndices != null
                && Accounts.current != null && Accounts.current.levels != null)
            {
                backfillDone = true;
                BackfillCompletedLevels();
            }
        }

        private void ProcessItem(long itemId)
        {
            long position = itemId - itemCodeBase;
            if (position >= 2 && position <= levelGameIndices.Length)
            {
                int gameIndex = levelGameIndices[position - 1];
                unlockedGameIndices.Add(gameIndex);
                itemsReceived++;
                Plugin.Log.LogInfo($"AP unlock received: level index {gameIndex}");
            }
            else
            {
                itemsReceived++; // filler
            }
            UpdateProgressLine();
        }

        private void UpdateProgressLine()
        {
            int total = levelGameIndices?.Length - 1 ?? 0;
            ProgressLine = $"AP: {itemsReceived} items, {unlockedGameIndices.Count - 1}/{total} level unlocks";
        }

        public bool IsUnlocked(int gameIndex)
        {
            return !Enabled || unlockedGameIndices.Contains(gameIndex);
        }

        /// <summary>Whether the level index belongs to the randomized campaign.</summary>
        public bool IsCampaignLevel(int gameIndex)
        {
            // Before slot data arrives we can't know the mapping; gate everything.
            return gameIndexToPosition == null || gameIndexToPosition.ContainsKey(gameIndex);
        }

        /// <summary>Queue a location check once per session (main thread).</summary>
        private void SendCheck(long locationId)
        {
            if (sentChecks.Add(locationId))
            {
                pendingChecks.Add(locationId);
                FlushPendingChecks();
            }
        }

        private long LevelLocationId(int gameIndex, long offset)
        {
            return gameIndexToPosition.TryGetValue(gameIndex, out int position)
                ? locationCodeBase + offset + position
                : -1;
        }

        /// <summary>Called from the finishRegularLevel Harmony postfix (main thread).</summary>
        public void OnLevelCompleted(int gameIndex, int skullTier)
        {
            if (!Enabled || levelGameIndices == null) return;

            // The game only counts a finish at silver (normal skull) time or
            // better; slower finishes get "TOO SLOW" and send no check.
            if (skullTier >= 1)
            {
                long id = LevelLocationId(gameIndex, 0); // silver check
                if (id >= 0) SendCheck(id);
            }
            if (goldCheckEnabled && skullTier >= 2)
            {
                long id = LevelLocationId(gameIndex, GoldOffset);
                if (id >= 0) SendCheck(id);
            }

            if (gameIndex == goalGameIndex && skullTier >= 1 && !goalSent)
            {
                goalSent = true;
                try
                {
                    session?.Socket.SendPacket(new StatusUpdatePacket { Status = ArchipelagoClientState.ClientGoal });
                    Plugin.Log.LogInfo("AP: goal sent! S(A)TAN is beaten.");
                }
                catch (Exception e) { Plugin.Log.LogError(e); }
            }
        }

        /// <summary>Called from the collectTaunt Harmony postfix (main thread).</summary>
        public void OnBeerCollected(int gameIndex)
        {
            if (!Enabled || !beerCheckEnabled || levelGameIndices == null) return;
            long id = LevelLocationId(gameIndex, BeerOffset);
            if (id >= 0) SendCheck(id);
        }

        /// <summary>Called from the Peak.activatePeek Harmony postfix (main thread).</summary>
        public void OnPeakActivated(int gameIndex)
        {
            if (!Enabled || levelGameIndices == null || !peakGameIndices.Contains(gameIndex)) return;
            long id = LevelLocationId(gameIndex, PeakOffset);
            if (id >= 0) SendCheck(id);
        }

        public void NotifyLocked(int gameIndex)
        {
            Plugin.Log.LogInfo($"AP: level {gameIndex} is still locked");
        }

        /// <summary>Re-send checks for progress already in the save file.</summary>
        private void BackfillCompletedLevels()
        {
            try
            {
                var missing = new HashSet<long>(session.Locations.AllMissingLocations);
                Action<long> backfill = id =>
                {
                    if (missing.Contains(id) && sentChecks.Add(id)) pendingChecks.Add(id);
                };
                foreach (KeyValuePair<int, int> pair in gameIndexToPosition)
                {
                    LevelData level = Accounts.current.levels[pair.Key];
                    if (level.skullWonTier >= 1) backfill(locationCodeBase + pair.Value);
                    if (beerCheckEnabled && level.tauntFound)
                        backfill(locationCodeBase + BeerOffset + pair.Value);
                    if (goldCheckEnabled && level.skullWonTier >= 2)
                        backfill(locationCodeBase + GoldOffset + pair.Value);
                    if (level.peakFound && peakGameIndices.Contains(pair.Key))
                        backfill(locationCodeBase + PeakOffset + pair.Value);
                }
                FlushPendingChecks();
            }
            catch (Exception e) { Plugin.Log.LogError(e); }
        }

        private void FlushPendingChecks()
        {
            if (session == null || pendingChecks.Count == 0) return;
            try
            {
                long[] ids = new List<long>(pendingChecks).ToArray();
                session.Locations.CompleteLocationChecks(ids);
                foreach (long id in ids) pendingChecks.Remove(id);
            }
            catch (Exception e) { Plugin.Log.LogError(e); }
        }

        public void Disconnect()
        {
            try { session?.Socket.DisconnectAsync(); } catch { }
        }
    }
}
