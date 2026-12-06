// Modified by Wubarrk on 2026-09-22 for Valheim 1.0.15 support (0.8.0), and on 2026-10-04 for the unifying refactor (0.10.0), and on 2026-10-06 for 16k worlds (0.10.3), and on 2026-10-07 for baked placements (0.10.4).

using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace BetterContinents;

public partial class BetterContinents
{
    // Changes to height, biome, forests, rivers etc. (this is the functional part of the mod)
    [HarmonyPatch(typeof(WorldGenerator))]
    public class WorldGeneratorPatch
    {
        private static readonly string[] TreePrefixes =
        [
                "FirTree",
                "Pinetree_01",
                "SwampTree2_darkland",
                "SwampTree1",
                "SwampTree2",
                "FirTree_small",
                "FirTree_small_dead",
                "HugeRoot1",
                "SwampTree2_log",
                "FirTree_oldLog",
                "vertical_web",
                "horizontal_web",
                "tunnel_web",
            ];

        private static int currentSeed;

        // Hardcoded gaps don't work well with the mod when often the whole world layout is changed.
        public static bool DisableGap(ref double __result)
        {
            __result = 1d;
            return false;
        }

        //private static Noise 
        [HarmonyPrefix, HarmonyPatch(nameof(WorldGenerator.Initialize))]
        private static void InitializePrefix(World world)
        {
            if (Settings.ShapesWorld && !world.m_menu && Settings.ForestFactorOverrideAllTrees && ZoneSystem.instance != null)
            {
                foreach (var v in ZoneSystem.instance.m_vegetation)
                {
                    if (TreePrefixes.Contains(v.m_prefab.name))
                    {
                        v.m_inForest = true;
                        v.m_forestTresholdMin = 0f;
                        v.m_forestTresholdMax = 1.15f;
                    }
                }
            }

            if (Settings.ShapesWorld)
            {
                currentSeed = world.m_seed;
                ApplyNoiseSettings();
            }
        }

        public static NoiseStack? BaseHeightNoise;

        public static void ApplyNoiseSettings()
        {
            BaseHeightNoise = new NoiseStack(Geometry.TotalSize, currentSeed, Settings.BaseHeightNoise);
        }

        // wx, wy are [-10500, 10500]
        // __result should be [0, 1]
        public static bool GetBaseHeightPrefixV3(ref float wx, ref float wy, ref float __result, float ___m_minMountainDistance)
        {
            __result = GetBaseHeightV3(wx, wy, ___m_minMountainDistance);
            return false;
        }

        // GetBaseHeightV3 on a world made since 0.10 with Heightmap Alpha (ImageMapFloat.HeightAlpha.Blend): the
        // heightmap's alpha blends its height with the game's own. Where the heightmap is opaque the prefix answers and
        // the game's formula is skipped; elsewhere the formula runs, and the postfix mixes in Better Continents' height
        // (x) by the alpha (y). A transparent pixel is the game's own terrain.
        public static bool GetBaseHeightPrefixV3Alpha(ref float wx, ref float wy, ref float __result, float ___m_minMountainDistance, out Vector2 __state)
        {
            var size = Geometry;
            float alpha = Settings.HeightmapAlphaAt(size.Normalize(wx), size.Normalize(wy));
            if (alpha <= 0f)
            {
                __state = Vector2.zero;
                return true;
            }
            __result = GetBaseHeightV3(wx, wy, ___m_minMountainDistance);
            __state = new Vector2(__result, alpha);
            return alpha < 1f;
        }
        public static void GetBaseHeightPostfixV3Alpha(ref float __result, Vector2 __state)
        {
            if (__state.y > 0f && __state.y < 1f)
                __result = Mathf.Lerp(__result, __state.x, __state.y);
        }
        public static bool GetBaseHeightPrefixV2(ref float wx, ref float wy, ref float __result, float ___m_offset0, float ___m_offset1, float ___m_minMountainDistance)
        {
            __result = GetBaseHeightV2(wx, wy, ___m_offset0, ___m_offset1, ___m_minMountainDistance);
            return false;
        }
        public static bool GetBaseHeightPrefixV1(ref float wx, ref float wy, ref float __result, float ___m_offset0, float ___m_offset1, float ___m_minMountainDistance)
        {
            __result = GetBaseHeightV1(wx, wy, ___m_offset0, ___m_offset1, ___m_minMountainDistance);
            return false;
        }


