// Added by Wubarrk on 2026-12-06 for the snow and ash looks by region (0.11.2).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace BetterContinents;

// THE LOOKS BY REGION (experimental, part of the pole shader swap; setting "Pole Shader Regions").
//
// The game's shaders decide two looks by circles compiled into them: outside 12,000 m from (0, -4,000) the Deep North's (snow on trees, rocks and pieces whatever their height,
// the deep-snow ground, farmland not drawn as soil), and outside 11,987.5 m from (0, +4,000) the Ashlands' (no height snow on trees, the wear on build pieces). A world whose
// Deep North and Ashlands are painted has neither where those circles are. Moving the circles (PoleFixes.ShaderScale) cannot follow a painted map: a ring stays a ring.
//
// So the circles are taken out. PoleShaderSwap loads THREE copies of each shader (PoleRings): one whose rings are nowhere (given to every material of the game, as the swap always
// did, the ground included), one whose Deep North ring is everywhere, one whose Ashlands ring is everywhere. This class then gives the second or the third to what stands in the world's own Deep North
// or Ashlands, asked of WorldGenerator.IsDeepnorth and IsAshlands, which Better Continents has pointed at the world's cold map, heat map or biome map:
//
//   an object (a ZNetView of ZNetScene, or a Location's own static parts): each of its renderers whose material draws with one of the swapped shaders gets a CLONE of that
//     material with the region's copy as its shader. One clone per material and look, shared by every object that uses it, so batching within a look is as it was.
//   the ground: NEVER. The terrain shader's Deep North ring is taken out everywhere (the copy without rings) and no zone gets a region's copy. Tried and dropped on
//     2026-12-06, seen in a game: a zone is 64 m square with one material, so the ring could only be given zone by zone, and it turns the NEIGHBOURING biome's ground in such
//     a zone to bare brown earth, in squares along the border. Deep North ground itself is drawn as snow from its biome colour, with the ring or without it (the Glacier isle
//     inside the game's own circle shows it), so nothing is lost by leaving the ring out. The Ashlands has no ring in the terrain shader at all.
//
// No patch of the game is made for it: the objects are found by walking ZNetScene's instances twice a second (an object is looked at once, where it appeared; one that moves keeps
// its look), so a new object can show the plain look for up to half a second.
// Limits, all said in the setting's description: the edge is as sharp as the objects are; baked pieces
// (BakedDraw) and anything a mod draws itself keep the plain look; the water is not touched.
// On leaving (the swap off, the world left, the mode changed) every renderer gets its own materials back and the clones are destroyed, before PoleShaderSwap gives the game's
// shaders back.
internal static class PoleShaderRegions
{
  internal enum Look { None, Deep, Ash }

  /// <summary>The look of a place: the world's own Deep North, else its Ashlands, else none. Replaced by the offline tests.</summary>
  internal static Func<float, float, Look> LookAt = WorldLook;

  // 0.12.0: another mod's region source decides instead while the override is allowed (PoleShaderOverrides, WorldRegionShader.API.SetRegionSource).
  private static Look WorldLook(float x, float z)
  {
    if (PoleShaderOverrides.Source is { } source)
      return source(x, z) switch { 1 => Look.Deep, 2 => Look.Ash, _ => Look.None };
    return WorldGenerator.IsDeepnorth(x, z) ? Look.Deep : WorldGenerator.IsAshlands(x, z) ? Look.Ash : Look.None;
  }

  /// <summary>The look of a place from the two answers (pure): the Deep North's wins where a world says both.</summary>
  internal static Look LookOf(bool deepNorth, bool ashlands) => deepNorth ? Look.Deep : ashlands ? Look.Ash : Look.None;

  // ---- a border that reads as a natural one (owner, 2026-12-06: "the blockiness needs to be more natural") ------------------------------------------------------
  //
  // A painted map's border is a line of 12 m pixels, straight for long stretches, and a look given strictly by it ends on that line: every tree on one side snowed on, every
  // tree on the other not. So an object's look is NOT asked at its own point alone. The region is first blurred: the share of the points of an 18 m grid within 63 m of
  // the object that lie in the region, nearer points weighing more. Deep inside the share is 1, well outside 0, and across the border it rises over some 100 m, passing one
  // half on the painted line. That
  // share is then compared with a bar that a smooth noise moves up and down from place to place (features of about 40 m and 13 m), so the edge of the look wanders in and
  // out of the painted line in tongues and bays, and neighbouring objects agree with each other (no speckle). It is a function of the place alone: the same every time the
  // world is loaded, on every machine. Nothing changes away from a border.
  private const float CellSize = 18f;
  private const int CellReach = 3;
  private const float BlurRadius = CellSize * (CellReach + 0.5f);   // 63 m
  private const float BorderWander = 0.9f;   // how far the noise moves the bar from 0.5: 0 = the painted line exactly, 1 = the whole blurred band
  // The region asked at the centre of each 18 m cell met so far (cx, cz -> Look), so that the 25 points of neighbouring objects are asked of the world once.
  private static readonly Dictionary<long, Look> Cells = [];

