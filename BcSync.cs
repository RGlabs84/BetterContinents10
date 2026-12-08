// Added by Wubarrk on 2026-12-07: the studio's ServerSync in Better Continents (0.12.0): the version floor, the lock, and the settings the server owns.
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using ServerSync;

namespace BetterContinents;

// SERVER SYNC (studio rule 4; owner, 2026-12-07: "Server synced admin locked", "new floor 0.12.0", "ServerSync, mod required").
//
// libs-Tools\ServerSync.cs is compiled into the plugin (BetterContinents.csproj, <Compile Include>), never a private copy. It gives Better Continents three things:
//
//   THE FLOOR      ModRequired with MinimumRequiredVersion 0.12.0: a server refuses a player without Better Continents 0.12.0 or later, and a player with Better Continents is
//                  refused by a server without it. (ServerSync has no one-way mode: PEERINFO-HOLD-AND-SERVERSYNC-FACTS.md, "what required means".)
//   THE LOCK       'Lock Configuration' (on by default). While it is on, only the server's own config and the players in its adminlist.txt can change a synced setting; an
//                  admin changes one in their own game and it reaches the server and every player at once.
//   THE SETTINGS   SettingsSchema.Synced: the ones that decide something every player must see or feel the same way. On a client their config entries HOLD THE SERVER'S VALUES
//                  while connected (ServerSync writes them in and keeps the player's own for later), so every reader in the mod reads the server's value with no code of its own.
//
// Everything else stays each machine's own. A world's own settings are not config at all: they travel with the world at the join, as before.
// ServerSync's Harmony patches are applied once: BetterContinents.Awake's PatchAll applies its [HarmonyPatch] classes with the rest of the assembly, and ServerSync's own
// deferred pass then finds them there and does nothing (ServerSync.cs, VersionCheck.PatchServerSync).
internal static class BcSync
{
  /// <summary>The oldest Better Continents a 0.12.0 server or client accepts on the other side.</summary>
  internal const string Floor = "0.12.0";

  internal static ConfigSync? Sync;
  // Set by SettingsSchema ("Lock Configuration").
  internal static ConfigEntry<bool>? Lock;

  /// <summary>Awake, after the config is bound. Never called by the offline tests (ServerSync needs BepInEx's main-thread helper).</summary>
  internal static void Init()
  {
    Sync = new ConfigSync("BetterContinents") { DisplayName = ModInfo.Name, CurrentVersion = ModInfo.Version, MinimumRequiredVersion = Floor, ModRequired = true };
    if (Lock != null)
      Sync.AddLockingConfigEntry(Lock);
    foreach (var setting in SettingsSchema.Synced)
      setting.AddTo(Sync);
    Sync.SourceOfTruthChanged += _ => PoleOwners.Refresh();
    BetterContinents.Log($"Server sync: Better Continents {ModInfo.Version} is required on both sides (floor {Floor}); {SettingsSchema.Synced.Count} settings are the server's: {string.Join(", ", SettingsSchema.Synced.Select(s => s.Key))}. 'Lock Configuration' is {(Lock is { Value: false } ? "OFF: any player can change them" : "on: only the server's config and its admins change them")}.");
  }

  /// <summary>Whether the synced settings can only be changed by the server and its admins now.</summary>
  internal static bool Locked => Sync?.IsLocked ?? false;

  /// <summary>Whether this machine holds the server's values for the synced settings (a client that has received them).</summary>
  internal static bool FromServer => Sync is { IsSourceOfTruth: false };

  /// <summary>Whether ServerSync is writing the server's values into the config right now (a change handler then says nothing about "this game's config").</summary>
  internal static bool Receiving
  {
    get
    {
      try { return Sync != null && ConfigSync.ProcessingServerUpdate; }
      catch (Exception) { return false; }
    }
  }

  internal static IReadOnlyList<string> SyncedNames => SettingsSchema.Synced.Select(s => s.Key).ToArray();
}