        public static float ComputeProceduralBiomeNoise(WorldGenerator instance, Heightmap.Biome biome, float wx, float wy, float smoothHeight)
        {
            if (biome == Heightmap.Biome.None)
            {
                var overrideBiome = Settings.GetBiomeOverride(Normalize(wx), Normalize(wy));
                biome = overrideBiome != Heightmap.Biome.None ? overrideBiome : instance.GetBiome(wx, wy);
            }

            if (biome == Heightmap.Biome.Mountain || biome == Heightmap.Biome.DeepNorth)
            {
                float scale = Settings.MountainNoise;
                if (scale <= 0.0001f)
                    return 0f;

                float altitudeFade = Mathf.Clamp01((smoothHeight - 30f) / 20f);
                if (altitudeFade <= 0f)
                    return 0f;

                double nx = (double)wx + 100000.0 + instance.m_offset3;
                double ny = (double)wy + 100000.0 + instance.m_offset3;

                float p1 = Mathf.PerlinNoise((float)(nx * 0.01), (float)(ny * 0.01));
                float p2 = Mathf.PerlinNoise((float)(nx * 0.02), (float)(ny * 0.02));
                float p3 = Mathf.PerlinNoise((float)(nx * 0.05), (float)(ny * 0.05));
                float p4 = Mathf.PerlinNoise((float)(nx * 0.1), (float)(ny * 0.1));

                float n5 = p1 * p2;
                n5 += p3 * p4 * n5 * 0.5f;

                float micro = Mathf.PerlinNoise((float)(nx * 0.1), (float)(ny * 0.1)) * 0.01f
                            + Mathf.PerlinNoise((float)(nx * 0.4), (float)(ny * 0.4)) * 0.003f;

                float tilt = instance.BaseHeightTilt(wx, wy);
                float ridgeTilt = Mathf.PerlinNoise((float)(nx * 0.2), (float)(ny * 0.2)) * 2f * tilt;

                return (0.2f * n5 + micro + ridgeTilt) * 200f * scale * altitudeFade;
            }
            else if (biome == Heightmap.Biome.Mistlands)
            {
                float scale = Settings.MistlandsNoise;
                if (scale <= 0.0001f)
                    return 0f;

                float altitudeFade = Mathf.Clamp01((smoothHeight - 10f) / 15f);
                if (altitudeFade <= 0f)
                    return 0f;

                double nx = (double)wx + 100000.0 + instance.m_offset4;
                double ny = (double)wy + 100000.0 + instance.m_offset4;

                float m1 = Mathf.PerlinNoise((float)(nx * 0.02 * 0.7), (float)(ny * 0.02 * 0.7))
                         * Mathf.PerlinNoise((float)(nx * 0.04 * 0.7), (float)(ny * 0.04 * 0.7));
                m1 += Mathf.PerlinNoise((float)(nx * 0.03 * 0.7), (float)(ny * 0.03 * 0.7))
                    * Mathf.PerlinNoise((float)(nx * 0.05 * 0.7), (float)(ny * 0.05 * 0.7))
                    * m1 * 0.5f;

                return 0.4f * Mathf.Pow(Mathf.Max(0f, m1), 1.5f) * 200f * scale * altitudeFade;
            }
            return 0f;
        }

#pragma warning disable IDE0060
        public static float GetBiomeHeightWithHeightPaint(float result, WorldGenerator __instance, Heightmap.Biome biome, ref Color mask, float wx, float wy)
        {
            Settings.ApplyPaintMap(wx, wy, biome, ref mask);
            var smoothHeight = __instance.GetBaseHeight(wx, wy, false) * 200f;
            return smoothHeight + ComputeProceduralBiomeNoise(__instance, biome, wx, wy, smoothHeight);
        }
        public static float GetBiomeHeightWithHeight(float result, WorldGenerator __instance, float wx, float wy)
        {
            var smoothHeight = __instance.GetBaseHeight(wx, wy, false) * 200f;
            var biome = Settings.GetBiomeOverride(Normalize(wx), Normalize(wy));
            if (biome == Heightmap.Biome.None)
                biome = __instance.GetBiome(wx, wy);
            return smoothHeight + ComputeProceduralBiomeNoise(__instance, biome, wx, wy, smoothHeight);
        }
#pragma warning restore IDE0060
        public static float GetBiomeHeightWithRoughPaint(float result, WorldGenerator __instance, Heightmap.Biome biome, ref Color mask, float wx, float wy)
        {
            var smoothHeight = __instance.GetBaseHeight(wx, wy, false) * 200f;
            Settings.ApplyPaintMap(wx, wy, biome, ref mask);
            return Settings.ApplyRoughmap(Normalize(wx), Normalize(wy), smoothHeight, result);
        }
        public static float GetBiomeHeightWithRough(float result, WorldGenerator __instance, ref Color mask, float wx, float wy)
        {
            var smoothHeight = __instance.GetBaseHeight(wx, wy, false) * 200f;
            return Settings.ApplyRoughmap(Normalize(wx), Normalize(wy), smoothHeight, result);
        }
        public static void GetBiomeHeightWithPaint(ref Color mask, Heightmap.Biome biome, float wx, float wy)
        {
            Settings.ApplyPaintMap(wx, wy, biome, ref mask);
        }