  private static Look CellLook(int cx, int cz)
  {
    long key = ((long)cx << 32) ^ (uint)cz;
    if (Cells.TryGetValue(key, out var look))
      return look;
    if (Cells.Count > 400000)
      Cells.Clear();
    return Cells[key] = LookAt((cx + 0.5f) * CellSize, (cz + 0.5f) * CellSize);
  }

  /// <summary>The offline tests: forget what was asked (after LookAt was replaced).</summary>
  internal static void ForgetCells() => Cells.Clear();

  private static float Hash01(int x, int z)
  {
    unchecked
    {
      uint h = (uint)(x * 374761393 + z * 668265263);
      h = (h ^ (h >> 13)) * 1274126177u;
      h ^= h >> 16;
      return (h & 0xFFFFFF) / 16777215f;
    }
  }

  // Smooth value noise, 0 to 1 (pure: no engine call, so the tests run it).
  private static float Value(float x, float z)
  {
    int ix = (int)Math.Floor(x), iz = (int)Math.Floor(z);
    float fx = x - ix, fz = z - iz;
    fx = fx * fx * (3f - 2f * fx);
    fz = fz * fz * (3f - 2f * fz);
    float a = Hash01(ix, iz), b = Hash01(ix + 1, iz), c = Hash01(ix, iz + 1), d = Hash01(ix + 1, iz + 1);
    return (a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fz;
  }

  // Two sizes of feature mixed, then stretched about its middle: a plain mix sits near one half almost everywhere, and the edge would hardly leave the painted line.
  internal static float BorderNoise(float x, float z)
  {
    float n = 0.65f * Value(x / 40f, z / 40f) + 0.35f * Value(x / 13f + 31.7f, z / 13f - 12.3f);
    n = (n - 0.5f) * 1.9f + 0.5f;
    return n < 0f ? 0f : n > 1f ? 1f : n;
  }

  /// <summary>The look an OBJECT at this place gets: the region's, with the border softened and made to wander (see above). Equal to LookAt everywhere but within some
  /// 60 m of a border.</summary>
  internal static Look ObjectLook(float x, float z)
  {
    int cx = (int)Math.Floor(x / CellSize), cz = (int)Math.Floor(z / CellSize);
    float deep = 0f, ash = 0f, total = 0f;
    for (int dz = -CellReach; dz <= CellReach; dz++)
      for (int dx = -CellReach; dx <= CellReach; dx++)
      {
        // By the distance from the object itself to the cell's centre (not from the cell the object is in), so that the share changes smoothly as the place does.
        float ex = (cx + dx + 0.5f) * CellSize - x, ez = (cz + dz + 0.5f) * CellSize - z;
        float w = 1f - (float)Math.Sqrt(ex * ex + ez * ez) / BlurRadius;
        if (w <= 0f)
          continue;
        total += w;
        var look = CellLook(cx + dx, cz + dz);
        if (look == Look.Deep) deep += w;
        else if (look == Look.Ash) ash += w;
      }
    if (deep == 0f && ash == 0f)
      return Look.None;
    if (deep == total)
      return Look.Deep;
    if (ash == total)
      return Look.Ash;
    float bar = 0.5f + (0.5f - BorderNoise(x, z)) * BorderWander;
    float shareDeep = deep / total, shareAsh = ash / total;
    if (shareDeep >= shareAsh)
      return shareDeep > bar ? Look.Deep : shareAsh > bar ? Look.Ash : Look.None;
    return shareAsh > bar ? Look.Ash : shareDeep > bar ? Look.Deep : Look.None;
  }

  private sealed class Held(Renderer renderer, Material[] originals)
  {
    public readonly Renderer Renderer = renderer;
    public readonly Material[] Originals = originals;
  }

  // The clone of a material for a look, by the material's instance id and the look (CloneKey).
  private static readonly Dictionary<long, Material> Clones = [];
  private static long CloneKey(int materialId, Look look) => ((long)materialId << 2) | (long)(int)look;
  // Every renderer that was given clones, with the materials it had.
  private static readonly List<Held> HeldRenderers = [];
  // The objects looked at already (instance ids of ZNetViews): the set of the last pass, and the one being filled.
  private static HashSet<int> done = [], filling = [];
  private static readonly HashSet<int> DoneLocations = [];
  private static float nextPass, nextPrune, nextReport;
  private static int objectsDeep, objectsAsh, renderersChanged;
  private static string lastReport = "";

  internal static string State =>
    $"{objectsDeep} object(s) with the Deep North's look and {objectsAsh} with the Ashlands' ({renderersChanged} renderer(s) changed, {HeldRenderers.Count} held now, {Clones.Count} material clone(s)); "
    + "the ground keeps the copy without rings everywhere";

  /// <summary>Twice a second while the swap's region copies are loaded (PoleShaderSwap.TickWork, main thread).</summary>
  internal static void Tick(float now)
  {
    if (now < nextPass)
      return;
    nextPass = now + 0.5f;
    Objects();
    Locations();
    if (now >= nextPrune)
    {
      nextPrune = now + 20f;
      HeldRenderers.RemoveAll(h => h.Renderer == null);
      if (DoneLocations.Count > 4096)
        DoneLocations.Clear();   // looked at again; a renderer that has its clone already is left as it is
    }
    if (now >= nextReport)
    {
      nextReport = now + 30f;
      var report = State;
      if (report != lastReport && objectsDeep + objectsAsh > 0)
      {
        lastReport = report;
        BetterContinents.Log("Pole shader regions: " + report + ".");
      }
    }
  }

  // Every object of the scene that was not there at the last pass.
  private static void Objects()
  {
    var scene = ZNetScene.instance;
    if (scene == null)
      return;
    filling.Clear();
    foreach (var view in scene.m_instances.Values)
    {
      if (ReferenceEquals(view, null))
        continue;
      int id = view.GetInstanceID();
      filling.Add(id);
      if (done.Contains(id) || view == null)
        continue;
      var at = view.transform.position;
      var look = ObjectLook(at.x, at.z);
      if (look == Look.None)
        continue;
      if (Apply(view.gameObject, look) > 0)
      {
        if (look == Look.Deep) objectsDeep++; else objectsAsh++;
      }
    }
    (done, filling) = (filling, done);
  }

  // The static parts of the locations (their own renderers: the pieces with a ZNetView are objects of their own).
  private static void Locations()
  {
    foreach (var location in Location.s_allLocations)
    {
      if (location == null || !DoneLocations.Add(location.GetInstanceID()))
        continue;
      var at = location.transform.position;
      var look = ObjectLook(at.x, at.z);
      if (look == Look.None)
        continue;
      if (Apply(location.gameObject, look) > 0)
      {
        if (look == Look.Deep) objectsDeep++; else objectsAsh++;
      }
    }
  }

  /// <summary>Gives every renderer under `root` that draws with a swapped shader the clone of its material for `look`. Returns how many renderers changed.</summary>
  internal static int Apply(GameObject root, Look look)
  {
    int changed = 0;
    foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
    {
      if (renderer == null)
        continue;
      var materials = renderer.sharedMaterials;
      Material[]? originals = null;
      for (int i = 0; i < materials.Length; i++)
      {
        var material = materials[i];
        if (material == null)
          continue;
        var shader = material.shader;
        var name = PoleShaderSwap.TargetName(shader);
        if (name == null)
          continue;
        var variant = PoleShaderSwap.Variant(name, look);
        if (variant == null || shader == variant)
          continue;
        originals ??= (Material[])materials.Clone();
        materials[i] = Clone(material, look, variant);
      }
      if (originals == null)
        continue;
      renderer.sharedMaterials = materials;
      HeldRenderers.Add(new Held(renderer, originals));
      changed++;
    }
    renderersChanged += changed;
    return changed;
  }

  private static Material Clone(Material material, Look look, Shader variant)
  {
    long key = CloneKey(material.GetInstanceID(), look);
    if (Clones.TryGetValue(key, out var clone) && clone != null)
      return clone;
    // Every property, texture and keyword of the material; then the region's copy of its shader (same name, same properties: the values stay).
    clone = new Material(material) { name = material.name };
    clone.shader = variant;
    Clones[key] = clone;
    return clone;
  }

  /// <summary>Every renderer gets its own materials back, and the clones are destroyed. Called by PoleShaderSwap.Leave before it gives the game's shaders back (the ground's
  /// materials are given back there: they hold a copy like any other material).</summary>
  internal static void Leave()
  {
    int back = 0;
    foreach (var held in HeldRenderers)
      if (held.Renderer != null)
      {
        held.Renderer.sharedMaterials = held.Originals;
        back++;
      }
    int clones = Clones.Count;
    foreach (var clone in Clones.Values)
      if (clone != null)
        UnityEngine.Object.DestroyImmediate(clone);   // at once: PoleShaderSwap.Leave looks at every material that still holds a copy next
    if (HeldRenderers.Count > 0 || clones > 0)
      BetterContinents.Log($"Pole shader regions: off; {back.ToString(CultureInfo.InvariantCulture)} renderer(s) got their own materials back, {clones.ToString(CultureInfo.InvariantCulture)} material clone(s) destroyed (was: {State}).");
    HeldRenderers.Clear();
    Clones.Clear();
    done.Clear();
    filling.Clear();
    DoneLocations.Clear();
    Cells.Clear();
    nextPass = nextPrune = nextReport = 0f;
    objectsDeep = objectsAsh = renderersChanged = 0;
    lastReport = "";
  }
}
