using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanRacer.LevelDesign.Editor
{
    /// <summary>
    /// Procedural 3D Level Builder for "Ocean Racer — Level 1: RACE TRACK (BEACH BEGINNER)" (Zone D only).
    /// Optimized for Unity 6 URP on Meta Quest 3 / PC VR.
    /// Accessible via Tools > Ocean Racer > Build Level 1 Race Track.
    /// </summary>
    public static class OceanRacerLevel1Builder
    {
        private const string RootName = "Level1_BeachRaceTrack";
        private const string GeneratedRoot = "Assets/OceanRacer_Level1/Generated";
        private const string MaterialsFolder = GeneratedRoot + "/Materials";
        private const string TexturesFolder = GeneratedRoot + "/Textures";
        private const string MeshesFolder = GeneratedRoot + "/Meshes";

        // Exact Palette Hex Codes
        private static readonly Color ColSandLight = Hex("#E8B86B");
        private static readonly Color ColSandWarm = Hex("#C9A87C");
        private static readonly Color ColOceanDeep = Hex("#2B7A9E");
        private static readonly Color ColOceanTurquoise = Hex("#288C8C");
        private static readonly Color ColRockWood = Hex("#5E564E");
        private static readonly Color ColAccentRed = Hex("#B83A2D");
        private static readonly Color ColFoliage = Hex("#27AE60");

        // Derived stylized accents harmonious with the palette
        private static readonly Color ColWoodLight = new Color(0.56f, 0.44f, 0.32f);
        private static readonly Color ColRope = new Color(0.82f, 0.72f, 0.50f);
        private static readonly Color ColTireRubber = new Color(0.16f, 0.17f, 0.19f);
        private static readonly Color ColWhiteCream = new Color(0.96f, 0.94f, 0.89f);
        private static readonly Color ColTrophyGold = new Color(0.95f, 0.76f, 0.20f);
        private static readonly Color ColGrassWarm = new Color(0.22f, 0.67f, 0.34f);

        private const float TrackWidth = 14.0f;
        private const float TrackHalfWidth = TrackWidth * 0.5f;
        private const float OceanLevel = 0.0f;

        private struct TrackSample
        {
            public Vector3 Position;
            public Vector3 Forward;
            public Vector3 Right;
            public Vector3 Up;
            public float Distance;
            public float NormalizedT;
            public float Curvature; // signed turn curvature for gentle VR banking
        }

        private class MaterialPalette
        {
            public Material TrackSand;
            public Material GroundSand;
            public Material Grass;
            public Material CliffRock;
            public Material Ocean;
            public Material WoodDark;
            public Material WoodLight;
            public Material Rope;
            public Material Tire;
            public Material RedMetal;
            public Material WhiteCream;
            public Material Foliage;
            public Material FoliageDark;
            public Material Checkered;
            public Material CheckeredLine;
            public Material Signboard;
            public Material TrophyGold;
            public Material LighthouseStripes;
            public Material LighthouseGlass;
            public Material Cloud;
            public Material Skybox;
        }

        private class MeshCache
        {
            public Mesh TireMesh;
            public Mesh BarrelMesh;
            public Mesh ConeMesh;
            public Mesh FacetedRockMesh;
            public Mesh PalmFrondMesh;
            public Mesh BushClusterMesh;
            public Mesh CloudPuffMesh;
        }

        [MenuItem("Tools/Ocean Racer/Build Level 1 Race Track", false, 10)]
        public static void BuildLevel1()
        {
            EnsureDirectories();
            EnsureRaceTags();

            // Clean previous build for fast iteration
            GameObject existing = GameObject.Find(RootName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            // Deterministic RNG so layout is clean and repeatable
            UnityEngine.Random.InitState(1042);

            MaterialPalette mats = CreateAndSaveMaterials();
            MeshCache meshes = CreateAndSaveSharedMeshes();

            // 1. Sample smooth beginner-friendly coastal track spline
            List<TrackSample> trackSamples = BuildTrackSplineSamples();

            // 2. Create clean scene hierarchy
            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Level 1 Race Track");

            Transform tTerrain = CreateGroup(root.transform, "01_Terrain_And_Ocean");
            Transform tTrack = CreateGroup(root.transform, "02_Track_Surface_And_Boundaries");
            Transform tGates = CreateGroup(root.transform, "03_Gates_And_Checkpoints");
            Transform tObstacles = CreateGroup(root.transform, "04_Obstacles_And_Props");
            Transform tLandmarks = CreateGroup(root.transform, "05_Landmarks_And_Foliage");
            Transform tLighting = CreateGroup(root.transform, "06_Lighting_And_Atmosphere");

            // Key landmark positions (placed outside fences with strong VR sightlines)
            Vector3 tallTowerPos = new Vector3(26f, 16.5f, 126f);
            Vector3 smallTowerPos = new Vector3(60f, 14.2f, 44f);
            Vector3 lighthousePos = new Vector3(148f, 10.5f, -54f);

            // 3. Build each section
            BuildTerrainAndOcean(tTerrain, trackSamples, mats, meshes, tallTowerPos, smallTowerPos, lighthousePos);
            BuildTrackSurfaceAndBoundaries(tTrack, trackSamples, mats, meshes);
            BuildGatesAndCheckpoints(tGates, trackSamples, mats, meshes);
            BuildObstaclesAndProps(tObstacles, trackSamples, mats, meshes);
            BuildLandmarksAndFoliage(tLandmarks, trackSamples, mats, meshes, tallTowerPos, smallTowerPos, lighthousePos);
            BuildLightingAndAtmosphere(tLighting, mats, meshes);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = root;
            float totalLength = trackSamples[trackSamples.Count - 1].Distance;
            Debug.Log($"[Ocean Racer] Built Level 1: RACE TRACK (BEACH BEGINNER) — Track length: {totalLength:F1}m (~{totalLength / 8.2f:F0}s at beginner VR Vespa pace).");
        }

        [MenuItem("Tools/Ocean Racer/Clear Level 1 Race Track", false, 11)]
        public static void ClearLevel1()
        {
            GameObject existing = GameObject.Find(RootName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
                Debug.Log("[Ocean Racer] Cleared Level1_BeachRaceTrack.");
            }
        }

        // =====================================================================
        // SPLINE GENERATION (WIDE, SWEEPING, VR-COMFORTABLE COASTAL TRACK)
        // =====================================================================

        private static List<TrackSample> BuildTrackSplineSamples()
        {
            // Sweeping point-to-point coastal plateau course (~740m total, ~675m Start-to-Finish)
            // Wide straightaways + 3 gentle sweeping turns, no hairpins, gentle elevation descent
            Vector3[] ctrl = new Vector3[]
            {
                new Vector3(-108f, 13.0f, -62f), // P0: Run-up behind Start
                new Vector3(-108f, 13.0f, -24f), // P1: RACE START straightaway
                new Vector3(-102f, 13.6f,  34f), // P2: Wide straight climbing gently
                new Vector3( -68f, 14.6f,  86f), // P3: Wide sweeping Turn 1 entry
                new Vector3(  -6f, 15.2f, 108f), // P4: CP1 on high coastal ridge
                new Vector3(  62f, 14.6f, 100f), // P5: Northern cliff sweeping curve
                new Vector3( 108f, 13.4f,  56f), // P6: Turn 2 outer apex
                new Vector3( 100f, 12.0f,  -4f), // P7: CP2 mid-track coastal straight
                new Vector3(  48f, 10.6f, -26f), // P8: Sweeping S-transition
                new Vector3(   2f,  9.6f, -22f), // P9: Mid-island straightaway
                new Vector3( -38f,  8.8f, -48f), // P10: Turn 3 wide left sweep
                new Vector3( -24f,  8.2f, -100f),// P11: CP3 lower coastal straight
                new Vector3(  40f,  7.6f, -120f),// P12: Southern cliff fast straight
                new Vector3( 102f,  7.2f, -104f),// P13: RACE FINISH straightaway
                new Vector3( 132f,  7.2f,  -92f) // P14: Safe post-finish run-off
            };

            const int samplesPerSeg = 22;
            var rawPoints = new List<Vector3>(ctrl.Length * samplesPerSeg);

            for (int i = 0; i < ctrl.Length - 1; i++)
            {
                Vector3 p0 = ctrl[Mathf.Max(i - 1, 0)];
                Vector3 p1 = ctrl[i];
                Vector3 p2 = ctrl[i + 1];
                Vector3 p3 = ctrl[Mathf.Min(i + 2, ctrl.Length - 1)];

                int steps = (i == ctrl.Length - 2) ? samplesPerSeg + 1 : samplesPerSeg;
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)samplesPerSeg;
                    rawPoints.Add(CatmullRom(p0, p1, p2, p3, t));
                }
            }

            // Compute arc length, tangents, curvature, and gentle VR banking (max 4.5 deg)
            var samples = new List<TrackSample>(rawPoints.Count);
            float accumDist = 0f;

            for (int i = 0; i < rawPoints.Count; i++)
            {
                if (i > 0) accumDist += Vector3.Distance(rawPoints[i - 1], rawPoints[i]);

                Vector3 prev = rawPoints[Mathf.Max(i - 1, 0)];
                Vector3 next = rawPoints[Mathf.Min(i + 1, rawPoints.Count - 1)];
                Vector3 forward = (next - prev).normalized;

                // Estimate horizontal signed curvature
                Vector3 fPrev = (rawPoints[i] - rawPoints[Mathf.Max(i - 2, 0)]);
                Vector3 fNext = (rawPoints[Mathf.Min(i + 2, rawPoints.Count - 1)] - rawPoints[i]);
                fPrev.y = 0f;
                fNext.y = 0f;
                float curvature = 0f;
                if (fPrev.sqrMagnitude > 0.001f && fNext.sqrMagnitude > 0.001f)
                {
                    float angle = Vector3.SignedAngle(fPrev.normalized, fNext.normalized, Vector3.up);
                    float segLen = Mathf.Max(1f, fPrev.magnitude + fNext.magnitude);
                    curvature = angle / segLen; // deg per meter
                }

                // Smooth gentle banking into turns for VR comfort (clamped to +/- 4 degrees)
                float bankDeg = Mathf.Clamp(-curvature * 3.0f, -4.0f, 4.0f);
                Vector3 flatRight = Vector3.Cross(Vector3.up, forward).normalized;
                Vector3 bankedRight = Quaternion.AngleAxis(bankDeg, forward) * flatRight;
                Vector3 bankedUp = Vector3.Cross(forward, bankedRight).normalized;

                samples.Add(new TrackSample
                {
                    Position = rawPoints[i],
                    Forward = forward,
                    Right = bankedRight,
                    Up = bankedUp,
                    Distance = accumDist,
                    Curvature = curvature
                });
            }

            float totalDist = Mathf.Max(1f, accumDist);
            for (int i = 0; i < samples.Count; i++)
            {
                TrackSample s = samples[i];
                s.NormalizedT = s.Distance / totalDist;
                samples[i] = s;
            }

            return samples;
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3
            );
        }

        private static TrackSample SampleAtNormalizedT(List<TrackSample> samples, float t)
        {
            t = Mathf.Clamp01(t);
            for (int i = 0; i < samples.Count - 1; i++)
            {
                if (samples[i + 1].NormalizedT >= t)
                {
                    float span = Mathf.Max(0.0001f, samples[i + 1].NormalizedT - samples[i].NormalizedT);
                    float localT = (t - samples[i].NormalizedT) / span;
                    TrackSample a = samples[i];
                    TrackSample b = samples[i + 1];
                    Vector3 fwd = Vector3.Slerp(a.Forward, b.Forward, localT).normalized;
                    Vector3 right = Vector3.Slerp(a.Right, b.Right, localT).normalized;
                    Vector3 up = Vector3.Cross(fwd, right).normalized;
                    return new TrackSample
                    {
                        Position = Vector3.Lerp(a.Position, b.Position, localT),
                        Forward = fwd,
                        Right = right,
                        Up = up,
                        Distance = Mathf.Lerp(a.Distance, b.Distance, localT),
                        NormalizedT = t,
                        Curvature = Mathf.Lerp(a.Curvature, b.Curvature, localT)
                    };
                }
            }
            return samples[samples.Count - 1];
        }

        private static void ClosestTrackPoint(List<TrackSample> samples, float x, float z, out float minDist, out float trackY)
        {
            minDist = float.MaxValue;
            trackY = 10f;
            for (int i = 0; i < samples.Count; i += 2)
            {
                Vector3 p = samples[i].Position;
                float dx = x - p.x;
                float dz = z - p.z;
                float d2 = dx * dx + dz * dz;
                if (d2 < minDist)
                {
                    minDist = d2;
                    trackY = p.y;
                }
            }
            minDist = Mathf.Sqrt(minDist);
        }

        // =====================================================================
        // 01. TERRAIN, COASTAL CLIFFS & SCENIC OCEAN
        // =====================================================================

        private static void BuildTerrainAndOcean(
            Transform parent,
            List<TrackSample> samples,
            MaterialPalette mats,
            MeshCache meshes,
            Vector3 tallTowerPos,
            Vector3 smallTowerPos,
            Vector3 lighthousePos)
        {
            // Sculpted Island Plateau Mesh with 3 submeshes: 0=Sand, 1=Grass, 2=Faceted Cliff Rock
            const int gridX = 112;
            const int gridZ = 104;
            const float minX = -185f, maxX = 210f;
            const float minZ = -190f, maxZ = 185f;

            float[,] heights = new float[gridX + 1, gridZ + 1];
            float[,] distField = new float[gridX + 1, gridZ + 1];

            for (int gz = 0; gz <= gridZ; gz++)
            {
                float vz = Mathf.Lerp(minZ, maxZ, gz / (float)gridZ);
                for (int gx = 0; gx <= gridX; gx++)
                {
                    float vx = Mathf.Lerp(minX, maxX, gx / (float)gridX);
                    ClosestTrackPoint(samples, vx, vz, out float distTrack, out float trackY);
                    distField[gx, gz] = distTrack;

                    // Distance to landmark hills so they sit on natural plateau/promontory ledges
                    float dTall = Vector2.Distance(new Vector2(vx, vz), new Vector2(tallTowerPos.x, tallTowerPos.z));
                    float dSmall = Vector2.Distance(new Vector2(vx, vz), new Vector2(smallTowerPos.x, smallTowerPos.z));
                    float dLight = Vector2.Distance(new Vector2(vx, vz), new Vector2(lighthousePos.x, lighthousePos.z));

                    float noise = Mathf.PerlinNoise(vx * 0.025f + 11.3f, vz * 0.025f + 5.7f);
                    float fineNoise = Mathf.PerlinNoise(vx * 0.07f + 3.1f, vz * 0.07f + 9.4f);

                    float plateauEdge = 32f + (noise - 0.5f) * 18f;
                    float h;

                    if (distTrack <= TrackHalfWidth + 2.6f)
                    {
                        // Smooth roadbed directly beneath track mesh (no poke-through)
                        h = trackY - 0.08f;
                    }
                    else if (distTrack <= plateauEdge)
                    {
                        float t = Mathf.InverseLerp(TrackHalfWidth + 2.6f, plateauEdge, distTrack);
                        float gentleMound = Mathf.Sin(t * Mathf.PI) * (1.2f + noise * 2.2f);
                        h = trackY - 0.08f + gentleMound;
                    }
                    else
                    {
                        // Steep stylized coastal cliffs dropping into the ocean
                        float cliffT = Mathf.Clamp01((distTrack - plateauEdge) / 22f);
                        float stepped = Mathf.SmoothStep(0f, 1f, cliffT);
                        // Slight stepped terrace look for cartoon cliff silhouette
                        stepped = Mathf.Lerp(stepped, Mathf.Floor(stepped * 4f) / 4f, 0.25f);
                        h = Mathf.Lerp(trackY + 0.4f, -4.5f, stepped) + (fineNoise - 0.5f) * 1.4f;
                    }

                    // Raise upper grassy hill for Tall Watchtower
                    if (dTall < 26f)
                    {
                        float hillT = Mathf.SmoothStep(1f, 0f, dTall / 26f);
                        h = Mathf.Max(h, Mathf.Lerp(h, tallTowerPos.y, hillT));
                    }

                    // Support mid-track Watchtower ledge
                    if (dSmall < 15f)
                    {
                        float hillT = Mathf.SmoothStep(1f, 0f, dSmall / 15f);
                        h = Mathf.Max(h, Mathf.Lerp(h, smallTowerPos.y, hillT));
                    }

                    // Rocky cliff promontory for Coastal Lighthouse
                    if (dLight < 28f)
                    {
                        float promT = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(9f, 28f, dLight));
                        float cliffTarget = lighthousePos.y + (fineNoise - 0.5f) * 0.6f;
                        h = Mathf.Max(h, Mathf.Lerp(-4.0f, cliffTarget, promT));
                    }

                    // Keep track corridor strictly clear of hill bleed
                    if (distTrack <= TrackHalfWidth + 2.2f)
                    {
                        h = trackY - 0.08f;
                    }

                    heights[gx, gz] = h;
                }
            }

            // Build faceted cliff / smooth plateau multi-submesh Island Mesh
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var subSand = new List<int>();
            var subGrass = new List<int>();
            var subRock = new List<int>();

            for (int gz = 0; gz < gridZ; gz++)
            {
                float z0 = Mathf.Lerp(minZ, maxZ, gz / (float)gridZ);
                float z1 = Mathf.Lerp(minZ, maxZ, (gz + 1) / (float)gridZ);
                for (int gx = 0; gx < gridX; gx++)
                {
                    float x0 = Mathf.Lerp(minX, maxX, gx / (float)gridX);
                    float x1 = Mathf.Lerp(minX, maxX, (gx + 1) / (float)gridX);

                    Vector3 v00 = new Vector3(x0, heights[gx, gz], z0);
                    Vector3 v10 = new Vector3(x1, heights[gx + 1, gz], z0);
                    Vector3 v01 = new Vector3(x0, heights[gx, gz + 1], z1);
                    Vector3 v11 = new Vector3(x1, heights[gx + 1, gz + 1], z1);

                    // Skip completely submerged deep cells to save triangles for Quest 3
                    if (v00.y < -3.8f && v10.y < -3.8f && v01.y < -3.8f && v11.y < -3.8f)
                        continue;

                    float avgDist = 0.25f * (distField[gx, gz] + distField[gx + 1, gz] + distField[gx, gz + 1] + distField[gx + 1, gz + 1]);

                    AddIslandTri(v00, v01, v11, avgDist, verts, uvs, subSand, subGrass, subRock);
                    AddIslandTri(v00, v11, v10, avgDist, verts, uvs, subSand, subGrass, subRock);
                }
            }

            Mesh islandMesh = new Mesh { name = "IslandPlateau_Mesh" };
            islandMesh.indexFormat = IndexFormat.UInt32;
            islandMesh.SetVertices(verts);
            islandMesh.SetUVs(0, uvs);
            islandMesh.subMeshCount = 3;
            islandMesh.SetTriangles(subSand, 0);
            islandMesh.SetTriangles(subGrass, 1);
            islandMesh.SetTriangles(subRock, 2);
            islandMesh.RecalculateNormals();
            islandMesh.RecalculateBounds();
            SaveMeshAsset(islandMesh, "IslandPlateau_Mesh.asset");

            GameObject islandGO = new GameObject("CoastalIsland_Plateau");
            islandGO.transform.SetParent(parent, false);
            islandGO.AddComponent<MeshFilter>().sharedMesh = islandMesh;
            MeshRenderer islandMR = islandGO.AddComponent<MeshRenderer>();
            islandMR.sharedMaterials = new[] { mats.GroundSand, mats.Grass, mats.CliffRock };
            islandGO.AddComponent<MeshCollider>().sharedMesh = islandMesh;
            MarkEnvironmentStatic(islandGO);

            // Stylized coastal cliff boulders & sea stacks around the island perimeter
            Transform cliffsGroup = CreateGroup(parent, "CoastalCliff_Boulders");
            for (int i = 0; i < samples.Count; i += 8)
            {
                TrackSample s = samples[i];
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 probe = s.Position + s.Right * (side * 40f);
                    ClosestTrackPoint(samples, probe.x, probe.z, out float d, out _);
                    if (d < 34f) continue;

                    // Place dramatic faceted cliff rock clusters along the outer cliff rim
                    GameObject rock = CreateMeshObject($"CliffRock_{i}_{side}", cliffsGroup, meshes.FacetedRockMesh, mats.CliffRock);
                    float scaleXZ = UnityEngine.Random.Range(6.5f, 13f);
                    float scaleY = UnityEngine.Random.Range(6.0f, 12f);
                    rock.transform.position = new Vector3(probe.x, UnityEngine.Random.Range(1.5f, 5.5f), probe.z);
                    rock.transform.rotation = Quaternion.Euler(
                        UnityEngine.Random.Range(-8f, 8f),
                        UnityEngine.Random.Range(0f, 360f),
                        UnityEngine.Random.Range(-8f, 8f));
                    rock.transform.localScale = new Vector3(scaleXZ, scaleY, scaleXZ * UnityEngine.Random.Range(0.75f, 1.25f));
                    rock.AddComponent<MeshCollider>().sharedMesh = meshes.FacetedRockMesh;
                    MarkEnvironmentStatic(rock);
                }
            }

            // Scenic Sea Stacks out in the surrounding ocean
            Vector3[] seaStacks = new[]
            {
                new Vector3(-185f, 1.5f,  95f),
                new Vector3(-165f, 1.0f, -125f),
                new Vector3(  10f, 2.0f,  195f),
                new Vector3( 195f, 2.5f,  125f),
                new Vector3( 215f, 1.5f,  -20f),
                new Vector3( 175f, 2.0f, -175f),
                new Vector3( -70f, 1.2f, -195f)
            };
            for (int i = 0; i < seaStacks.Length; i++)
            {
                GameObject stack = CreateMeshObject($"OceanSeaStack_{i + 1}", cliffsGroup, meshes.FacetedRockMesh, mats.CliffRock);
                stack.transform.position = seaStacks[i];
                stack.transform.rotation = Quaternion.Euler(0f, i * 53f, 0f);
                float r = UnityEngine.Random.Range(10f, 18f);
                stack.transform.localScale = new Vector3(r, UnityEngine.Random.Range(8f, 16f), r * 0.85f);
                MarkEnvironmentStatic(stack);
            }

            // Scenic Surrounding Ocean Plane (strictly outside/below the playable island cliffs)
            GameObject ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ocean.name = "ScenicOcean_Boundary";
            ocean.transform.SetParent(parent, false);
            ocean.transform.position = new Vector3(12f, OceanLevel, -5f);
            ocean.transform.localScale = new Vector3(220f, 1f, 220f); // 2200m x 2200m horizon ocean
            MeshRenderer oceanMR = ocean.GetComponent<MeshRenderer>();
            oceanMR.sharedMaterial = mats.Ocean;
            oceanMR.shadowCastingMode = ShadowCastingMode.Off;
            // Remove collider on scenic ocean or keep it non-interfering
            UnityEngine.Object.DestroyImmediate(ocean.GetComponent<Collider>());
            MarkEnvironmentStatic(ocean);
        }

        private static void AddIslandTri(
            Vector3 a, Vector3 b, Vector3 c, float avgDistToTrack,
            List<Vector3> verts, List<Vector2> uvs,
            List<int> subSand, List<int> subGrass, List<int> subRock)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            float avgY = (a.y + b.y + c.y) / 3f;

            int idx = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);

            uvs.Add(new Vector2(a.x * 0.08f, a.z * 0.08f));
            uvs.Add(new Vector2(b.x * 0.08f, b.z * 0.08f));
            uvs.Add(new Vector2(c.x * 0.08f, c.z * 0.08f));

            if (normal.y < 0.78f || avgY < 3.8f)
            {
                subRock.Add(idx);
                subRock.Add(idx + 1);
                subRock.Add(idx + 2);
            }
            else if (avgDistToTrack < TrackHalfWidth + 6.5f)
            {
                subSand.Add(idx);
                subSand.Add(idx + 1);
                subSand.Add(idx + 2);
            }
            else
            {
                subGrass.Add(idx);
                subGrass.Add(idx + 1);
                subGrass.Add(idx + 2);
            }
        }

        // =====================================================================
        // 02. TRACK SURFACE, POST-AND-ROPE FENCES & TIRE BARRIERS
        // =====================================================================

        private static void BuildTrackSurfaceAndBoundaries(
            Transform parent,
            List<TrackSample> samples,
            MaterialPalette mats,
            MeshCache meshes)
        {
            // 1. Continuous smooth sandy track ribbon mesh (zero bumpy seams for VR!)
            int count = samples.Count;
            Vector3[] verts = new Vector3[count * 2];
            Vector2[] uvs = new Vector2[count * 2];
            Vector3[] normals = new Vector3[count * 2];
            int[] tris = new int[(count - 1) * 6];

            for (int i = 0; i < count; i++)
            {
                TrackSample s = samples[i];
                Vector3 left = s.Position - s.Right * TrackHalfWidth + s.Up * 0.06f;
                Vector3 right = s.Position + s.Right * TrackHalfWidth + s.Up * 0.06f;

                verts[i * 2] = left;
                verts[i * 2 + 1] = right;
                normals[i * 2] = s.Up;
                normals[i * 2 + 1] = s.Up;

                float vCoord = s.Distance * 0.09f;
                uvs[i * 2] = new Vector2(0f, vCoord);
                uvs[i * 2 + 1] = new Vector2(1f, vCoord);

                if (i < count - 1)
                {
                    int tIdx = i * 6;
                    int vIdx = i * 2;
                    tris[tIdx] = vIdx;
                    tris[tIdx + 1] = vIdx + 2;
                    tris[tIdx + 2] = vIdx + 1;

                    tris[tIdx + 3] = vIdx + 1;
                    tris[tIdx + 4] = vIdx + 2;
                    tris[tIdx + 5] = vIdx + 3;
                }
            }

            Mesh trackMesh = new Mesh { name = "TrackSurface_Mesh" };
            trackMesh.vertices = verts;
            trackMesh.normals = normals;
            trackMesh.uv = uvs;
            trackMesh.triangles = tris;
            trackMesh.RecalculateBounds();
            SaveMeshAsset(trackMesh, "TrackSurface_Mesh.asset");

            GameObject trackGO = new GameObject("TrackSurface_SandyPath");
            trackGO.transform.SetParent(parent, false);
            trackGO.AddComponent<MeshFilter>().sharedMesh = trackMesh;
            MeshRenderer trackMR = trackGO.AddComponent<MeshRenderer>();
            trackMR.sharedMaterial = mats.TrackSand;
            // Smooth continuous MeshCollider (non-convex static track surface)
            MeshCollider trackCol = trackGO.AddComponent<MeshCollider>();
            trackCol.sharedMesh = trackMesh;
            MarkEnvironmentStatic(trackGO);

            // 2. Wooden Post-and-Rope Fences lining both sides of the track
            Transform fenceRoot = CreateGroup(parent, "WoodenPostAndRope_Fences");
            BuildFenceLine(fenceRoot, samples, -1, mats);
            BuildFenceLine(fenceRoot, samples, +1, mats);

            // End-cap tire & fence stoppers behind start and past finish so player stays on island
            BuildEndCapBarrier(fenceRoot, samples[1], -1f, mats, meshes, "Start_BackstopBarrier");
            BuildEndCapBarrier(fenceRoot, samples[samples.Count - 2], 1f, mats, meshes, "Finish_RunoffBarrier");

            // 3. Stacked Rubber Tire Barriers at the outer apex of sweeping turns
            Transform tireRoot = CreateGroup(parent, "TurnApex_TireBarriers");
            float[] apexTs = new[] { 0.16f, 0.21f, 0.37f, 0.43f, 0.65f, 0.71f, 0.85f };
            for (int a = 0; a < apexTs.Length; a++)
            {
                TrackSample s = SampleAtNormalizedT(samples, apexTs[a]);
                // Outer edge of turn is opposite the turn direction
                float outerSide = s.Curvature >= 0f ? -1f : 1f;
                for (int k = -1; k <= 1; k++)
                {
                    TrackSample ks = SampleAtNormalizedT(samples, apexTs[a] + k * 0.012f);
                    Vector3 pos = ks.Position + ks.Right * (outerSide * (TrackHalfWidth - 0.65f));
                    int stackHeight = (k == 0) ? 3 : 2;
                    CreateTireStack(tireRoot, $"ApexTireStack_{a}_{k + 1}", pos, stackHeight, mats, meshes);
                }
            }
        }

        private static void BuildFenceLine(Transform parent, List<TrackSample> samples, int side, MaterialPalette mats)
        {
            string sideName = side < 0 ? "Left" : "Right";
            Transform group = CreateGroup(parent, $"Fence_{sideName}");

            float fenceOffset = TrackHalfWidth + 0.55f;
            float postSpacing = 6.5f;
            float nextPostDist = 0f;
            var postTops = new List<Vector3>();
            var postBases = new List<Vector3>();

            // Build posts along the spline
            int postIdx = 0;
            for (int i = 0; i < samples.Count; i++)
            {
                TrackSample s = samples[i];
                if (s.Distance >= nextPostDist || i == samples.Count - 1)
                {
                    Vector3 basePos = s.Position + s.Right * (side * fenceOffset);
                    GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    post.name = $"FencePost_{sideName}_{postIdx++}";
                    post.transform.SetParent(group, false);
                    post.transform.position = basePos + Vector3.up * 0.65f;
                    post.transform.localScale = new Vector3(0.24f, 0.78f, 0.24f);
                    post.GetComponent<MeshRenderer>().sharedMaterial = mats.WoodDark;
                    UnityEngine.Object.DestroyImmediate(post.GetComponent<Collider>()); // replaced by smooth rail collider
                    MarkEnvironmentStatic(post);

                    postBases.Add(basePos);
                    postTops.Add(basePos + Vector3.up * 1.15f);
                    nextPostDist = s.Distance + postSpacing;
                }
            }

            // Connect consecutive posts with stylized rope rails (2 strands) + smooth solid barrier collider
            for (int i = 0; i < postTops.Count - 1; i++)
            {
                Vector3 aTop = postTops[i];
                Vector3 bTop = postTops[i + 1];
                CreateRopeSegment(group, $"RopeUpper_{sideName}_{i}", aTop, bTop, 0.08f, mats.Rope);
                CreateRopeSegment(group, $"RopeLower_{sideName}_{i}", aTop - Vector3.up * 0.45f, bTop - Vector3.up * 0.45f, 0.07f, mats.Rope);

                // Continuous solid BoxCollider along fence segment to smoothly keep Vespa on track
                Vector3 mid = (postBases[i] + postBases[i + 1]) * 0.5f + Vector3.up * 1.1f;
                Vector3 dir = postBases[i + 1] - postBases[i];
                float len = dir.magnitude;
                if (len > 0.1f)
                {
                    GameObject colObj = new GameObject($"FenceCollider_{sideName}_{i}");
                    colObj.transform.SetParent(group, false);
                    colObj.transform.position = mid;
                    colObj.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    BoxCollider bc = colObj.AddComponent<BoxCollider>();
                    bc.size = new Vector3(0.55f, 2.2f, len + 0.2f);
                    MarkEnvironmentStatic(colObj);
                }
            }
        }

        private static void CreateRopeSegment(Transform parent, string name, Vector3 a, Vector3 b, float thickness, Material mat)
        {
            Vector3 diff = b - a;
            float dist = diff.magnitude;
            if (dist < 0.05f) return;

            GameObject rope = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rope.name = name;
            rope.transform.SetParent(parent, false);
            rope.transform.position = (a + b) * 0.5f - Vector3.up * 0.08f; // slight relaxed rope sag feel
            rope.transform.up = diff.normalized;
            rope.transform.localScale = new Vector3(thickness, dist * 0.5f, thickness);
            rope.GetComponent<MeshRenderer>().sharedMaterial = mat;
            UnityEngine.Object.DestroyImmediate(rope.GetComponent<Collider>());
            MarkEnvironmentStatic(rope);
        }

        private static void BuildEndCapBarrier(Transform parent, TrackSample s, float dirSign, MaterialPalette mats, MeshCache meshes, string name)
        {
            Transform g = CreateGroup(parent, name);
            Vector3 center = s.Position + s.Forward * (dirSign * 2.5f);
            for (int k = -3; k <= 3; k++)
            {
                Vector3 pos = center + s.Right * (k * 2.1f);
                CreateTireStack(g, $"EndCapTire_{k + 3}", pos, 2, mats, meshes);
            }
            GameObject wall = new GameObject($"{name}_Collider");
            wall.transform.SetParent(g, false);
            wall.transform.position = center + Vector3.up * 1.4f;
            wall.transform.rotation = Quaternion.LookRotation(s.Forward, Vector3.up);
            BoxCollider bc = wall.AddComponent<BoxCollider>();
            bc.size = new Vector3(TrackWidth + 2f, 2.8f, 1.2f);
            MarkEnvironmentStatic(wall);
        }

        // =====================================================================
        // 03. GATES & CHECKPOINTS (START, CP1, CP2, CP3, FINISH)
        // =====================================================================

        private static void BuildGatesAndCheckpoints(
            Transform parent,
            List<TrackSample> samples,
            MaterialPalette mats,
            MeshCache meshes)
        {
            // RACE START Gate (~6% along spline, leaving clean grid run-up)
            TrackSample startS = SampleAtNormalizedT(samples, 0.06f);
            BuildRaceGate(parent, "RACE_START_Gate", "RACE START", "RaceStart", startS, mats, meshes,
                includeStartFinishLine: true, includeCheckeredFlags: true, includeTrophyAndCones: false, includeBanners: false);

            // Checkpoints CP1, CP2, CP3 spaced evenly between Start (0.06) and Finish (0.94)
            float[] cpTs = new[] { 0.28f, 0.50f, 0.72f };
            for (int i = 0; i < cpTs.Length; i++)
            {
                TrackSample cpS = SampleAtNormalizedT(samples, cpTs[i]);
                BuildRaceGate(parent, $"Checkpoint_CP{i + 1}", $"<< CP{i + 1} >>", "Checkpoint", cpS, mats, meshes,
                    includeStartFinishLine: false, includeCheckeredFlags: false, includeTrophyAndCones: false, includeBanners: true);
            }

            // RACE FINISH Gate (~94% along spline, leaving safe run-off)
            TrackSample finishS = SampleAtNormalizedT(samples, 0.94f);
            BuildRaceGate(parent, "RACE_FINISH_Gate", "RACE FINISH", "RaceFinish", finishS, mats, meshes,
                includeStartFinishLine: true, includeCheckeredFlags: true, includeTrophyAndCones: true, includeBanners: false);
        }

        private static void BuildRaceGate(
            Transform parent,
            string gateName,
            string signText,
            string triggerTag,
            TrackSample s,
            MaterialPalette mats,
            MeshCache meshes,
            bool includeStartFinishLine,
            bool includeCheckeredFlags,
            bool includeTrophyAndCones,
            bool includeBanners)
        {
            GameObject gate = new GameObject(gateName);
            gate.transform.SetParent(parent, false);
            gate.transform.position = s.Position;
            gate.transform.rotation = Quaternion.LookRotation(s.Forward, Vector3.up);

            float halfSpan = TrackHalfWidth + 0.6f;
            float postHeight = 6.8f;

            // Twin rustic wooden posts + angled support braces
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = side < 0 ? "Post_Left" : "Post_Right";
                post.transform.SetParent(gate.transform, false);
                post.transform.localPosition = new Vector3(side * halfSpan, postHeight * 0.5f, 0f);
                post.transform.localScale = new Vector3(0.65f, postHeight, 0.65f);
                post.GetComponent<MeshRenderer>().sharedMaterial = mats.WoodDark;
                MarkEnvironmentStatic(post);

                // Top wooden cap
                GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cap.name = "PostCap";
                cap.transform.SetParent(post.transform, false);
                cap.transform.localPosition = new Vector3(0f, 0.53f, 0f);
                cap.transform.localScale = new Vector3(1.25f, 0.06f, 1.25f);
                cap.GetComponent<MeshRenderer>().sharedMaterial = mats.WoodLight;
                UnityEngine.Object.DestroyImmediate(cap.GetComponent<Collider>());
                MarkEnvironmentStatic(cap);
            }

            // Wooden horizontal signboard beam
            GameObject signBoard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            signBoard.name = "Signboard_Plank";
            signBoard.transform.SetParent(gate.transform, false);
            signBoard.transform.localPosition = new Vector3(0f, postHeight - 1.1f, 0f);
            signBoard.transform.localScale = new Vector3(halfSpan * 2.08f, 1.65f, 0.38f);
            signBoard.GetComponent<MeshRenderer>().sharedMaterial = mats.Signboard;
            UnityEngine.Object.DestroyImmediate(signBoard.GetComponent<Collider>());
            MarkEnvironmentStatic(signBoard);

            // Crisp 3D Text on the front approach face of the signboard (single-sided so no bleed-through)
            CreateGateText(signBoard.transform, signText, new Vector3(0f, 0f, -0.54f), Quaternion.identity);

            // Checkered flags flanking Start / Finish posts
            if (includeCheckeredFlags)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    flag.name = side < 0 ? "CheckeredFlag_Left" : "CheckeredFlag_Right";
                    flag.transform.SetParent(gate.transform, false);
                    flag.transform.localPosition = new Vector3(side * (halfSpan - 1.15f), postHeight - 1.1f, -0.22f);
                    flag.transform.localScale = new Vector3(1.5f, 1.45f, 0.08f);
                    flag.GetComponent<MeshRenderer>().sharedMaterial = mats.Checkered;
                    UnityEngine.Object.DestroyImmediate(flag.GetComponent<Collider>());
                    MarkEnvironmentStatic(flag);
                }
            }

            // Hanging checkered & colored banners for Checkpoints
            if (includeBanners)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject banner = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    banner.name = side < 0 ? "HangingBanner_Left" : "HangingBanner_Right";
                    banner.transform.SetParent(gate.transform, false);
                    banner.transform.localPosition = new Vector3(side * (halfSpan - 0.9f), postHeight - 2.9f, 0f);
                    banner.transform.localScale = new Vector3(1.1f, 2.0f, 0.08f);
                    banner.GetComponent<MeshRenderer>().sharedMaterial = (side < 0) ? mats.Checkered : mats.RedMetal;
                    UnityEngine.Object.DestroyImmediate(banner.GetComponent<Collider>());
                    MarkEnvironmentStatic(banner);
                }
            }

            // Checkered Start / Finish Line Decal on the sand
            if (includeStartFinishLine)
            {
                GameObject lineDecal = GameObject.CreatePrimitive(PrimitiveType.Quad);
                lineDecal.name = "CheckeredLine_Decal";
                lineDecal.transform.SetParent(gate.transform, false);
                lineDecal.transform.localPosition = new Vector3(0f, 0.11f, 0f);
                lineDecal.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                lineDecal.transform.localScale = new Vector3(TrackWidth - 0.4f, 2.2f, 1f);
                MeshRenderer mr = lineDecal.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mats.CheckeredLine;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                UnityEngine.Object.DestroyImmediate(lineDecal.GetComponent<Collider>());
                MarkEnvironmentStatic(lineDecal);

                // Stacked tires & red metal barrels flanking Start & Finish gates
                CreateTireStack(gate.transform, "GateTires_Left", gate.transform.TransformPoint(new Vector3(-halfSpan + 0.9f, 0f, -1.6f)), 3, mats, meshes);
                CreateTireStack(gate.transform, "GateTires_Left2", gate.transform.TransformPoint(new Vector3(-halfSpan + 2.2f, 0f, -2.2f)), 2, mats, meshes);
                CreateOilDrum(gate.transform, "GateBarrel_Right1", gate.transform.TransformPoint(new Vector3(halfSpan - 0.9f, 0f, -1.5f)), mats, meshes);
                CreateOilDrum(gate.transform, "GateBarrel_Right2", gate.transform.TransformPoint(new Vector3(halfSpan - 1.9f, 0f, -2.1f)), mats, meshes);
            }

            // Traffic cones & small golden trophy on a wooden pedestal beside RACE FINISH gate
            if (includeTrophyAndCones)
            {
                CreateTrafficCone(gate.transform, "FinishCone_Left", gate.transform.TransformPoint(new Vector3(-halfSpan + 1.4f, 0f, 1.4f)), mats, meshes);
                CreateTrafficCone(gate.transform, "FinishCone_Right", gate.transform.TransformPoint(new Vector3(halfSpan - 1.4f, 0f, 1.4f)), mats, meshes);
                CreateTrafficCone(gate.transform, "FinishCone_OuterRight", gate.transform.TransformPoint(new Vector3(halfSpan + 1.8f, 0f, -0.8f)), mats, meshes);

                BuildTrophyPedestal(gate.transform, new Vector3(-halfSpan + 1.5f, 0f, -0.5f), mats);
            }

            // BoxCollider Trigger for Race Manager scripts
            GameObject triggerObj = new GameObject($"{gateName}_Trigger");
            triggerObj.transform.SetParent(gate.transform, false);
            triggerObj.transform.localPosition = new Vector3(0f, 3.0f, 0f);
            BoxCollider trigger = triggerObj.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(TrackWidth, 6.0f, 2.5f);
            if (TagExists(triggerTag))
            {
                triggerObj.tag = triggerTag;
            }
        }

        private static void CreateGateText(Transform board, string text, Vector3 localPos, Quaternion localRot)
        {
            GameObject txtGO = new GameObject("GateLabel");
            txtGO.transform.SetParent(board, false);
            txtGO.transform.localPosition = localPos;
            txtGO.transform.localRotation = localRot;
            // Counter-scale parent plank stretch so text proportions stay crisp
            Vector3 ps = board.localScale;
            txtGO.transform.localScale = new Vector3(1f / ps.x, 1f / ps.y, 1f / ps.z);

            TextMesh tm = txtGO.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 96;
            tm.characterSize = 0.115f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = ColWhiteCream;
            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtin != null)
            {
                tm.font = builtin;
                txtGO.GetComponent<MeshRenderer>().sharedMaterial = builtin.material;
            }
        }

        private static void BuildTrophyPedestal(Transform parent, Vector3 localPos, MaterialPalette mats)
        {
            GameObject ped = new GameObject("FinishTrophy_Pedestal");
            ped.transform.SetParent(parent, false);
            ped.transform.localPosition = localPos;

            // Wooden pedestal
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "WoodenPedestal";
            block.transform.SetParent(ped.transform, false);
            block.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            block.transform.localScale = new Vector3(0.95f, 1.1f, 0.95f);
            block.GetComponent<MeshRenderer>().sharedMaterial = mats.WoodLight;
            MarkEnvironmentStatic(block);

            // Trophy base
            GameObject tBase = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tBase.name = "TrophyBase";
            tBase.transform.SetParent(ped.transform, false);
            tBase.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            tBase.transform.localScale = new Vector3(0.45f, 0.12f, 0.45f);
            tBase.GetComponent<MeshRenderer>().sharedMaterial = mats.TrophyGold;
            UnityEngine.Object.DestroyImmediate(tBase.GetComponent<Collider>());
            MarkEnvironmentStatic(tBase);

            // Trophy stem
            GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stem.name = "TrophyStem";
            stem.transform.SetParent(ped.transform, false);
            stem.transform.localPosition = new Vector3(0f, 1.48f, 0f);
            stem.transform.localScale = new Vector3(0.14f, 0.25f, 0.14f);
            stem.GetComponent<MeshRenderer>().sharedMaterial = mats.TrophyGold;
            UnityEngine.Object.DestroyImmediate(stem.GetComponent<Collider>());
            MarkEnvironmentStatic(stem);

            // Trophy cup
            GameObject cup = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cup.name = "TrophyCup";
            cup.transform.SetParent(ped.transform, false);
            cup.transform.localPosition = new Vector3(0f, 1.85f, 0f);
            cup.transform.localScale = new Vector3(0.58f, 0.62f, 0.58f);
            cup.GetComponent<MeshRenderer>().sharedMaterial = mats.TrophyGold;
            UnityEngine.Object.DestroyImmediate(cup.GetComponent<Collider>());
            MarkEnvironmentStatic(cup);
        }

        // =====================================================================
        // 04. GAMEPLAY OBSTACLES & PROPS (BEGINNER-FRIENDLY ROCKS & OIL DRUMS)
        // =====================================================================

        private static void BuildObstaclesAndProps(
            Transform parent,
            List<TrackSample> samples,
            MaterialPalette mats,
            MeshCache meshes)
        {
            Transform rockGroup = CreateGroup(parent, "TrackObstacle_Rocks");
            Transform drumGroup = CreateGroup(parent, "Corner_RedOilDrums");

            // Small stationary stylized rocks on track — clearly visible & easy to steer around for beginners
            // Tuple: (normalizedT, lateralOffset from centerline, scale)
            (float t, float offset, float scale)[] trackRocks = new[]
            {
                (0.14f,  3.2f, 1.35f),
                (0.24f, -3.4f, 1.45f),
                (0.35f,  2.8f, 1.25f),
                (0.46f, -3.1f, 1.40f),
                (0.58f,  3.3f, 1.50f),
                (0.68f, -2.9f, 1.30f),
                (0.80f,  3.2f, 1.45f),
                (0.88f, -3.0f, 1.35f)
            };

            for (int i = 0; i < trackRocks.Length; i++)
            {
                TrackSample s = SampleAtNormalizedT(samples, trackRocks[i].t);
                Vector3 pos = s.Position + s.Right * trackRocks[i].offset + Vector3.up * 0.45f;
                GameObject rock = CreateMeshObject($"ObstacleRock_{i + 1}", rockGroup, meshes.FacetedRockMesh, mats.CliffRock);
                rock.transform.position = pos;
                rock.transform.rotation = Quaternion.Euler(0f, i * 47f, 0f);
                float sc = trackRocks[i].scale;
                rock.transform.localScale = new Vector3(sc * 1.15f, sc * 0.78f, sc);
                SphereCollider scCol = rock.AddComponent<SphereCollider>();
                scCol.radius = 0.82f;
                MarkEnvironmentStatic(rock);
            }

            // Red metal oil drums grouped near corners and checkpoints
            float[] drumTs = new[] { 0.18f, 0.29f, 0.40f, 0.51f, 0.66f, 0.73f, 0.84f };
            for (int i = 0; i < drumTs.Length; i++)
            {
                TrackSample s = SampleAtNormalizedT(samples, drumTs[i]);
                float side = (i % 2 == 0) ? 1f : -1f;
                Vector3 basePos = s.Position + s.Right * (side * (TrackHalfWidth - 1.15f));
                CreateOilDrum(drumGroup, $"CornerDrum_{i}_A", basePos, mats, meshes);
                CreateOilDrum(drumGroup, $"CornerDrum_{i}_B", basePos + s.Forward * 1.05f - s.Right * (side * 0.25f), mats, meshes);
                if (i % 2 == 0)
                {
                    CreateOilDrum(drumGroup, $"CornerDrum_{i}_C", basePos - s.Forward * 0.95f, mats, meshes);
                }
            }
        }

        // =====================================================================
        // 05. SCENIC LANDMARKS & TROPICAL FOLIAGE
        // =====================================================================

        private static void BuildLandmarksAndFoliage(
            Transform parent,
            List<TrackSample> samples,
            MaterialPalette mats,
            MeshCache meshes,
            Vector3 tallTowerPos,
            Vector3 smallTowerPos,
            Vector3 lighthousePos)
        {
            // 1. Tall Wooden Lifeguard/Watchtower on the upper hill overlooking Turn 1 / CP1
            BuildWatchtower(parent, "Watchtower_TallUpperHill", tallTowerPos, height: 9.5f, deckSize: 4.4f, yaw: 205f, mats);

            // 2. Smaller Wooden Watchtower mid-track overlooking Turn 2 / CP2
            BuildWatchtower(parent, "Watchtower_SmallMidTrack", smallTowerPos, height: 5.8f, deckSize: 3.4f, yaw: 135f, mats);

            // 3. Red-and-White Striped Stylized Coastal Lighthouse on rocky cliff near the water
            BuildCoastalLighthouse(parent, "CoastalLighthouse", lighthousePos, mats);

            // 4. Stylized Palm Trees & Tropical Bushes outside fences (strictly never blocking VR sightlines)
            Transform palmsGroup = CreateGroup(parent, "Stylized_PalmTrees");
            Transform bushesGroup = CreateGroup(parent, "Tropical_Bushes");

            int palmCount = 0;
            int bushCount = 0;

            for (int i = 6; i < samples.Count - 6; i += 9)
            {
                TrackSample s = samples[i];
                for (int side = -1; side <= 1; side += 2)
                {
                    // Place foliage well outside fence (13m-26m from track centerline)
                    float lateral = TrackHalfWidth + UnityEngine.Random.Range(6.5f, 19.0f);
                    Vector3 candidate = s.Position + s.Right * (side * lateral);

                    // Ensure never encroaching on another track leg or landmark
                    ClosestTrackPoint(samples, candidate.x, candidate.z, out float dTrack, out float trackY);
                    if (dTrack < TrackHalfWidth + 5.2f) continue;
                    if (Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(tallTowerPos.x, tallTowerPos.z)) < 10f) continue;
                    if (Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(smallTowerPos.x, smallTowerPos.z)) < 8f) continue;
                    if (Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(lighthousePos.x, lighthousePos.z)) < 12f) continue;

                    // Raycast down onto island terrain so palms/bushes sit flush on the ground
                    if (!SampleGroundHeight(candidate.x, candidate.z, out float groundY) || groundY < 4.5f)
                        continue;

                    Vector3 groundPos = new Vector3(candidate.x, groundY, candidate.z);

                    if ((i + (side > 0 ? 1 : 0)) % 2 == 0)
                    {
                        BuildPalmTree(palmsGroup, $"PalmTree_{++palmCount}", groundPos, UnityEngine.Random.Range(0.85f, 1.35f), mats, meshes);
                    }

                    // Cluster 1-2 tropical bushes around trees & rocks
                    for (int b = 0; b < 2; b++)
                    {
                        Vector2 jitter = UnityEngine.Random.insideUnitCircle * 3.8f;
                        if (SampleGroundHeight(candidate.x + jitter.x, candidate.z + jitter.y, out float bY) && bY > 4.2f)
                        {
                            ClosestTrackPoint(samples, candidate.x + jitter.x, candidate.z + jitter.y, out float dB, out _);
                            if (dB > TrackHalfWidth + 3.8f)
                            {
                                GameObject bush = CreateMeshObject($"TropicalBush_{++bushCount}", bushesGroup, meshes.BushClusterMesh,
                                    (bushCount % 2 == 0) ? mats.Foliage : mats.FoliageDark);
                                bush.transform.position = new Vector3(candidate.x + jitter.x, bY + 0.35f, candidate.z + jitter.y);
                                bush.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                                float bScale = UnityEngine.Random.Range(1.2f, 2.2f);
                                bush.transform.localScale = new Vector3(bScale, bScale * 0.78f, bScale);
                                MarkEnvironmentStatic(bush);
                            }
                        }
                    }
                }
            }
        }

        private static void BuildWatchtower(Transform parent, string name, Vector3 pos, float height, float deckSize, float yaw, MaterialPalette mats)
        {
            GameObject tower = new GameObject(name);
            tower.transform.SetParent(parent, false);
            tower.transform.position = pos;
            tower.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            float legOffset = deckSize * 0.42f;
            float deckY = height * 0.68f;

            // 4 slightly splayed wooden support legs
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    GameObject leg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    leg.name = "TowerLeg";
                    leg.transform.SetParent(tower.transform, false);
                    leg.transform.localPosition = new Vector3(sx * legOffset, deckY * 0.5f, sz * legOffset);
                    leg.transform.localRotation = Quaternion.Euler(sz * 4.5f, 0f, -sx * 4.5f);
                    leg.transform.localScale = new Vector3(0.32f, deckY + 0.6f, 0.32f);
                    leg.GetComponent<MeshRenderer>().sharedMaterial = mats.WoodDark;
                    MarkEnvironmentStatic(leg);
                }
            }

            // Cross braces on front & back
            for (int sz = -1; sz <= 1; sz += 2)
            {
                for (int d = -1; d <= 1; d += 2)
                {
                    GameObject brace = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    brace.name = "CrossBrace";
                    brace.transform.SetParent(tower.transform, false);
                    brace.transform.localPosition = new Vector3(0f, deckY * 0.48f, sz * legOffset);
                    brace.transform.localRotation = Quaternion.Euler(0f, 0f, d * 42f);
                    brace.transform.localScale = new Vector3(deckSize * 1.05f, 0.18f, 0.16f);
                    brace.GetComponent<MeshRenderer>().sharedMaterial = mats.WoodLight;
                    UnityEngine.Object.DestroyImmediate(brace.GetComponent<Collider>());
                    MarkEnvironmentStatic(brace);
                }
            }

            // Observation Deck floor
            GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "DeckPlatform";
            deck.transform.SetParent(tower.transform, false);
            deck.transform.localPosition = new Vector3(0f, deckY, 0f);
            deck.transform.localScale = new Vector3(deckSize, 0.35f, deckSize);
            deck.GetComponent<MeshRenderer>().sharedMaterial = mats.WoodLight;
            MarkEnvironmentStatic(deck);

            // Corner roof posts + railings
            float cabinH = height - deckY;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    GameObject rPost = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rPost.name = "CabinPost";
                    rPost.transform.SetParent(tower.transform, false);
                    rPost.transform.localPosition = new Vector3(sx * (deckSize * 0.45f), deckY + cabinH * 0.5f, sz * (deckSize * 0.45f));
                    rPost.transform.localScale = new Vector3(0.24f, cabinH, 0.24f);
                    rPost.GetComponent<MeshRenderer>().sharedMaterial = mats.WoodDark;
                    UnityEngine.Object.DestroyImmediate(rPost.GetComponent<Collider>());
                    MarkEnvironmentStatic(rPost);
                }
            }

            // 4 wooden safety railings
            for (int i = 0; i < 4; i++)
            {
                GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.name = "DeckRailing";
                rail.transform.SetParent(tower.transform, false);
                float angle = i * 90f;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                rail.transform.localPosition = dir * (deckSize * 0.45f) + Vector3.up * (deckY + 1.05f);
                rail.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
                rail.transform.localScale = new Vector3(deckSize * 0.92f, 0.22f, 0.16f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = mats.WoodLight;
                UnityEngine.Object.DestroyImmediate(rail.GetComponent<Collider>());
                MarkEnvironmentStatic(rail);
            }

            // Stylized hipped roof (pyramid)
            GameObject roof = CreateMeshObject("TowerRoof", tower.transform, CreatePyramidMesh(deckSize * 1.28f, 1.85f), mats.WoodDark);
            roof.transform.localPosition = new Vector3(0f, height - 0.1f, 0f);
            MarkEnvironmentStatic(roof);
        }

        private static void BuildCoastalLighthouse(Transform parent, string name, Vector3 pos, MaterialPalette mats)
        {
            GameObject lh = new GameObject(name);
            lh.transform.SetParent(parent, false);
            lh.transform.position = pos;

            // Stone foundation plinth
            GameObject plinth = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plinth.name = "StonePlinth";
            plinth.transform.SetParent(lh.transform, false);
            plinth.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            plinth.transform.localScale = new Vector3(7.2f, 1.4f, 7.2f);
            plinth.GetComponent<MeshRenderer>().sharedMaterial = mats.CliffRock;
            MarkEnvironmentStatic(plinth);

            // Tapered red-and-white striped tower body
            Mesh towerMesh = CreateTaperedCylinderMesh(3.1f, 2.0f, 16.5f, 12);
            SaveMeshAsset(towerMesh, "LighthouseTower_Mesh.asset");
            GameObject body = CreateMeshObject("StripedTowerBody", lh.transform, towerMesh, mats.LighthouseStripes);
            body.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            body.AddComponent<MeshCollider>().sharedMesh = towerMesh;
            MarkEnvironmentStatic(body);

            // Observation gallery ring
            GameObject gallery = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            gallery.name = "GalleryDeck";
            gallery.transform.SetParent(lh.transform, false);
            gallery.transform.localPosition = new Vector3(0f, 18.2f, 0f);
            gallery.transform.localScale = new Vector3(5.2f, 0.45f, 5.2f);
            gallery.GetComponent<MeshRenderer>().sharedMaterial = mats.WoodDark;
            MarkEnvironmentStatic(gallery);

            // Glowing lantern room
            GameObject lantern = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lantern.name = "LanternRoom";
            lantern.transform.SetParent(lh.transform, false);
            lantern.transform.localPosition = new Vector3(0f, 19.9f, 0f);
            lantern.transform.localScale = new Vector3(3.2f, 1.35f, 3.2f);
            lantern.GetComponent<MeshRenderer>().sharedMaterial = mats.LighthouseGlass;
            UnityEngine.Object.DestroyImmediate(lantern.GetComponent<Collider>());
            MarkEnvironmentStatic(lantern);

            // Conical Red Roof Cap
            Mesh roofMesh = CreateTaperedCylinderMesh(2.55f, 0.12f, 3.2f, 12);
            SaveMeshAsset(roofMesh, "LighthouseRoof_Mesh.asset");
            GameObject roof = CreateMeshObject("LighthouseCap", lh.transform, roofMesh, mats.RedMetal);
            roof.transform.localPosition = new Vector3(0f, 21.1f, 0f);
            MarkEnvironmentStatic(roof);
        }

        private static void BuildPalmTree(Transform parent, string name, Vector3 pos, float scale, MaterialPalette mats, MeshCache meshes)
        {
            GameObject palm = new GameObject(name);
            palm.transform.SetParent(parent, false);
            palm.transform.position = pos;
            palm.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            palm.transform.localScale = Vector3.one * scale;

            // Gently curved segmented trunk
            Vector3 segPos = Vector3.zero;
            float lean = UnityEngine.Random.Range(0.18f, 0.36f);
            for (int s = 0; s < 5; s++)
            {
                float t = s / 4f;
                GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                seg.name = $"TrunkSeg_{s}";
                seg.transform.SetParent(palm.transform, false);
                float radius = Mathf.Lerp(0.42f, 0.22f, t);
                seg.transform.localPosition = segPos + new Vector3(lean * s * 0.45f, 0.9f, 0f);
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, -lean * (s + 1) * 10f);
                seg.transform.localScale = new Vector3(radius * 2f, 1.05f, radius * 2f);
                seg.GetComponent<MeshRenderer>().sharedMaterial = mats.WoodLight;
                UnityEngine.Object.DestroyImmediate(seg.GetComponent<Collider>());
                MarkEnvironmentStatic(seg);
                segPos += new Vector3(lean * 0.45f, 1.75f, 0f);
            }

            // Crown of 7 arched stylized palm fronds
            Vector3 crownPos = segPos + new Vector3(lean * 0.8f, 0.15f, 0f);
            for (int f = 0; f < 7; f++)
            {
                float yaw = f * (360f / 7f) + UnityEngine.Random.Range(-10f, 10f);
                GameObject frond = CreateMeshObject($"PalmFrond_{f}", palm.transform, meshes.PalmFrondMesh, mats.Foliage);
                frond.transform.localPosition = crownPos;
                frond.transform.localRotation = Quaternion.Euler(UnityEngine.Random.Range(8f, 22f), yaw, 0f);
                MarkEnvironmentStatic(frond);
            }
        }

        // =====================================================================
        // 06. LIGHTING, PROCEDURAL SKYBOX & STYLIZED CLOUDS (QUEST 3 OPTIMIZED)
        // =====================================================================

        private static void BuildLightingAndAtmosphere(Transform parent, MaterialPalette mats, MeshCache meshes)
        {
            // Disable any pre-existing Directional Lights in the scene so Quest 3 renders strictly ONE Sun light
            Light[] existingLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (Light l in existingLights)
            {
                if (l.type == LightType.Directional && !l.transform.IsChildOf(parent))
                {
                    l.gameObject.SetActive(false);
                }
            }

            // Single Warm Golden Tropical Afternoon Directional Sun Light
            GameObject sunGO = new GameObject("TropicalSun_DirectionalLight");
            sunGO.transform.SetParent(parent, false);
            sunGO.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
            Light sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.94f, 0.82f); // warm golden afternoon sunlight
            sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.72f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;

            // Stylized Procedural Skybox & Tropical Trilight Ambient
            RenderSettings.skybox = mats.Skybox;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.76f, 0.96f);
            RenderSettings.ambientEquatorColor = new Color(0.86f, 0.84f, 0.72f);
            RenderSettings.ambientGroundColor = new Color(0.46f, 0.42f, 0.36f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.68f, 0.87f, 0.96f);
            RenderSettings.fogStartDistance = 260f;
            RenderSettings.fogEndDistance = 980f;

            // Fluffy stylized mid-poly tropical clouds ringing the distant sky
            Transform cloudGroup = CreateGroup(parent, "Stylized_FluffyClouds");
            for (int c = 0; c < 14; c++)
            {
                float angle = (c / 14f) * Mathf.PI * 2f + 0.25f;
                float radius = UnityEngine.Random.Range(240f, 380f);
                Vector3 pos = new Vector3(Mathf.Cos(angle) * radius, UnityEngine.Random.Range(68f, 110f), Mathf.Sin(angle) * radius);

                GameObject cloud = CreateMeshObject($"StylizedCloud_{c + 1}", cloudGroup, meshes.CloudPuffMesh, mats.Cloud);
                cloud.transform.position = pos;
                cloud.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                float s = UnityEngine.Random.Range(12f, 22f);
                cloud.transform.localScale = new Vector3(s * 1.6f, s * 0.75f, s);
                MeshRenderer mr = cloud.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                MarkEnvironmentStatic(cloud);
            }
        }

        // =====================================================================
        // PROP HELPERS (TIRE STACKS, OIL DRUMS, TRAFFIC CONES)
        // =====================================================================

        private static void CreateTireStack(Transform parent, string name, Vector3 groundPos, int count, MaterialPalette mats, MeshCache meshes)
        {
            GameObject stack = new GameObject(name);
            stack.transform.SetParent(parent, false);
            stack.transform.position = groundPos;

            float tireHeight = 0.42f;
            for (int i = 0; i < count; i++)
            {
                GameObject tire = CreateMeshObject($"Tire_{i}", stack.transform, meshes.TireMesh, mats.Tire);
                tire.transform.localPosition = new Vector3(
                    UnityEngine.Random.Range(-0.04f, 0.04f),
                    0.22f + i * tireHeight,
                    UnityEngine.Random.Range(-0.04f, 0.04f));
                MarkEnvironmentStatic(tire);
            }

            CapsuleCollider col = stack.AddComponent<CapsuleCollider>();
            col.radius = 0.62f;
            col.height = count * tireHeight + 0.3f;
            col.center = new Vector3(0f, col.height * 0.5f, 0f);
            MarkEnvironmentStatic(stack);
        }

        private static void CreateOilDrum(Transform parent, string name, Vector3 groundPos, MaterialPalette mats, MeshCache meshes)
        {
            GameObject drum = CreateMeshObject(name, parent, meshes.BarrelMesh, mats.RedMetal);
            drum.transform.position = groundPos + Vector3.up * 0.58f;
            drum.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            CapsuleCollider col = drum.AddComponent<CapsuleCollider>();
            col.radius = 0.36f;
            col.height = 1.16f;
            MarkEnvironmentStatic(drum);
        }

        private static void CreateTrafficCone(Transform parent, string name, Vector3 groundPos, MaterialPalette mats, MeshCache meshes)
        {
            GameObject cone = CreateMeshObject(name, parent, meshes.ConeMesh, mats.RedMetal);
            cone.transform.position = groundPos;
            BoxCollider col = cone.AddComponent<BoxCollider>();
            col.size = new Vector3(0.5f, 0.85f, 0.5f);
            col.center = new Vector3(0f, 0.42f, 0f);
            MarkEnvironmentStatic(cone);
        }

        // =====================================================================
        // PROCEDURAL STYLIZED MATERIALS & TEXTURES (URP)
        // =====================================================================

        private static MaterialPalette CreateAndSaveMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit") ?? urpLit;
            Shader skyShader = Shader.Find("Skybox/Procedural");

            Texture2D trackTex = GenerateTrackSandTexture();
            Texture2D oceanTex = GenerateStylizedOceanTexture();
            Texture2D checkerTex = GenerateCheckerTexture();
            Texture2D lighthouseTex = GenerateLighthouseStripeTexture();
            Texture2D woodTex = GenerateStylizedWoodTexture();

            var p = new MaterialPalette
            {
                TrackSand = CreateURPMaterial("Mat_TrackSand", urpLit, Color.white, 0.12f, 0f, trackTex),
                GroundSand = CreateURPMaterial("Mat_GroundSand", urpLit, ColSandWarm, 0.10f, 0f, null),
                Grass = CreateURPMaterial("Mat_TropicalGrass", urpLit, ColGrassWarm, 0.14f, 0f, null),
                CliffRock = CreateURPMaterial("Mat_CoastalCliffRock", urpLit, ColRockWood, 0.16f, 0f, null),
                Ocean = CreateURPMaterial("Mat_StylizedOcean", urpLit, Color.white, 0.68f, 0.05f, oceanTex),
                WoodDark = CreateURPMaterial("Mat_WeatheredWood", urpLit, ColRockWood, 0.15f, 0f, woodTex),
                WoodLight = CreateURPMaterial("Mat_WarmWood", urpLit, ColWoodLight, 0.18f, 0f, woodTex),
                Rope = CreateURPMaterial("Mat_FenceRope", urpLit, ColRope, 0.08f, 0f, null),
                Tire = CreateURPMaterial("Mat_TireRubber", urpLit, ColTireRubber, 0.22f, 0f, null),
                RedMetal = CreateURPMaterial("Mat_AccentRedMetal", urpLit, ColAccentRed, 0.42f, 0.25f, null),
                WhiteCream = CreateURPMaterial("Mat_CreamWhite", urpLit, ColWhiteCream, 0.22f, 0f, null),
                Foliage = CreateURPMaterial("Mat_TropicalFoliage", urpLit, ColFoliage, 0.18f, 0f, null),
                FoliageDark = CreateURPMaterial("Mat_TropicalFoliageDeep", urpLit, ColFoliage * 0.82f, 0.16f, 0f, null),
                Checkered = CreateURPMaterial("Mat_CheckeredBanner", urpLit, Color.white, 0.15f, 0f, checkerTex),
                CheckeredLine = CreateURPMaterial("Mat_CheckeredLine", urpLit, Color.white, 0.15f, 0f, checkerTex),
                Signboard = CreateURPMaterial("Mat_GateSignboard", urpLit, new Color(0.52f, 0.42f, 0.33f), 0.14f, 0f, woodTex),
                TrophyGold = CreateURPMaterial("Mat_TrophyGold", urpLit, ColTrophyGold, 0.82f, 0.85f, null),
                LighthouseStripes = CreateURPMaterial("Mat_LighthouseStripes", urpLit, Color.white, 0.25f, 0f, lighthouseTex),
                Cloud = CreateURPMaterial("Mat_StylizedCloud", urpUnlit, new Color(0.99f, 0.99f, 1.0f), 0f, 0f, null)
            };

            // Square-proportioned checkers across the 13.6m x 2.2m start/finish line decal
            p.CheckeredLine.SetTextureScale("_BaseMap", new Vector2(4f, 0.5f));
            EditorUtility.SetDirty(p.CheckeredLine);

            // Glowing lighthouse lantern glass
            p.LighthouseGlass = CreateURPMaterial("Mat_LighthouseLantern", urpLit, new Color(1.0f, 0.94f, 0.72f), 0.85f, 0.1f, null);
            p.LighthouseGlass.EnableKeyword("_EMISSION");
            p.LighthouseGlass.SetColor("_EmissionColor", new Color(1.0f, 0.86f, 0.42f) * 1.8f);
            EditorUtility.SetDirty(p.LighthouseGlass);

            // Stylized Procedural Skybox for bright tropical afternoon
            Material sky = new Material(skyShader);
            sky.SetFloat("_SunSize", 0.055f);
            sky.SetFloat("_SunSizeConvergence", 5.5f);
            sky.SetFloat("_AtmosphereThickness", 0.78f);
            sky.SetColor("_SkyTint", new Color(0.24f, 0.62f, 0.96f));
            sky.SetColor("_GroundColor", new Color(0.22f, 0.56f, 0.72f));
            sky.SetFloat("_Exposure", 1.22f);
            SaveAsset(sky, $"{MaterialsFolder}/Mat_TropicalSkybox.mat");
            p.Skybox = sky;

            return p;
        }

        private static Material CreateURPMaterial(string name, Shader shader, Color baseColor, float smoothness, float metallic, Texture2D mainTex)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mainTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D GenerateTrackSandTexture()
        {
            const int w = 512, h = 512;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    float edgeDist = Mathf.Abs(u - 0.5f) * 2f; // 0 at center, 1 at edge

                    // Base blend between #E8B86B (sunny golden center) and #C9A87C (warm sand edges)
                    Color c = Color.Lerp(ColSandLight, ColSandWarm, Mathf.SmoothStep(0.55f, 0.98f, edgeDist));

                    // Subtle parallel tire-track grooves for VR racing-line readability
                    float groove1 = Mathf.Exp(-Mathf.Pow((u - 0.34f) * 16f, 2f));
                    float groove2 = Mathf.Exp(-Mathf.Pow((u - 0.66f) * 16f, 2f));
                    float groove = Mathf.Clamp01(groove1 + groove2);
                    c = Color.Lerp(c, c * 0.87f, groove * 0.65f);

                    // Subtle painterly sand ripples
                    float grain = Mathf.PerlinNoise(u * 14f, v * 28f) * 0.08f - 0.04f;
                    c = new Color(Mathf.Clamp01(c.r + grain), Mathf.Clamp01(c.g + grain * 0.9f), Mathf.Clamp01(c.b + grain * 0.8f), 1f);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return SaveTextureAsset(tex, "Tex_TrackSand.png", TextureWrapMode.Repeat);
        }

        private static Texture2D GenerateStylizedOceanTexture()
        {
            const int s = 512;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float u = (x / (float)s) * 2f - 1f;
                    float v = (y / (float)s) * 2f - 1f;
                    float radial = Mathf.Clamp01(Mathf.Sqrt(u * u + v * v) * 2.6f);

                    // Turquoise shallows (#288C8C) around island transitioning smoothly into Deep Ocean (#2B7A9E)
                    Color c = Color.Lerp(ColOceanTurquoise, ColOceanDeep, Mathf.SmoothStep(0.15f, 0.65f, radial));

                    // Stylized gentle wave highlights
                    float wave = Mathf.PerlinNoise(x * 0.07f, y * 0.07f);
                    if (wave > 0.72f)
                    {
                        c = Color.Lerp(c, new Color(0.75f, 0.95f, 0.96f), (wave - 0.72f) * 1.4f);
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return SaveTextureAsset(tex, "Tex_StylizedOcean.png", TextureWrapMode.Clamp);
        }

        private static Texture2D GenerateCheckerTexture()
        {
            const int s = 256;
            const int cells = 8;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool white = (((x * cells) / s) + ((y * cells) / s)) % 2 == 0;
                    tex.SetPixel(x, y, white ? ColWhiteCream : new Color(0.13f, 0.13f, 0.15f));
                }
            }
            tex.Apply();
            return SaveTextureAsset(tex, "Tex_Checkered.png", TextureWrapMode.Repeat);
        }

        private static Texture2D GenerateLighthouseStripeTexture()
        {
            const int w = 128, h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
            {
                int band = (y * 6) / h;
                Color c = (band % 2 == 0) ? ColWhiteCream : ColAccentRed;
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return SaveTextureAsset(tex, "Tex_LighthouseStripes.png", TextureWrapMode.Clamp);
        }

        private static Texture2D GenerateStylizedWoodTexture()
        {
            const int s = 256;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float grain = Mathf.PerlinNoise(x * 0.03f, y * 0.22f);
                    float shade = Mathf.Lerp(0.84f, 1.08f, grain);
                    // Subtle plank seam lines
                    if (y % 64 < 2) shade *= 0.72f;
                    tex.SetPixel(x, y, new Color(shade, shade, shade, 1f));
                }
            }
            tex.Apply();
            return SaveTextureAsset(tex, "Tex_StylizedWood.png", TextureWrapMode.Repeat);
        }

        // =====================================================================
        // SHARED MID-POLY PROCEDURAL MESHES (QUEST 3 VR OPTIMIZED)
        // =====================================================================

        private static MeshCache CreateAndSaveSharedMeshes()
        {
            var cache = new MeshCache
            {
                TireMesh = SaveMeshAsset(CreateTorusMesh(0.42f, 0.19f, 14, 8), "Prop_Tire_Mesh.asset"),
                BarrelMesh = SaveMeshAsset(CreateOilDrumMesh(), "Prop_OilDrum_Mesh.asset"),
                ConeMesh = SaveMeshAsset(CreateTaperedCylinderMesh(0.24f, 0.05f, 0.82f, 10), "Prop_TrafficCone_Mesh.asset"),
                FacetedRockMesh = SaveMeshAsset(CreateFacetedRockMesh(), "Env_FacetedRock_Mesh.asset"),
                PalmFrondMesh = SaveMeshAsset(CreatePalmFrondMesh(), "Foliage_PalmFrond_Mesh.asset"),
                BushClusterMesh = SaveMeshAsset(CreateBushClusterMesh(), "Foliage_BushCluster_Mesh.asset"),
                CloudPuffMesh = SaveMeshAsset(CreateCloudPuffMesh(), "Sky_CloudPuff_Mesh.asset")
            };
            return cache;
        }

        private static Mesh CreateTorusMesh(float majorR, float minorR, int segMajor, int segMinor)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= segMajor; i++)
            {
                float u = (i / (float)segMajor) * Mathf.PI * 2f;
                Vector3 center = new Vector3(Mathf.Cos(u) * majorR, 0f, Mathf.Sin(u) * majorR);
                Vector3 radial = center.normalized;
                for (int j = 0; j <= segMinor; j++)
                {
                    float v = (j / (float)segMinor) * Mathf.PI * 2f;
                    Vector3 p = center + radial * (Mathf.Cos(v) * minorR) + Vector3.up * (Mathf.Sin(v) * minorR);
                    verts.Add(p);
                }
            }
            int ring = segMinor + 1;
            for (int i = 0; i < segMajor; i++)
            {
                for (int j = 0; j < segMinor; j++)
                {
                    int a = i * ring + j;
                    int b = (i + 1) * ring + j;
                    int c = (i + 1) * ring + j + 1;
                    int d = i * ring + j + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(a); tris.Add(d); tris.Add(c);
                }
            }
            Mesh m = new Mesh { name = "TorusTire" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateOilDrumMesh()
        {
            // Mid-poly cylinder with subtle stylized metal ribs
            const int sides = 12;
            float[] ys = { -0.58f, -0.54f, -0.22f, -0.18f, -0.14f, 0.14f, 0.18f, 0.22f, 0.54f, 0.58f };
            float[] rs = {  0.34f,  0.37f,  0.35f,  0.38f,  0.35f, 0.35f, 0.38f, 0.35f, 0.37f, 0.34f };

            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int r = 0; r < ys.Length; r++)
            {
                for (int s = 0; s <= sides; s++)
                {
                    float a = (s / (float)sides) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rs[r], ys[r], Mathf.Sin(a) * rs[r]));
                }
            }
            int stride = sides + 1;
            for (int r = 0; r < ys.Length - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = r * stride + s;
                    int b = (r + 1) * stride + s;
                    int c = (r + 1) * stride + s + 1;
                    int d = r * stride + s + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }
            }
            // Top & bottom caps
            int topCenter = verts.Count;
            verts.Add(new Vector3(0f, 0.58f, 0f));
            int topRing = (ys.Length - 1) * stride;
            for (int s = 0; s < sides; s++)
            {
                tris.Add(topCenter); tris.Add(topRing + s + 1); tris.Add(topRing + s);
            }
            int botCenter = verts.Count;
            verts.Add(new Vector3(0f, -0.58f, 0f));
            for (int s = 0; s < sides; s++)
            {
                tris.Add(botCenter); tris.Add(s); tris.Add(s + 1);
            }

            Mesh m = new Mesh { name = "OilDrum" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateTaperedCylinderMesh(float bottomR, float topR, float height, int sides)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= sides; i++)
            {
                float u = i / (float)sides;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts.Add(new Vector3(c * bottomR, 0f, s * bottomR));
                uvs.Add(new Vector2(u, 0f));
                verts.Add(new Vector3(c * topR, height, s * topR));
                uvs.Add(new Vector2(u, 1f));
            }
            for (int i = 0; i < sides; i++)
            {
                int v = i * 2;
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 3);
                tris.Add(v); tris.Add(v + 3); tris.Add(v + 2);
            }
            int topCenter = verts.Count;
            verts.Add(new Vector3(0f, height, 0f));
            uvs.Add(new Vector2(0.5f, 1f));
            for (int i = 0; i < sides; i++)
            {
                tris.Add(topCenter); tris.Add((i + 1) * 2 + 1); tris.Add(i * 2 + 1);
            }

            Mesh m = new Mesh { name = "TaperedCylinder" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreatePyramidMesh(float baseSize, float height)
        {
            float h = baseSize * 0.5f;
            Vector3 apex = new Vector3(0f, height, 0f);
            Vector3 p0 = new Vector3(-h, 0f, -h);
            Vector3 p1 = new Vector3( h, 0f, -h);
            Vector3 p2 = new Vector3( h, 0f,  h);
            Vector3 p3 = new Vector3(-h, 0f,  h);

            // Unshared vertices for crisp flat-shaded roof faces
            Vector3[] verts = {
                p0, apex, p1,
                p1, apex, p2,
                p2, apex, p3,
                p3, apex, p0,
                p0, p1, p2, p0, p2, p3
            };
            int[] tris = new int[verts.Length];
            for (int i = 0; i < tris.Length; i++) tris[i] = i;

            Mesh m = new Mesh { name = "WatchtowerRoof" };
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateFacetedRockMesh()
        {
            // Stylized flat-shaded blocky/faceted boulder from perturbed icosahedron
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] baseVerts = {
                new Vector3(-1,  t,  0), new Vector3( 1,  t,  0), new Vector3(-1, -t,  0), new Vector3( 1, -t,  0),
                new Vector3( 0, -1,  t), new Vector3( 0,  1,  t), new Vector3( 0, -1, -t), new Vector3( 0,  1, -t),
                new Vector3( t,  0, -1), new Vector3( t,  0,  1), new Vector3(-t,  0, -1), new Vector3(-t,  0,  1)
            };
            for (int i = 0; i < baseVerts.Length; i++)
            {
                Vector3 n = baseVerts[i].normalized;
                float jitter = 0.82f + 0.34f * Mathf.PerlinNoise(n.x * 2.3f + 4f, n.z * 2.3f + n.y * 1.7f + 7f);
                baseVerts[i] = n * jitter;
            }

            int[] idx = {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
                1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
                4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };

            // Split vertices per triangle for crisp stylized cartoon facets
            Vector3[] verts = new Vector3[idx.Length];
            int[] tris = new int[idx.Length];
            for (int i = 0; i < idx.Length; i++)
            {
                verts[i] = baseVerts[idx[i]];
                tris[i] = i;
            }

            Mesh m = new Mesh { name = "FacetedRock" };
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreatePalmFrondMesh()
        {
            // Graceful arched tropical palm leaf blade
            const int segs = 6;
            var verts = new List<Vector3>();
            var tris = new List<int>();

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float z = t * 4.2f;
                float y = Mathf.Sin(t * Mathf.PI * 0.72f) * 1.15f - t * t * 0.95f;
                float halfW = Mathf.Sin(t * Mathf.PI) * 0.75f + 0.06f * (1f - t);

                verts.Add(new Vector3(-halfW, y - 0.12f * halfW, z));
                verts.Add(new Vector3(0f, y + 0.08f, z));
                verts.Add(new Vector3(halfW, y - 0.12f * halfW, z));
            }

            for (int i = 0; i < segs; i++)
            {
                int r0 = i * 3;
                int r1 = (i + 1) * 3;
                // Top side
                tris.Add(r0); tris.Add(r1); tris.Add(r1 + 1);
                tris.Add(r0); tris.Add(r1 + 1); tris.Add(r0 + 1);
                tris.Add(r0 + 1); tris.Add(r1 + 1); tris.Add(r1 + 2);
                tris.Add(r0 + 1); tris.Add(r1 + 2); tris.Add(r0 + 2);
                // Underside (visible from VR cockpit looking up!)
                tris.Add(r0); tris.Add(r1 + 1); tris.Add(r1);
                tris.Add(r0); tris.Add(r0 + 1); tris.Add(r1 + 1);
                tris.Add(r0 + 1); tris.Add(r1 + 2); tris.Add(r1 + 1);
                tris.Add(r0 + 1); tris.Add(r0 + 2); tris.Add(r1 + 2);
            }

            Mesh m = new Mesh { name = "PalmFrond" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateBushClusterMesh()
        {
            return CreatePuffClusterMesh(new (Vector3 pos, float r)[]
            {
                (new Vector3( 0.0f,  0.35f,  0.0f), 0.72f),
                (new Vector3( 0.55f, 0.18f,  0.25f), 0.54f),
                (new Vector3(-0.52f, 0.20f, -0.22f), 0.56f),
                (new Vector3( 0.12f, 0.16f, -0.52f), 0.48f)
            }, "BushCluster");
        }

        private static Mesh CreateCloudPuffMesh()
        {
            return CreatePuffClusterMesh(new (Vector3 pos, float r)[]
            {
                (new Vector3( 0.0f,  0.35f,  0.0f), 1.05f),
                (new Vector3( 1.05f, 0.10f,  0.15f), 0.82f),
                (new Vector3(-1.05f, 0.08f, -0.10f), 0.85f),
                (new Vector3( 0.45f, 0.05f, -0.65f), 0.72f),
                (new Vector3(-0.45f, 0.05f,  0.65f), 0.70f)
            }, "CloudPuff");
        }

        private static Mesh CreatePuffClusterMesh((Vector3 pos, float r)[] puffs, string name)
        {
            Mesh baseRock = CreateFacetedRockMesh();
            Vector3[] bv = baseRock.vertices;
            int[] bt = baseRock.triangles;

            var verts = new List<Vector3>(bv.Length * puffs.Length);
            var tris = new List<int>(bt.Length * puffs.Length);

            foreach (var p in puffs)
            {
                int offset = verts.Count;
                for (int i = 0; i < bv.Length; i++)
                    verts.Add(bv[i] * p.r + p.pos);
                for (int i = 0; i < bt.Length; i++)
                    tris.Add(bt[i] + offset);
            }

            Mesh m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // =====================================================================
        // UTILITY HELPERS (STATIC FLAGS, TAGS, ASSET SAVING, RAYCAST)
        // =====================================================================

        private static bool SampleGroundHeight(float x, float z, out float y)
        {
            if (Physics.Raycast(new Vector3(x, 80f, z), Vector3.down, out RaycastHit hit, 120f))
            {
                y = hit.point.y;
                return true;
            }
            y = 0f;
            return false;
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void MarkEnvironmentStatic(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(
                go,
                StaticEditorFlags.ContributeGI |
                StaticEditorFlags.OccluderStatic |
                StaticEditorFlags.OccludeeStatic |
                StaticEditorFlags.BatchingStatic |
                StaticEditorFlags.ReflectionProbeStatic);
        }

        private static void EnsureDirectories()
        {
            Directory.CreateDirectory(MaterialsFolder);
            Directory.CreateDirectory(TexturesFolder);
            Directory.CreateDirectory(MeshesFolder);
        }

        private static Mesh SaveMeshAsset(Mesh mesh, string fileName)
        {
            mesh.name = Path.GetFileNameWithoutExtension(fileName);
            string path = $"{MeshesFolder}/{fileName}";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Texture2D SaveTextureAsset(Texture2D tex, string fileName, TextureWrapMode wrap)
        {
            string path = $"{TexturesFolder}/{fileName}";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                ti.wrapMode = wrap;
                ti.filterMode = FilterMode.Bilinear;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void SaveAsset(UnityEngine.Object asset, string path)
        {
            UnityEngine.Object existing = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(asset, path);
        }

        private static void EnsureRaceTags()
        {
            string[] needed = { "RaceStart", "Checkpoint", "RaceFinish" };
            SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty tagsProp = tagManager.FindProperty("tags");

            foreach (string tag in needed)
            {
                bool found = false;
                for (int i = 0; i < tagsProp.arraySize; i++)
                {
                    if (tagsProp.GetArrayElementAtIndex(i).stringValue == tag)
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    tagsProp.InsertArrayElementAtIndex(tagsProp.arraySize);
                    tagsProp.GetArrayElementAtIndex(tagsProp.arraySize - 1).stringValue = tag;
                }
            }
            tagManager.ApplyModifiedProperties();
        }

        private static bool TagExists(string tag)
        {
            foreach (string t in UnityEditorInternal.InternalEditorUtility.tags)
                if (t == tag) return true;
            return false;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}