        // A new world's heights (HeightBeforeBiomeRules): the same as GetBiomeHeightWithHeight's and
        // GetBiomeHeightWithRough's, from postfixes that run before Expand World Data's, so its altitude rules apply over
        // them. Void ones writing __result: Harmony runs every void postfix before any that returns a value, whatever their
        // order says. Its paint, GetBiomeHeightWithPaint's, comes after Expand World Data's ground colours, as on an older
        // world, from a postfix ordered so (an older world's is after them by the order the patches were added).
        public static void GetBiomeHeightBeforeEwdWithHeight(WorldGenerator __instance, Heightmap.Biome biome, float wx, float wy, ref float __result)
        {
            var smoothHeight = __instance.GetBaseHeight(wx, wy, false) * 200f;
            __result = smoothHeight + ComputeProceduralBiomeNoise(__instance, biome, wx, wy, smoothHeight);
        }
        public static void GetBiomeHeightBeforeEwdWithRough(WorldGenerator __instance, float wx, float wy, ref float __result)
        {
            var smoothHeight = __instance.GetBaseHeight(wx, wy, false) * 200f;
            __result = Settings.ApplyRoughmap(Normalize(wx), Normalize(wy), smoothHeight, __result);
        }
        public static void GetBiomeHeightAfterEwdWithPaint(ref Color mask, Heightmap.Biome biome, float wx, float wy) =>
            Settings.ApplyPaintMap(wx, wy, biome, ref mask);

