// Added by Wubarrk on 2026-12-07: the "say" side of WorldRegionShader.API behind a server-owned switch (0.12.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;

namespace BetterContinents;

// ANOTHER MOD SAYS WHERE THE LOOKS GO, IF THE SERVER LETS IT.
//
// Better Continents decides by itself which shader look a place gets: the stretched rings on a plain stretched world, the layout's rings or the world's own regions on a world it
// shapes. WorldRegionShader.API has two calls with which another mod can say otherwise, SetRingScale and SetRegionSource. They are honoured only while the switch 'Allow Pole
// Shader Overrides' is on (owner, 2026-12-07: "Override toggle in config", "Server synced admin locked", "overide ships OFF!"):
//
//   - off by default: Better Continents decides;
//   - it is one of the settings the server owns (SettingsSchema.Synced, BcSync): on a client the entry holds the server's value while connected, so reading it here IS reading
//     the server's word. An admin changes it while the server runs, and every player follows at once;
//   - single player and the machine that runs the world go by their own config.
//
// A request made while the switch is off is kept, and applies the moment the switch comes on. Whoever asks is named in the log, once per request.
internal static class PoleShaderOverrides
{
  // Set by SettingsSchema ("Allow Pole Shader Overrides"); null in the offline tests unless they bind it.
  internal static ConfigEntry<bool>? Allowed;
  // Offline tests: this machine's own value, in place of the config entry.
  internal static Func<bool>? AllowedSource;
  private static bool Own => AllowedSource != null ? AllowedSource() : Allowed is { Value: true };

  /// <summary>Whether another mod's request is honoured now: the switch, which on a client holds the server's value (ServerSync).</summary>
  internal static bool Effective => Own;

  // ---- the requests ---------------------------------------------------------------------------------------------------------

  private static readonly List<(string Owner, float Scale)> scales = [];
  private static readonly List<(string Owner, Func<float, float, int> RegionAt, int Priority)> sources = [];
  private static readonly HashSet<string> said = [];

  /// <summary>The ring scale another mod asked for, when it is honoured and no region source is: the last caller's.</summary>
  internal static float? Scale
  {
    get
    {
      lock (scales)
        return scales.Count > 0 && sources.Count == 0 && Effective ? scales[scales.Count - 1].Scale : null;
    }
  }

  /// <summary>The region source another mod gave, when it is honoured: the one with the highest priority (the later one of two equal).</summary>
  internal static Func<float, float, int>? Source
  {
    get
    {
      lock (scales)
      {
        if (sources.Count == 0 || !Effective)
          return null;
        var best = sources[0];
        foreach (var s in sources)
          if (s.Priority >= best.Priority)
            best = s;
        return best.RegionAt;
      }
    }
  }

  internal static bool HasSource => Source != null;

  /// <summary>WorldRegionShader.API.SetRingScale. Returns whether the request is honoured now.</summary>
  internal static bool SetRingScale(string owner, float scale)
  {
    owner = string.IsNullOrWhiteSpace(owner) ? "(a mod that did not give its name)" : owner.Trim();
    bool withdraw = !(scale > 0f) || scale == 1f || float.IsInfinity(scale) || float.IsNaN(scale);
    var before = (Scale, Source);
    lock (scales)
    {
      scales.RemoveAll(s => s.Owner == owner);
      if (!withdraw)
        scales.Add((owner, scale));
    }
    Note(owner, withdraw ? "withdrew its ring scale" : $"asks for the looks' rings at {scale:0.####} times the game's");
    // Only when what is in force changed (a mod may repeat its request as often as it likes).
    if (before != (Scale, Source))
      PoleShaderSwap.ReloadAsked = true;
    return !withdraw && Effective;
  }

  /// <summary>WorldRegionShader.API.SetRegionSource. Returns whether the request is honoured now.</summary>
  internal static bool SetRegionSource(string owner, Func<float, float, int>? regionAt, int priority)
  {
    owner = string.IsNullOrWhiteSpace(owner) ? "(a mod that did not give its name)" : owner.Trim();
    var before = (Scale, Source);
    lock (scales)
    {
      sources.RemoveAll(s => s.Owner == owner);
      if (regionAt != null)
        sources.Add((owner, regionAt, priority));
    }
    Note(owner, regionAt == null ? "withdrew its region source" : $"gives a region for every place (priority {priority})");
    if (before != (Scale, Source))
      PoleShaderSwap.ReloadAsked = true;
    return regionAt != null && Effective;
  }

  private static void Note(string owner, string what)
  {
    bool on = Effective;
    string line = $"Pole shader override: {owner} {what}. " + (on
      ? "'Allow Pole Shader Overrides' is on, so it decides in place of Better Continents' own choice (with 'Pole Shader Swap (experimental)' on)."
      : "Kept, not applied: 'Allow Pole Shader Overrides' is off" + (BcSync.FromServer ? " (the server's setting)." : "."));
    lock (said)
      if (!said.Add(line))
        return;
    BetterContinents.Log(line);
  }

  /// <summary>For the log's line and WorldApi.Describe: who decides the looks when it is not Better Continents; "" otherwise.</summary>
  internal static string Describe()
  {
    lock (scales)
    {
      if (scales.Count == 0 && sources.Count == 0)
        return "";
      string who = string.Join(", ", sources.Select(s => s.Owner).Concat(scales.Select(s => s.Owner)).Distinct());
      return Effective
        ? $" The looks are decided by another mod's request ({who}): 'Allow Pole Shader Overrides' is on."
        : $" Another mod asked to decide the looks ({who}); not applied: 'Allow Pole Shader Overrides' is off.";
    }
  }

  /// <summary>The switch changed: in this machine's config, or the server's value arrived or changed (ServerSync writes it into the same entry).</summary>
  internal static void Changed()
  {
    lock (said) said.Clear();
    PoleShaderSwap.ReloadAsked = true;
    PoleOwners.Refresh();
  }

  internal static void ResetForTest()
  {
    lock (scales) { scales.Clear(); sources.Clear(); }
    lock (said) said.Clear();
    AllowedSource = null;
  }
}
