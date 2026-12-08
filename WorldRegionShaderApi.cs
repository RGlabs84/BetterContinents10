// Added by Wubarrk on 2026-12-07: the ask side of WorldRegionShader.API, hosted by Better Continents (0.12.0). The proposal is docs/WORLD-REGION-SHADER-API.md.
// SPDX-License-Identifier: MIT

// Plain signatures for callers that bind by reflection: no nullable annotations in this file (a null shader in is a null shader out).
#nullable disable

using System;
using System.Collections.Generic;
using BetterContinents;
using UnityEngine;

namespace WorldRegionShader;

/// <summary>
/// What a mod asks about the shaders that draw the Deep North's snow look and the Ashlands' look. Valheim compiles those two rings into its shaders as numbers; Better Continents
/// can move them (copies of the shaders with other numbers) or take them out and give the looks object by object. A copy carries the game's own shader name, so a name cannot tell
/// a copy from the original: ask here.
///
/// Version 1 has the ASK side: identity (IsCopy, GameShader, CurrentFor), the state (Mode, RingScale, Changed) and the look of a place (RegionAt, GroundRegionAt); and the SAY
/// side behind a switch: SetRingScale and SetRegionSource are honoured only while 'Allow Pole Shader Overrides' is on, and on a server that switch is the server's
/// (OverridesAllowed). With it off, Better Continents decides the looks from the world's own rules, and a request is kept for the moment it comes on.
///
/// The full name, WorldRegionShader.API, is the contract, not the assembly: look the type up by name in the loaded assemblies. Plain types only. With the swap off, or on a
/// dedicated server, every query answers as if nothing were swapped. Everything that takes or returns a Unity object is for the main thread.
/// </summary>
public static class API
{
  public const int Version = 1;

  /// <summary>The plugin that hosts the API.</summary>
  public const string Host = "BetterContinents";

  /// <summary>"off", "scale 2" (the game's two rings, moved and resized by that number) or "regions" (no rings: each place has a region).</summary>
  public static string Mode => PoleShaderSwap.Mode;

  /// <summary>Raised on the main thread after copies were loaded or given back. A mod that caches materials or shaders reads them again.</summary>
  public static event Action Changed
  {
    add => PoleShaderSwap.Changed += value;
    remove => PoleShaderSwap.Changed -= value;
  }

  // ---- identity ---------------------------------------------------------------------------------------------------------------

  /// <summary>The game shader names the host covers on this machine now (empty while off).</summary>
  public static IReadOnlyList<string> CoveredShaders => PoleShaderSwap.CoveredNames;

  /// <summary>Whether this shader object is one of the host's copies.</summary>
  public static bool IsCopy(Shader shader) => shader != null && PoleShaderSwap.IsCopyId(shader.GetInstanceID());

  /// <summary>The game's own shader for a copy; the shader itself for anything else (also for a copy whose original is not loaded). Null stays null.</summary>
  public static Shader GameShader(Shader shader)
  {
    if (shader == null || !PoleShaderSwap.IsCopyId(shader.GetInstanceID()))
      return shader;
    var original = PoleShaderSwap.OriginalFor(shader.name);
    return original != null ? original : shader;
  }

  /// <summary>The copy that the game's materials draw with now for this game shader name; the game's own shader while off, or for a name that is not covered (null when that
  /// shader is not loaded).</summary>
  public static Shader CurrentFor(string gameShaderName)
  {
    if (string.IsNullOrEmpty(gameShaderName))
      return null;
    return PoleShaderSwap.Plain(gameShaderName) ?? PoleShaderSwap.OriginalFor(gameShaderName);
  }

  // ---- the look of a place ------------------------------------------------------------------------------------------------------

  /// <summary>A region is where one look applies: the Deep North's (snow), the Ashlands', or neither.</summary>
  public const int RegionNone = 0, RegionDeepNorth = 1, RegionAshlands = 2;

  /// <summary>How many times the game's the rings of the copies now loaded are. 1 while off (the game's own rings) and in the mode "regions" (no rings at all: ask RegionAt).</summary>
  public static float RingScale => PoleShaderSwap.LoadedScale;

  /// <summary>The look the GROUND's shader (Custom/Heightmap) draws at a real position now: by the game's rings while off, by the moved rings in a "scale" mode, and RegionNone
  /// everywhere in the mode "regions" (the ground keeps the copy without rings). Any thread.</summary>
  public static int GroundRegionAt(float x, float z)
  {
    bool covered = PoleShaderSwap.Loaded && PoleShaderSwap.Covers(PoleShaderSwap.TerrainShaderName);
    if (covered && PoleShaderSwap.LoadedRegions)
      return RegionNone;
    return ByRings(x, z, covered ? PoleShaderSwap.LoadedScale : 1f);
  }

  /// <summary>The look an OBJECT (a tree, a rock, a piece) gets at a real position now: in the mode "regions" the world's own Deep North and Ashlands, with the softened border
  /// the host draws; otherwise the rings, as GroundRegionAt. Main thread in the mode "regions".</summary>
  public static int RegionAt(float x, float z)
  {
    if (PoleShaderSwap.Loaded && PoleShaderSwap.LoadedRegions)
      return PoleShaderRegions.ObjectLook(x, z) switch
      {
        PoleShaderRegions.Look.Deep => RegionDeepNorth,
        PoleShaderRegions.Look.Ash => RegionAshlands,
        _ => RegionNone,
      };
    return ByRings(x, z, PoleShaderSwap.Loaded ? PoleShaderSwap.LoadedScale : 1f);
  }

  // ---- say (only while the server allows it) -------------------------------------------------------------------------------------

  /// <summary>Whether another mod's SetRingScale / SetRegionSource is honoured now: 'Allow Pole Shader Overrides', which on a client is the server's value (off when the server
  /// sent none). Listen to BetterContinents.WorldApi.Changed to hear it change.</summary>
  public static bool OverridesAllowed => PoleShaderOverrides.Effective;

  /// <summary>Asks for the looks' two rings at `scale` times the game's (a world your mod stretches). 1, 0 or less withdraws it. `owner` is your plugin's GUID: it names you
  /// in the log and keys the request. Returns whether the request is in force now (false while OverridesAllowed is false, or after a withdrawal): it is kept either way, and
  /// applies when the switch comes on. A region source always wins over a ring scale; of two ring scales the last caller's counts. Main thread.</summary>
  public static bool SetRingScale(string owner, float scale) => PoleShaderOverrides.SetRingScale(owner, scale);

  /// <summary>Says which look every place gets: `regionAt(x, z)` returns RegionNone, RegionDeepNorth or RegionAshlands for a real position in metres, and is called on the main
  /// thread. Null withdraws it. The highest `priority` wins. Returns whether it is in force now, as SetRingScale does. Main thread.</summary>
  public static bool SetRegionSource(string owner, Func<float, float, int> regionAt, int priority) => PoleShaderOverrides.SetRegionSource(owner, regionAt, priority);

  // The game's two rings as its shaders have them (12000 m from 4000 m south of the centre, and from 4000 m north of it), times a scale: the Deep North's wins where both say yes.
  private static int ByRings(float x, float z, float scale)
  {
    if (scale > 0f && scale != 1f)
    {
      x /= scale;
      z /= scale;
    }
    return SeaPatches.GameDeep(x, z) ? RegionDeepNorth : SeaPatches.GameAsh(x, z) ? RegionAshlands : RegionNone;
  }
}