        public static void GetAshlandsHeight(ref Color mask, float wx, float wy)
        {
            Settings.ApplyPaintMap(wx, wy, Heightmap.Biome.AshLands, ref mask);
        }
        private static float GetBaseHeightV1(float wx, float wy, float ___m_offset0, float ___m_offset1, float ___m_minMountainDistance)
        {
            var size = Geometry;
            float distance = Utils.Length(wx, wy);

            // The base map x, y coordinates in 0..1 range
            float mapX = size.Normalize(wx);
            float mapY = size.Normalize(wy);

            wx *= Settings.GlobalScale;
            wy *= Settings.GlobalScale;

            float WarpScale = 0.001f * Settings.RidgeScale;

            float warpX = (Mathf.PerlinNoise(wx * WarpScale, wy * WarpScale) - 0.5f) * size.TotalRadius;
            float warpY = (Mathf.PerlinNoise(wx * WarpScale + 2f, wy * WarpScale + 3f) - 0.5f) * size.TotalRadius;

            wx += 100000f + ___m_offset0;
            wy += 100000f + ___m_offset1;

            float bigFeatureNoiseHeight = Mathf.PerlinNoise(wx * 0.002f * 0.5f, wy * 0.002f * 0.5f) * Mathf.PerlinNoise(wx * 0.003f * 0.5f, wy * 0.003f * 0.5f) * 1f;
            float bigFeatureHeight = Settings.ApplyHeightmap(mapX, mapY, bigFeatureNoiseHeight);
            float ridgeHeight = Mathf.PerlinNoise(warpX * 0.002f * 0.5f, warpY * 0.002f * 0.5f) * Mathf.PerlinNoise(warpX * 0.003f * 0.5f, warpY * 0.003f * 0.5f) * Settings.MaxRidgeHeight;

            // https://www.desmos.com/calculator/uq8wmu6dy7
            float SigmoidActivation(float x, float a, float b) => 1 / (1 + Mathf.Exp(a + b * x));
            float lerp = Settings.ShouldHeightMapOverrideAll
                ? 0
                : Mathf.Clamp01(SigmoidActivation(Mathf.PerlinNoise(wx * 0.005f - 10000, wy * 0.005f - 5000) - Settings.RidgeBlendSigmoidXOffset, 0, Settings.RidgeBlendSigmoidB));

            float finalHeight = 0f;

            float bigFeature = Mathf.Clamp01(Mathf.Lerp(bigFeatureHeight, ridgeHeight, lerp));
            const float SeaLevel = 0.05f;
            float ApplyMountains(float x, float n) => x * (1 - Mathf.Pow(1 - x, 1.2f + n * 0.8f)) + x * (1 - x);

            finalHeight += ApplyMountains(bigFeature - SeaLevel, Settings.MountainsAmount) + SeaLevel;

            finalHeight += Mathf.PerlinNoise(wx * 0.002f * 1f, wy * 0.002f * 1f) * Mathf.PerlinNoise(wx * 0.003f * 1f, wy * 0.003f * 1f) * finalHeight * 0.9f;

            finalHeight += Mathf.PerlinNoise(wx * 0.005f * 1f, wy * 0.005f * 1f) * Mathf.PerlinNoise(wx * 0.01f * 1f, wy * 0.01f * 1f) * 0.5f * finalHeight;

            finalHeight -= 0.07f;

            finalHeight += Settings.SeaLevelAdjustment;

            if (Settings.OceanChannelsEnabled && !Settings.ShouldHeightMapOverrideAll)
            {
                float v = Mathf.Abs(
                    Mathf.PerlinNoise(wx * 0.002f * 0.25f + 0.123f, wy * 0.002f * 0.25f + 0.15123f) -
                    Mathf.PerlinNoise(wx * 0.002f * 0.25f + 0.321f, wy * 0.002f * 0.25f + 0.231f));
                finalHeight *= 1f - (1f - Utils.LerpStep(0.02f, 0.12f, v)) *
                    Utils.SmoothStep(744f, 1000f, distance);
            }

            // Edge of the world
            finalHeight = size.DropOff(finalHeight, distance);
            if (distance < ___m_minMountainDistance && finalHeight > 0.28f && !Settings.ShouldHeightMapOverrideAll)
            {
                float t3 = Mathf.Clamp01((finalHeight - 0.28f) / 0.099999994f);
                finalHeight = Mathf.Lerp(Mathf.Lerp(0.28f, 0.38f, t3), finalHeight, Utils.LerpStep(___m_minMountainDistance - 400f, ___m_minMountainDistance, distance));
            }
            return finalHeight;
        }

        private static float GetBaseHeightV2(float wx, float wy, float ___m_offset0, float ___m_offset1, float ___m_minMountainDistance)
        {
            var size = Geometry;
            float distance = Utils.Length(wx, wy);

            // The base map x, y coordinates in 0..1 range
            float mapX = size.Normalize(wx);
            float mapY = size.Normalize(wy);

            wx *= Settings.GlobalScale;
            wy *= Settings.GlobalScale;

            float WarpScale = 0.001f * Settings.RidgeScale;

            float warpX = (Mathf.PerlinNoise(wx * WarpScale, wy * WarpScale) - 0.5f) * size.TotalRadius;
            float warpY = (Mathf.PerlinNoise(wx * WarpScale + 2f, wy * WarpScale + 3f) - 0.5f) * size.TotalRadius;

            wx += 100000f + ___m_offset0;
            wy += 100000f + ___m_offset1;

            float bigFeatureNoiseHeight = Mathf.PerlinNoise(wx * 0.002f * 0.5f, wy * 0.002f * 0.5f) * Mathf.PerlinNoise(wx * 0.003f * 0.5f, wy * 0.003f * 0.5f) * 1f;
            float bigFeatureHeight = Settings.ApplyHeightmap(mapX, mapY, bigFeatureNoiseHeight);
            float ridgeHeight = (Mathf.PerlinNoise(warpX * 0.002f * 0.5f, warpY * 0.002f * 0.5f) * Mathf.PerlinNoise(warpX * 0.003f * 0.5f, warpY * 0.003f * 0.5f)) * Settings.MaxRidgeHeight;

            // https://www.desmos.com/calculator/uq8wmu6dy7
            float SigmoidActivation(float x, float a, float b) => 1 / (1 + Mathf.Exp(a + b * x));
            float lerp = Mathf.Clamp01(SigmoidActivation(Mathf.PerlinNoise(wx * 0.005f - 10000, wy * 0.005f - 5000) - Settings.RidgeBlendSigmoidXOffset, 0, Settings.RidgeBlendSigmoidB));

            float bigFeature = Mathf.Clamp01(bigFeatureHeight + ridgeHeight * lerp);

            const float SeaLevel = 0.05f;
            float ApplyMountains(float x, float n) => x * (1 - Mathf.Pow(1 - x, 1.2f + n * 0.8f)) + x * (1 - x);

            float detailedFinalHeight = ApplyMountains(bigFeature - SeaLevel, Settings.MountainsAmount) + SeaLevel;

            // Finer height variation
            detailedFinalHeight += Mathf.PerlinNoise(wx * 0.002f * 1f, wy * 0.002f * 1f) * Mathf.PerlinNoise(wx * 0.003f * 1f, wy * 0.003f * 1f) * detailedFinalHeight * 0.9f;
            detailedFinalHeight += Mathf.PerlinNoise(wx * 0.005f * 1f, wy * 0.005f * 1f) * Mathf.PerlinNoise(wx * 0.01f * 1f, wy * 0.01f * 1f) * 0.5f * detailedFinalHeight;

            float finalHeight = Settings.ApplyFlatmap(mapX, mapY, bigFeatureHeight, detailedFinalHeight);

            finalHeight -= 0.07f;

            finalHeight += Settings.SeaLevelAdjustment;

            if (Settings.OceanChannelsEnabled)
            {
                float v = Mathf.Abs(
                    Mathf.PerlinNoise(wx * 0.002f * 0.25f + 0.123f, wy * 0.002f * 0.25f + 0.15123f) -
                    Mathf.PerlinNoise(wx * 0.002f * 0.25f + 0.321f, wy * 0.002f * 0.25f + 0.231f));
                finalHeight *= 1f - (1f - Utils.LerpStep(0.02f, 0.12f, v)) *
                    Utils.SmoothStep(744f, 1000f, distance);
            }

            // Edge of the world
            if (!Settings.DisableMapEdgeDropoff)
                finalHeight = size.DropOff(finalHeight, distance);

            // Avoid mountains in the center
            if (!Settings.MountainsAllowedAtCenter && distance < ___m_minMountainDistance && finalHeight > 0.28f)
            {
                float t3 = Mathf.Clamp01((finalHeight - 0.28f) / 0.099999994f);
                finalHeight = Mathf.Lerp(Mathf.Lerp(0.28f, 0.38f, t3), finalHeight, Utils.LerpStep(___m_minMountainDistance - 400f, ___m_minMountainDistance, distance));
            }
            return finalHeight;
        }

        private static float GetBaseHeightV3(float wx, float wy, float ___m_minMountainDistance)
        {
            var size = Geometry;
            float distance = Utils.Length(wx, wy);

            // The base map x, y coordinates in 0..1 range
            float mapX = size.Normalize(wx);
            float mapY = size.Normalize(wy);

            float baseHeight = Settings.ApplyHeightmap(mapX, mapY, 0f);
            float finalHeight = BaseHeightNoise?.Apply(wx, wy, baseHeight) ?? baseHeight;
            finalHeight -= 0.15f; // Resulting in about 30% water coverage by default
            finalHeight += Settings.SeaLevelAdjustment;

            // Edge of the world
            if (!Settings.DisableMapEdgeDropoff)
                finalHeight = size.DropOff(finalHeight, distance);

            // Avoid mountains in the center
            if (!Settings.MountainsAllowedAtCenter && distance < ___m_minMountainDistance && finalHeight > 0.28f)
            {
                float t3 = Mathf.Clamp01((finalHeight - 0.28f) / 0.099999994f);
                finalHeight = Mathf.Lerp(Mathf.Lerp(0.28f, 0.38f, t3), finalHeight, Utils.LerpStep(___m_minMountainDistance - 400f, ___m_minMountainDistance, distance));
            }
            return finalHeight;
        }

        public static bool GetBiomePrefix(float wx, float wy, ref Heightmap.Biome __result)
        {
            var result = Settings.GetBiomeOverride(Normalize(wx), Normalize(wy));
            if (result == Heightmap.Biome.None)
                return true;
            __result = result;
            return false;
        }

        // The upgrade overlay (BiomeOverlayStore): where BiomeUpgrade says the ground is not explored and the overlay's region holds the position, the land
        // biome the world has there becomes the overlay's. The sea, the Ashlands and the Deep North stay (the Wastes' own yaml keeps them too: expand_world_wastes.yaml).
        public static void GetBiomeOverlayPostfix(float wx, float wy, ref Heightmap.Biome __result)
        {
            try
            {
                var biome = __result;
                if (biome == Heightmap.Biome.None || biome == Heightmap.Biome.Ocean || biome == Heightmap.Biome.AshLands || biome == Heightmap.Biome.DeepNorth)
                    return;
                // The overlay's region and the gate are in real metres (BiomeApi, CoversPoint); the arguments are what Expand World Size's prefix left, real / stretch.
                float scale = BiomeUpgrade.Game.Runtime.CoordinateScale;
                if (BiomeOverlayStore.TryBiome(wx * scale, wy * scale, out var overlay))
                    __result = overlay;
            }
            catch (System.Exception)
            {
                // On a heightmap builder thread an exception hangs the game; the biome the world had stays.
            }
        }

        public static bool AddRiversPrefix(ref float __result, float h)
        {
            __result = h;
            return false;
        }

        public static void GetForestFactorPrefix(ref Vector3 pos)
        {
            pos *= Settings.ForestScale;
        }

        // Range: 0.145071 1.850145
        public static void GetForestFactorPostfix(Vector3 pos, ref float __result)
        {
            if (Settings.ForestScale != 1f)
                pos /= Settings.ForestScale;
            __result = Settings.ApplyForest(Normalize(pos.x), Normalize(pos.z), __result);
        }

        public static bool GetAshlandsOceanGradientPrefix(float x, float y, ref float __result)
        {
            // Ships take damage even with 0 heat, so the small subtraction is needed to turn zero to slightly negative.
            __result = Settings.ApplyHeatmap(Normalize(x), Normalize(y)) - 0.00001f;
            return false;
        }

        public static bool IsAshlandsPrefix(float x, float y, ref bool __result)
        {
            var heat = Settings.ApplyHeatmap(Normalize(x), Normalize(y));
            __result = heat > 0f;
            return false;
        }
        // Usually lava requires heat so this is a fallback solution when people are using biome map but no heat map. A new
        // world's Expand World Data lava biomes are hot too (EwdLavaBiomesHot), as its own world makes them.
        // Read the biome map directly rather than going back through WorldGenerator.GetBiome: vanilla GetBiome
        // calls IsAshlands itself, so asking it would re-enter this prefix with the same arguments forever. That
        // is a StackOverflowException, which .NET cannot catch - it takes the game down with no usable log.
        public static bool IsAshlandsFallbackPrefix(float x, float y, ref bool __result)
        {
            var biome = Settings.GetBiomeOverride(Normalize(x), Normalize(y));
            // None means "let the default generation decide" (same contract as GetBiomePrefix), and running the
            // original is how we honour that without re-entering ourselves.
            if (biome == Heightmap.Biome.None)
                return true;
            __result = biome == Heightmap.Biome.AshLands || (Settings.EwdLavaBiomesHot && EWD.IsLavaBiome(biome));
            return false;
        }

        // Deep North became a real biome in Valheim 1.0, and vanilla decides where it is with a hardcoded
        // geographic test. IsDeepnorth drives weather (EnvMan), snow cultivation (TerrainComp), stream
        // placement and vanilla's own GetBiome fallback, so without this a biome map that moves Deep North
        // gets its terrain but keeps the wrong weather and the wrong terrain-paint behaviour.
        public static bool IsDeepnorthPrefix(float x, float y, ref bool __result)
        {
            if (Settings.HasColdMap && Settings.ColdMapScale > 0f)
            {
                var cold = Settings.ApplyColdmap(Normalize(x), Normalize(y));
                __result = cold > 0f;
                return false;
            }
            var biome = Settings.GetBiomeOverride(Normalize(x), Normalize(y));
            if (biome == Heightmap.Biome.None)
                return true;
            __result = biome == Heightmap.Biome.DeepNorth;
            return false;
        }

        public static bool IsDeepnorthFallbackPrefix(float x, float y, ref bool __result)
        {
            var biome = Settings.GetBiomeOverride(Normalize(x), Normalize(y));
            if (biome == Heightmap.Biome.None)
                return true;
            __result = biome == Heightmap.Biome.DeepNorth;
            return false;
        }

        public static bool DeepNorthWaveFadePrefix(float wx, float wy, ref double __result)
        {
            if (!Settings.DeepNorthWater)
                return true;
            if (Settings.HasColdMap && Settings.ColdMapScale > 0f)
            {
                var cold = Settings.ApplyColdmap(Normalize(wx), Normalize(wy));
                __result = (double)Mathf.Clamp01(cold);
                return false;
            }
            if (Settings.HasBiomeMap)
            {
                var biome = Settings.GetBiomeOverride(Normalize(wx), Normalize(wy));
                if (biome == Heightmap.Biome.None && WorldGenerator.instance != null)
                    biome = WorldGenerator.instance.GetBiome(wx, wy);
                __result = (biome == Heightmap.Biome.DeepNorth) ? 1.0 : 0.0;
                return false;
            }
            return true;
        }
    }
}
