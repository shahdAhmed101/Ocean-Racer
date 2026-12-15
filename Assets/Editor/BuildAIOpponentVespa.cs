using System;
using System.Collections.Generic;
using System.IO;
using OceanRacer.Vehicles;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanRacer.Vehicles.Editor
{
    /// <summary>
    /// Procedural 3D Asset & Prefab Builder for "VEH-004: AI Opponent Vespa" (Ocean Racer — Level 1).
    /// Builds LOD0 (<= 8,000 tris), LOD1 (~50%), LOD2 (~25%), 2 GPU-instanced URP materials,
    /// exhaust ParticleSystem, BoxCollider + interpolated kinematic Rigidbody, and runtime scripts.
    /// Accessible via Tools > Ocean Racer > Build AI Opponent Vespa (VEH-004).
    /// </summary>
    public static class BuildAIOpponentVespa
    {
        private const string AssetRoot = "Assets/OceanRacer_Level1/Vehicles/VEH_004";
        private const string MeshesFolder = AssetRoot + "/Meshes";
        private const string MaterialsFolder = AssetRoot + "/Materials";
        private const string TexturesFolder = AssetRoot + "/Textures";
        private const string PrefabFolder = "Assets/Prefabs/Vehicles";
        private const string PrefabPath = PrefabFolder + "/VEH_004_AIOpponentVespa.prefab";

        // Exact Palette Hex Codes
        private static readonly Color ColBodyPaint = Hex("#00C6D7");
        private static readonly Color ColLeatherA  = Hex("#CFA879");
        private static readonly Color ColLeatherB  = Hex("#D1AB76");
        private static readonly Color ColChrome    = Hex("#EBF5F6");
        private static readonly Color ColAlloy     = Hex("#8E9BA2");
        private static readonly Color ColRubber    = Hex("#262D38");
        private static readonly Color ColTaillight = Hex("#D62828");
        private static readonly Color ColHeadlight = new Color(1.0f, 0.98f, 0.90f, 1f);

        // Trim Atlas UV Regions (uMin, vMin, uMax, vMax)
        private static readonly Rect UvLeather   = new Rect(0.04f, 0.04f, 0.42f, 0.42f);
        private static readonly Rect UvChrome    = new Rect(0.54f, 0.04f, 0.42f, 0.42f);
        private static readonly Rect UvAlloy     = new Rect(0.04f, 0.54f, 0.42f, 0.42f);
        private static readonly Rect UvRubber    = new Rect(0.54f, 0.54f, 0.42f, 0.20f);
        private static readonly Rect UvTaillight = new Rect(0.54f, 0.80f, 0.18f, 0.16f);
        private static readonly Rect UvHeadlight = new Rect(0.78f, 0.80f, 0.18f, 0.16f);

        private struct VespaMaterials
        {
            public Material BodyPaint;
            public Material TrimAtlas;
            public Material ExhaustSmoke;
        }

        [MenuItem("Tools/Ocean Racer/Build AI Opponent Vespa (VEH-004)", false, 20)]
        public static GameObject BuildPrefab()
        {
            EnsureDirectories();
            VespaMaterials mats = CreateAndSaveMaterials();

            // Build temporary scene root to assemble prefab cleanly
            GameObject root = new GameObject("VEH_004_AIOpponentVespa");

            try
            {
                // Physics & VR-smooth kinematic Rigidbody + clean BoxCollider (1.68m L x 0.67m W x 1.04m H)
                BoxCollider box = root.AddComponent<BoxCollider>();
                box.size = new Vector3(0.67f, 1.04f, 1.68f);
                box.center = new Vector3(0f, 0.52f, 0f);

                Rigidbody rb = root.AddComponent<Rigidbody>();
                rb.mass = 88f;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;

                var lod0Renderers = new List<Renderer>();
                var lod1Renderers = new List<Renderer>();
                var lod2Renderers = new List<Renderer>();
                var paintRenderers = new List<Renderer>();

                // 1. Body_Chassis
                GameObject bodyChassis = CreateChild(root.transform, "Body_Chassis", Vector3.zero);
                BuildLodPart(bodyChassis.transform, "ChassisPaint", mats.BodyPaint,
                    lod => BuildChassisPaintMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, paintRenderers);
                BuildLodPart(bodyChassis.transform, "ChassisTrim", mats.TrimAtlas,
                    lod => BuildChassisTrimMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, null);

                // 2. Saddle_Leather
                GameObject saddle = CreateChild(root.transform, "Saddle_Leather", Vector3.zero);
                BuildLodPart(saddle.transform, "Saddle", mats.TrimAtlas,
                    lod => BuildSaddleMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, null);

                // 3. Handlebar_Assembly (pivots on local Y for steering; contains Wheel_Front)
                GameObject handlebar = CreateChild(root.transform, "Handlebar_Assembly", new Vector3(0f, 0f, 0.56f));
                BuildLodPart(handlebar.transform, "HandlebarPaint", mats.BodyPaint,
                    lod => BuildHandlebarPaintMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, paintRenderers);
                BuildLodPart(handlebar.transform, "HandlebarTrim", mats.TrimAtlas,
                    lod => BuildHandlebarTrimMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, null);

                // 3a. Wheel_Front (spins on local X)
                GameObject wheelFront = CreateChild(handlebar.transform, "Wheel_Front", new Vector3(0f, 0.24f, 0.02f));
                BuildLodPart(wheelFront.transform, "Wheel", mats.TrimAtlas,
                    lod => BuildWheelMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, null, shareMeshName: "VEH004_Wheel");

                // 4. Wheel_Rear (spins on local X)
                GameObject wheelRear = CreateChild(root.transform, "Wheel_Rear", new Vector3(0f, 0.24f, -0.56f));
                BuildLodPart(wheelRear.transform, "Wheel", mats.TrimAtlas,
                    lod => BuildWheelMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, null, shareMeshName: "VEH004_Wheel");

                // 5. Chrome_Trim_And_Rack
                GameObject chromeTrim = CreateChild(root.transform, "Chrome_Trim_And_Rack", Vector3.zero);
                BuildLodPart(chromeTrim.transform, "ChromeTrim", mats.TrimAtlas,
                    lod => BuildChromeTrimAndRackMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, null);

                // 6. VFX_EngineExhaust (ParticleSystem at rear exhaust pipe)
                ParticleSystem exhaustPs = BuildExhaustVFX(root.transform, mats.ExhaustSmoke);

                // 7. Rider_SeatAnchor (Empty transform positioned on saddle for CHR-006 Opponent Rider)
                CreateChild(root.transform, "Rider_SeatAnchor", new Vector3(0f, 0.73f, -0.22f));

                // 8. Configure LODGroup (0-8m LOD0, 8-20m LOD1, 20-45m LOD2, >45m Culled)
                LODGroup lodGroup = root.AddComponent<LODGroup>();
                lodGroup.fadeMode = LODFadeMode.None;
                LOD[] lods = new LOD[]
                {
                    new LOD(0.11f, lod0Renderers.ToArray()),  // 0 - 8 m
                    new LOD(0.042f, lod1Renderers.ToArray()), // 8 - 20 m
                    new LOD(0.019f, lod2Renderers.ToArray())  // 20 - 45 m; culled > 45 m
                };
                lodGroup.SetLODs(lods);
                lodGroup.RecalculateBounds();

                // 9. Attach & wire runtime scripts on root
                AIVespaVFXOptimizer vfxOpt = root.AddComponent<AIVespaVFXOptimizer>();
                vfxOpt.SetExhaustVFX(exhaustPs);

                AIVespaColorVariant colorVar = root.AddComponent<AIVespaColorVariant>();
                colorVar.SetPaintRenderers(paintRenderers.ToArray());
                colorVar.SetPreset(RivalPaintPreset.ElectricTurquoise);

                AIVespaRacer racer = root.AddComponent<AIVespaRacer>();
                racer.ConfigureParts(handlebar.transform, wheelFront.transform, wheelRear.transform);

                // Log exact triangle counts & bounding dimensions
                int tris0 = CountTris(lod0Renderers);
                int tris1 = CountTris(lod1Renderers);
                int tris2 = CountTris(lod2Renderers);
                Bounds b = CalculateCombinedBounds(lod0Renderers);

                // Save prefab asset
                AssetDatabase.SaveAssets();
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log(
                    $"[Ocean Racer] Built VEH-004 AI Opponent Vespa Prefab -> {PrefabPath}\n" +
                    $"  LOD0: {tris0} tris (budget <= 8,000) | LOD1: {tris1} tris | LOD2: {tris2} tris\n" +
                    $"  Dimensions (W x H x L): {b.size.x:F2}m x {b.size.y:F2}m x {b.size.z:F2}m (target 0.67m x 1.04m x 1.68m)");

                Selection.activeObject = prefab;
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [MenuItem("Tools/Ocean Racer/Spawn 3 AI Rivals at Start Grid", false, 21)]
        public static void SpawnThreeRivalsAtStartGrid()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) prefab = BuildPrefab();

            GameObject existingGroup = GameObject.Find("AI_Rivals_Grid");
            if (existingGroup != null) Undo.DestroyObjectImmediate(existingGroup);

            GameObject group = new GameObject("AI_Rivals_Grid");
            Undo.RegisterCreatedObjectUndo(group, "Spawn 3 AI Rivals");

            GameObject startGate = GameObject.Find("RACE_START_Gate");
            Vector3 origin = startGate != null
                ? startGate.transform.position - startGate.transform.forward * 4.5f
                : Vector3.zero;
            Quaternion rot = startGate != null ? startGate.transform.rotation : Quaternion.identity;
            Vector3 right = rot * Vector3.right;
            Vector3 fwd = rot * Vector3.forward;

            // Collect track gate transforms as default demo waypoints if Level 1 exists
            Transform[] defaultWaypoints = CollectTrackGateWaypoints();

            (string name, RivalPaintPreset preset, Vector3 offset)[] rivals = new[]
            {
                ("AI_Rival_01_Turquoise", RivalPaintPreset.ElectricTurquoise, -right * 2.4f + fwd * 0.6f),
                ("AI_Rival_02_Coral",     RivalPaintPreset.CoralOrange,        Vector3.zero - fwd * 0.4f),
                ("AI_Rival_03_Yellow",    RivalPaintPreset.SunnyYellow,        right * 2.4f + fwd * 0.6f)
            };

            foreach (var r in rivals)
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
                inst.name = r.name;
                Vector3 pos = origin + r.offset;
                // Snap cleanly onto track surface if present
                if (Physics.Raycast(pos + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 15f))
                {
                    pos.y = hit.point.y;
                }
                inst.transform.position = pos;
                inst.transform.rotation = rot;

                AIVespaColorVariant cv = inst.GetComponent<AIVespaColorVariant>();
                if (cv != null) cv.SetPreset(r.preset);

                AIVespaRacer racer = inst.GetComponent<AIVespaRacer>();
                if (racer != null && defaultWaypoints.Length > 0)
                {
                    racer.SetWaypoints(defaultWaypoints, false);
                }
            }

            Selection.activeGameObject = group;
            Debug.Log("[Ocean Racer] Spawned 3 GPU-instanced AI Opponent Vespas (Turquoise, Coral Orange, Sunny Yellow) at Start Grid.");
        }

        private static Transform[] CollectTrackGateWaypoints()
        {
            string[] names = { "Checkpoint_CP1", "Checkpoint_CP2", "Checkpoint_CP3", "RACE_FINISH_Gate" };
            var list = new List<Transform>();
            foreach (string n in names)
            {
                GameObject go = GameObject.Find(n);
                if (go != null) list.Add(go.transform);
            }
            return list.ToArray();
        }

        // =====================================================================
        // LOD PART HELPER
        // =====================================================================

        private static void BuildLodPart(
            Transform parent,
            string partName,
            Material mat,
            Func<int, Mesh> meshFactory,
            List<Renderer> lod0List,
            List<Renderer> lod1List,
            List<Renderer> lod2List,
            List<Renderer> paintList,
            string shareMeshName = null)
        {
            for (int lod = 0; lod < 3; lod++)
            {
                string meshAssetBase = string.IsNullOrEmpty(shareMeshName)
                    ? $"VEH004_{partName}_LOD{lod}"
                    : $"{shareMeshName}_LOD{lod}";
                string assetPath = $"{MeshesFolder}/{meshAssetBase}.asset";

                Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                if (mesh == null || string.IsNullOrEmpty(shareMeshName))
                {
                    Mesh generated = meshFactory(lod);
                    mesh = SaveMeshAsset(generated, meshAssetBase + ".asset");
                }

                GameObject go = new GameObject($"{partName}_LOD{lod}");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = (lod == 2) ? ShadowCastingMode.Off : ShadowCastingMode.On;

                if (lod == 0) lod0List.Add(mr);
                else if (lod == 1) lod1List.Add(mr);
                else lod2List.Add(mr);

                paintList?.Add(mr);
            }
        }

        // =====================================================================
        // PROCEDURAL MID-POLY VESPA GEOMETRY (LOD0 / LOD1 / LOD2)
        // =====================================================================

        private static Mesh BuildChassisPaintMesh(int lod)
        {
            var mb = new MeshBuilder();
            int radial = lod == 0 ? 18 : (lod == 1 ? 12 : 8);
            int rings  = lod == 0 ? 12 : (lod == 1 ? 8 : 5);
            Rect uv = new Rect(0.05f, 0.05f, 0.90f, 0.90f);

            // 1. Classic curved Vespa front leg shield (sweeps from floorboard up to neck)
            int shieldRows = lod == 0 ? 10 : (lod == 1 ? 6 : 4);
            int shieldCols = lod == 0 ? 10 : (lod == 1 ? 6 : 4);
            AddCurvedLegShield(mb, shieldRows, shieldCols, uv);

            // 2. Central raised horncast nose on front of leg shield
            mb.AddLoftedTube(new Vector3[]
            {
                new Vector3(0f, 0.34f, 0.44f),
                new Vector3(0f, 0.48f, 0.49f),
                new Vector3(0f, 0.64f, 0.49f),
                new Vector3(0f, 0.77f, 0.45f)
            }, new Vector2[]
            {
                new Vector2(0.055f, 0.045f),
                new Vector2(0.072f, 0.062f),
                new Vector2(0.064f, 0.055f),
                new Vector2(0.045f, 0.038f)
            }, lod == 0 ? 10 : (lod == 1 ? 7 : 5), uv);

            // 3. Swept floorboard pan + central tunnel spine
            mb.AddRoundedBox(new Vector3(0f, 0.21f, 0.06f), new Vector3(0.41f, 0.07f, 0.56f), uv);
            mb.AddRoundedBox(new Vector3(0f, 0.27f, 0.08f), new Vector3(0.14f, 0.09f, 0.50f), uv);

            // 4. Main sculpted monocoque rear body core under saddle
            mb.AddEllipsoid(new Vector3(0f, 0.46f, -0.38f), new Vector3(0.22f, 0.21f, 0.41f), radial, rings, uv);

            // 5. Left & right aerodynamic teardrop rear cowling side pods (iconic Vespa silhouette!)
            int podRad = lod == 0 ? 16 : (lod == 1 ? 10 : 6);
            int podRng = lod == 0 ? 10 : (lod == 1 ? 6 : 4);
            mb.AddTeardropPod(new Vector3(-0.18f, 0.41f, -0.44f), new Vector3(0.135f, 0.175f, 0.36f), podRad, podRng, uv);
            mb.AddTeardropPod(new Vector3( 0.18f, 0.41f, -0.44f), new Vector3(0.135f, 0.175f, 0.36f), podRad, podRng, uv);

            // 6. Rear tapered tail mudguard skirt (extends cleanly to Z = -0.83m)
            mb.AddEllipsoid(new Vector3(0f, 0.38f, -0.68f), new Vector3(0.13f, 0.14f, 0.15f), podRad, podRng, uv);

            return mb.ToMesh("ChassisPaint");
        }

        private static void AddCurvedLegShield(MeshBuilder mb, int rows, int cols, Rect uv)
        {
            // Builds a thick, double-sided rounded Vespa leg shield curving from floorboard to steering neck
            float thickness = 0.045f;
            int frontStart = mb.VertCount;

            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows; // 0 = bottom floorboard, 1 = top neck
                float y = Mathf.Lerp(0.21f, 0.78f, v);
                // Classic gentle S-sweep forward then slightly back at neck
                float zBase = Mathf.Lerp(0.26f, 0.43f, Mathf.Sin(v * Mathf.PI * 0.58f));
                // Taper width gracefully from waist (0.48m) to neck (0.24m)
                float halfW = Mathf.Lerp(0.24f, 0.125f, Mathf.Pow(v, 1.35f));
                halfW += Mathf.Sin(v * Mathf.PI) * 0.035f;

                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols; // 0..1 across width
                    float nx = (u - 0.5f) * 2f; // -1..1
                    float x = nx * halfW;
                    // Bow forward in the middle, curve back smoothly at left/right edges
                    float zBow = (1f - nx * nx) * 0.095f;
                    mb.AddVertex(new Vector3(x, y, zBase + zBow), MapUv(uv, u, v));
                }
            }

            int backStart = mb.VertCount;
            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows;
                float y = Mathf.Lerp(0.21f, 0.78f, v);
                float zBase = Mathf.Lerp(0.26f, 0.43f, Mathf.Sin(v * Mathf.PI * 0.58f)) - thickness;
                float halfW = Mathf.Lerp(0.24f, 0.125f, Mathf.Pow(v, 1.35f)) + Mathf.Sin(v * Mathf.PI) * 0.035f;

                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols;
                    float nx = (u - 0.5f) * 2f;
                    float x = nx * halfW;
                    float zBow = (1f - nx * nx) * 0.085f;
                    mb.AddVertex(new Vector3(x, y, zBase + zBow), MapUv(uv, u, v));
                }
            }

            int stride = cols + 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int f00 = frontStart + r * stride + c;
                    int f10 = f00 + 1;
                    int f01 = f00 + stride;
                    int f11 = f01 + 1;
                    mb.AddQuad(f00, f10, f11, f01);

                    int b00 = backStart + r * stride + c;
                    int b10 = b00 + 1;
                    int b01 = b00 + stride;
                    int b11 = b01 + 1;
                    mb.AddQuad(b00, b01, b11, b10);
                }
            }

            // Stitch left, right, and top perimeter edges cleanly
            for (int r = 0; r < rows; r++)
            {
                int fl0 = frontStart + r * stride;
                int fl1 = fl0 + stride;
                int bl0 = backStart + r * stride;
                int bl1 = bl0 + stride;
                mb.AddQuad(bl0, fl0, fl1, bl1);

                int fr0 = frontStart + r * stride + cols;
                int fr1 = fr0 + stride;
                int br0 = backStart + r * stride + cols;
                int br1 = br0 + stride;
                mb.AddQuad(fr0, br0, br1, fr1);
            }
            for (int c = 0; c < cols; c++)
            {
                int ft0 = frontStart + rows * stride + c;
                int bt0 = backStart + rows * stride + c;
                mb.AddQuad(ft0, ft0 + 1, bt0 + 1, bt0);
            }
        }

        private static Mesh BuildChassisTrimMesh(int lod)
        {
            var mb = new MeshBuilder();
            int cylSegs = lod == 0 ? 12 : (lod == 1 ? 8 : 6);

            // 1. Front horncast 3 horizontal dark vent slots
            for (int i = 0; i < 3; i++)
            {
                float y = 0.45f + i * 0.032f;
                mb.AddBox(new Vector3(0f, y, 0.545f), new Vector3(0.088f, 0.015f, 0.025f), UvRubber);
            }

            // 2. Floorboard dark rubber grip strips (4 strips)
            float[] stripXs = { -0.14f, -0.075f, 0.075f, 0.14f };
            for (int i = 0; i < stripXs.Length; i++)
            {
                mb.AddBox(new Vector3(stripXs[i], 0.252f, 0.06f), new Vector3(0.026f, 0.014f, 0.44f), UvRubber);
            }

            // 3. Side rear cowling ventilation slots (3 angled louvers on each side)
            if (lod < 2)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int v = 0; v < 3; v++)
                    {
                        mb.AddBox(
                            new Vector3(side * 0.295f, 0.39f + v * 0.028f, -0.58f + v * 0.03f),
                            new Vector3(0.025f, 0.014f, 0.095f),
                            UvRubber);
                    }
                }
            }

            // 4. Lower rear alloy engine housing + exhaust muffler & tailpipe on right side
            mb.AddBox(new Vector3(0f, 0.24f, -0.42f), new Vector3(0.24f, 0.13f, 0.34f), UvAlloy);
            mb.AddCylinder(new Vector3(0.16f, 0.20f, -0.56f), new Vector3(0.17f, 0.21f, -0.78f), 0.042f, 0.032f, cylSegs, UvAlloy);
            mb.AddCylinder(new Vector3(0.17f, 0.21f, -0.76f), new Vector3(0.17f, 0.21f, -0.80f), 0.026f, 0.026f, cylSegs, UvRubber);

            // 5. Rear under-tail black mudflap
            mb.AddBox(new Vector3(0f, 0.23f, -0.78f), new Vector3(0.14f, 0.14f, 0.025f), UvRubber);

            return mb.ToMesh("ChassisTrim");
        }

        private static Mesh BuildSaddleMesh(int lod)
        {
            var mb = new MeshBuilder();
            int radial = lod == 0 ? 16 : (lod == 1 ? 10 : 6);
            int rings  = lod == 0 ? 10 : (lod == 1 ? 6 : 4);

            // Contoured tan-caramel leather saddle (tapered front nose + sculpted wider rear)
            mb.AddSculptedSaddle(new Vector3(0f, 0.675f, -0.29f), 0.145f, 0.075f, 0.29f, radial, rings, UvLeather);

            // Dark rubber saddle trim base skirt underneath the leather
            mb.AddEllipsoid(new Vector3(0f, 0.625f, -0.29f), new Vector3(0.148f, 0.032f, 0.285f), radial, Mathf.Max(3, rings / 2), UvRubber);

            return mb.ToMesh("Saddle");
        }

        private static Mesh BuildHandlebarPaintMesh(int lod)
        {
            var mb = new MeshBuilder();
            int segs = lod == 0 ? 14 : (lod == 1 ? 9 : 6);
            int rings = lod == 0 ? 10 : (lod == 1 ? 6 : 4);
            Rect uv = new Rect(0.05f, 0.05f, 0.90f, 0.90f);

            // 1. Sculpted rounded front fender/mudguard hugging front wheel (silky-smooth dome silhouette)
            // Extends cleanly forward to local Z = +0.28 -> world Z = 0.56 + 0.28 = +0.84m (total length = 1.68m!)
            mb.AddEllipsoid(new Vector3(0f, 0.43f, 0.08f), new Vector3(0.108f, 0.085f, 0.205f), segs, rings, uv);

            // 2. Rounded Vespa headlight housing nacelle atop steering column
            mb.AddEllipsoid(new Vector3(0f, 0.85f, -0.09f), new Vector3(0.115f, 0.088f, 0.115f), segs, rings, uv);

            return mb.ToMesh("HandlebarPaint");
        }

        private static Mesh BuildHandlebarTrimMesh(int lod)
        {
            var mb = new MeshBuilder();
            int cylSegs = lod == 0 ? 12 : (lod == 1 ? 8 : 5);
            int sphSegs = lod == 0 ? 12 : (lod == 1 ? 8 : 5);

            // 1. Front alloy steering fork column & axle link
            mb.AddCylinder(new Vector3(0f, 0.78f, -0.10f), new Vector3(0f, 0.24f, 0.02f), 0.032f, 0.028f, cylSegs, UvAlloy);
            mb.AddCylinder(new Vector3(-0.07f, 0.24f, 0.02f), new Vector3(0.07f, 0.24f, 0.02f), 0.022f, 0.022f, cylSegs, UvAlloy);

            // 2. Alloy handlebar left & right arms + dark rubber grips (total width = 0.67m: X = -0.335..+0.335)
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 inner = new Vector3(side * 0.09f, 0.85f, -0.10f);
                Vector3 mid   = new Vector3(side * 0.21f, 0.855f, -0.145f);
                Vector3 outer = new Vector3(side * 0.332f, 0.85f, -0.175f);

                mb.AddCylinder(inner, mid, 0.022f, 0.019f, cylSegs, UvAlloy);
                mb.AddCylinder(mid, outer, 0.024f, 0.023f, cylSegs, UvRubber); // Dark rubber grip

                // Brake lever
                if (lod < 2)
                {
                    mb.AddCylinder(
                        new Vector3(side * 0.21f, 0.84f, -0.095f),
                        new Vector3(side * 0.30f, 0.835f, -0.125f),
                        0.009f, 0.007f, Mathf.Max(5, cylSegs / 2), UvChrome);
                }

                // Dual Chrome Side Mirrors (stalk + oval mirror head topping out at exact Y = 1.04m!)
                Vector3 stalkBase = new Vector3(side * 0.16f, 0.87f, -0.11f);
                Vector3 stalkTop  = new Vector3(side * 0.255f, 0.995f, -0.10f);
                mb.AddCylinder(stalkBase, stalkTop, 0.008f, 0.007f, Mathf.Max(5, cylSegs / 2), UvChrome);
                mb.AddEllipsoid(new Vector3(side * 0.275f, 1.005f, -0.10f), new Vector3(0.055f, 0.035f, 0.025f), sphSegs, Mathf.Max(4, sphSegs / 2), UvChrome);
            }

            // 3. Round Chrome Headlight Rim + Bright Headlight Lens
            mb.AddTorus(new Vector3(0f, 0.85f, 0.015f), Quaternion.Euler(90f, 0f, 0f), 0.072f, 0.014f, cylSegs + 2, Mathf.Max(5, cylSegs / 2), UvChrome);
            mb.AddEllipsoid(new Vector3(0f, 0.85f, 0.012f), new Vector3(0.068f, 0.068f, 0.025f), sphSegs, Mathf.Max(4, sphSegs / 2), UvHeadlight);

            return mb.ToMesh("HandlebarTrim");
        }

        private static Mesh BuildWheelMesh(int lod)
        {
            var mb = new MeshBuilder();
            int majSegs = lod == 0 ? 22 : (lod == 1 ? 14 : 10);
            int minSegs = lod == 0 ? 10 : (lod == 1 ? 6 : 5);
            int spokes  = lod == 0 ? 5  : (lod == 1 ? 5 : 3);

            // 1. Thick rugged-tread dark rubber tire (outer radius = 0.24m -> majorR 0.175 + minorR 0.065)
            // Rotated so wheel spins cleanly around local X axis
            mb.AddTorus(Vector3.zero, Quaternion.Euler(0f, 0f, 90f), 0.175f, 0.065f, majSegs, minSegs, UvRubber);

            // 2. Alloy outer rim barrel + central hub
            mb.AddTorus(Vector3.zero, Quaternion.Euler(0f, 0f, 90f), 0.125f, 0.016f, majSegs, Mathf.Max(5, minSegs / 2), UvAlloy);
            mb.AddCylinder(new Vector3(-0.042f, 0f, 0f), new Vector3(0.042f, 0f, 0f), 0.042f, 0.042f, Mathf.Max(6, majSegs / 2), UvAlloy);

            // 3. Multi-spoke lightweight alloy spokes
            for (int i = 0; i < spokes; i++)
            {
                float a = (i / (float)spokes) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                mb.AddCylinder(dir * 0.032f, dir * 0.128f, 0.014f, 0.011f, lod == 0 ? 6 : 4, UvAlloy);
            }

            return mb.ToMesh("Wheel");
        }

        private static Mesh BuildChromeTrimAndRackMesh(int lod)
        {
            var mb = new MeshBuilder();
            int cylSegs = lod == 0 ? 8 : (lod == 1 ? 6 : 4);

            // 1. Small chrome rear luggage rack behind saddle (Z = -0.60 .. -0.83, Y = 0.61 .. 0.67)
            Vector3 fl = new Vector3(-0.11f, 0.635f, -0.60f);
            Vector3 fr = new Vector3( 0.11f, 0.635f, -0.60f);
            Vector3 bl = new Vector3(-0.10f, 0.625f, -0.82f);
            Vector3 br = new Vector3( 0.10f, 0.625f, -0.82f);

            mb.AddCylinder(fl, bl, 0.011f, 0.011f, cylSegs, UvChrome);
            mb.AddCylinder(fr, br, 0.011f, 0.011f, cylSegs, UvChrome);
            mb.AddCylinder(fl, fr, 0.011f, 0.011f, cylSegs, UvChrome);
            mb.AddCylinder(bl, br, 0.011f, 0.011f, cylSegs, UvChrome);
            if (lod < 2)
            {
                mb.AddCylinder(new Vector3(-0.04f, 0.63f, -0.60f), new Vector3(-0.04f, 0.625f, -0.82f), 0.008f, 0.008f, cylSegs, UvChrome);
                mb.AddCylinder(new Vector3( 0.04f, 0.63f, -0.60f), new Vector3( 0.04f, 0.625f, -0.82f), 0.008f, 0.008f, cylSegs, UvChrome);
            }
            // Rear rack mounting struts into tail body
            mb.AddCylinder(fl, new Vector3(-0.10f, 0.54f, -0.62f), 0.010f, 0.010f, cylSegs, UvChrome);
            mb.AddCylinder(fr, new Vector3( 0.10f, 0.54f, -0.62f), 0.010f, 0.010f, cylSegs, UvChrome);

            // 2. Raised chrome emblem badge on upper-left front leg shield
            mb.AddBox(new Vector3(0.088f, 0.64f, 0.495f), new Vector3(0.068f, 0.022f, 0.016f), UvChrome);

            // 3. Chrome side hub/bolt accents under saddle (seen on object board)
            for (int side = -1; side <= 1; side += 2)
            {
                mb.AddCylinder(
                    new Vector3(side * 0.19f, 0.57f, -0.15f),
                    new Vector3(side * 0.22f, 0.57f, -0.15f),
                    0.026f, 0.024f, cylSegs, UvChrome);
            }

            // 4. Red taillight housing + chrome bezel at rear tail
            mb.AddBox(new Vector3(0f, 0.49f, -0.805f), new Vector3(0.072f, 0.056f, 0.032f), UvChrome);
            mb.AddBox(new Vector3(0f, 0.49f, -0.822f), new Vector3(0.056f, 0.042f, 0.020f), UvTaillight);

            return mb.ToMesh("ChromeTrimAndRack");
        }

        // =====================================================================
        // LIGHTWEIGHT EXHAUST SMOKE VFX (CULLED > 15m BY AIVespaVFXOptimizer)
        // =====================================================================

        private static ParticleSystem BuildExhaustVFX(Transform parent, Material smokeMat)
        {
            GameObject vfx = CreateChild(parent, "VFX_EngineExhaust", new Vector3(0.17f, 0.21f, -0.81f));
            vfx.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // Emit backward (-Z)

            ParticleSystem ps = vfx.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 2f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.16f);
            main.startColor = new Color(0.92f, 0.94f, 0.96f, 0.58f);
            main.gravityModifier = -0.18f; // Gentle cartoon puff rise
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;

            var emission = ps.emission;
            emission.rateOverTime = 14f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.022f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 2.2f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.88f, 0.90f), 1f) },
                new[] { new GradientAlphaKey(0.65f, 0f), new GradientAlphaKey(0.0f, 1f) });
            colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            ParticleSystemRenderer psr = vfx.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = smokeMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;

            return ps;
        }

        // =====================================================================
        // 2 SHARED GPU-INSTANCED URP MATERIALS + PROCEDURAL TEXTURES
        // =====================================================================

        private static VespaMaterials CreateAndSaveMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader urpParticle = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");

            Texture2D paintTex = GeneratePaintEdgeWearTexture();
            GenerateTrimAtlasTextures(out Texture2D trimAlbedo, out Texture2D trimMetSmooth);
            Texture2D smokeTex = GenerateSoftPuffTexture();

            // 1. BodyPaint Material (GPU Instanced; tinted per AI rival via MaterialPropertyBlock)
            Material bodyPaint = CreateOrUpdateMaterial("Mat_Vespa_BodyPaint", urpLit);
            bodyPaint.enableInstancing = true;
            bodyPaint.SetColor("_BaseColor", ColBodyPaint);
            bodyPaint.SetTexture("_BaseMap", paintTex);
            bodyPaint.SetFloat("_Metallic", 0.08f);
            bodyPaint.SetFloat("_Smoothness", 0.72f);
            EditorUtility.SetDirty(bodyPaint);

            // 2. Shared Trim Atlas Material (GPU Instanced; Leather + Chrome + Alloy + Rubber + Lights in 1 draw call!)
            Material trimAtlas = CreateOrUpdateMaterial("Mat_Vespa_TrimAtlas", urpLit);
            trimAtlas.enableInstancing = true;
            trimAtlas.SetColor("_BaseColor", Color.white);
            trimAtlas.SetTexture("_BaseMap", trimAlbedo);
            trimAtlas.SetTexture("_MetallicGlossMap", trimMetSmooth);
            trimAtlas.EnableKeyword("_METALLICSPECGLOSSMAP");
            trimAtlas.SetFloat("_Metallic", 1.0f);
            trimAtlas.SetFloat("_Smoothness", 1.0f); // Driven directly by MetallicGlossMap Alpha
            EditorUtility.SetDirty(trimAtlas);

            // 3. Lightweight Exhaust Smoke Particle Material
            Material smokeMat = CreateOrUpdateMaterial("Mat_Vespa_ExhaustSmoke", urpParticle);
            smokeMat.enableInstancing = true;
            smokeMat.SetColor("_BaseColor", Color.white);
            smokeMat.SetTexture("_BaseMap", smokeTex);
            if (smokeMat.HasProperty("_Surface")) smokeMat.SetFloat("_Surface", 1f); // Transparent
            if (smokeMat.HasProperty("_Blend")) smokeMat.SetFloat("_Blend", 0f);     // Alpha blend
            smokeMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            smokeMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            smokeMat.SetInt("_ZWrite", 0);
            smokeMat.renderQueue = (int)RenderQueue.Transparent;
            smokeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(smokeMat);

            return new VespaMaterials
            {
                BodyPaint = bodyPaint,
                TrimAtlas = trimAtlas,
                ExhaustSmoke = smokeMat
            };
        }

        private static Texture2D GeneratePaintEdgeWearTexture()
        {
            // Subtle white-base painterly shading + soft edge highlight so MaterialPropertyBlock tints cleanly
            const int s = 256;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            for (int y = 0; y < s; y++)
            {
                float v = y / (float)s;
                for (int x = 0; x < s; x++)
                {
                    float u = x / (float)s;
                    float brush = Mathf.PerlinNoise(u * 10f, v * 10f) * 0.05f;
                    float edge = Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) * 2f;
                    float wear = Mathf.SmoothStep(0.84f, 0.99f, edge) * 0.08f;
                    float shade = Mathf.Clamp01(0.95f + brush + wear);
                    tex.SetPixel(x, y, new Color(shade, shade, shade, 1f));
                }
            }
            tex.Apply();
            return SaveTextureAsset(tex, "Tex_VespaPaint_Mask.png", TextureWrapMode.Clamp, srgb: true);
        }

        private static void GenerateTrimAtlasTextures(out Texture2D albedo, out Texture2D metSmooth)
        {
            const int s = 512;
            Texture2D albTex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            Texture2D msTex  = new Texture2D(s, s, TextureFormat.RGBA32, true);

            for (int y = 0; y < s; y++)
            {
                float v = y / (float)s;
                for (int x = 0; x < s; x++)
                {
                    float u = x / (float)s;
                    Color c;
                    float metallic;
                    float smoothness;

                    if (u < 0.5f && v < 0.5f)
                    {
                        // Tan-Caramel Leather (#CFA879 & #D1AB76) with subtle grain & stitched seam
                        float grain = Mathf.PerlinNoise(u * 48f, v * 48f);
                        c = Color.Lerp(ColLeatherA, ColLeatherB, grain);
                        // Subtle darker edge wear + dashed stitch line around perimeter
                        float edge = Mathf.Max(Mathf.Abs((u / 0.5f) - 0.5f), Mathf.Abs((v / 0.5f) - 0.5f)) * 2f;
                        if (edge > 0.78f && edge < 0.83f && ((x + y) / 6) % 2 == 0)
                            c *= 0.76f;
                        else if (edge > 0.86f)
                            c *= 0.88f;
                        metallic = 0.0f;
                        smoothness = 0.25f;
                    }
                    else if (u >= 0.5f && v < 0.5f)
                    {
                        // Chrome Hardware (#EBF5F6)
                        c = ColChrome;
                        metallic = 0.85f;
                        smoothness = 0.85f;
                    }
                    else if (u < 0.5f && v >= 0.5f)
                    {
                        // Alloy Wheels, Forks & Exhaust (#8E9BA2)
                        float brushed = Mathf.PerlinNoise(u * 60f, v * 12f) * 0.06f - 0.03f;
                        c = new Color(ColAlloy.r + brushed, ColAlloy.g + brushed, ColAlloy.b + brushed, 1f);
                        metallic = 0.60f;
                        smoothness = 0.50f;
                    }
                    else if (v < 0.78f)
                    {
                        // Dark Rubber Tires, Grips & Floorboard (#262D38) with rugged tread pattern
                        float tread = Mathf.Sin(u * 140f) * Mathf.Sin(v * 90f) > 0.2f ? 1.12f : 0.90f;
                        c = new Color(ColRubber.r * tread, ColRubber.g * tread, ColRubber.b * tread, 1f);
                        metallic = 0.0f;
                        smoothness = 0.15f;
                    }
                    else if (u < 0.75f)
                    {
                        // Red Taillight Lens
                        c = ColTaillight;
                        metallic = 0.10f;
                        smoothness = 0.90f;
                    }
                    else
                    {
                        // Bright Headlight Glass
                        c = ColHeadlight;
                        metallic = 0.05f;
                        smoothness = 0.95f;
                    }

                    albTex.SetPixel(x, y, c);
                    msTex.SetPixel(x, y, new Color(metallic, metallic, metallic, smoothness));
                }
            }

            albTex.Apply();
            msTex.Apply();
            albedo = SaveTextureAsset(albTex, "Tex_VespaTrim_Albedo.png", TextureWrapMode.Clamp, srgb: true);
            metSmooth = SaveTextureAsset(msTex, "Tex_VespaTrim_MetSmooth.png", TextureWrapMode.Clamp, srgb: false);
        }

        private static Texture2D GenerateSoftPuffTexture()
        {
            const int s = 64;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float u = (x / (float)(s - 1)) * 2f - 1f;
                    float v = (y / (float)(s - 1)) * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.35f, 1.0f, d));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return SaveTextureAsset(tex, "Tex_VespaExhaustPuff.png", TextureWrapMode.Clamp, srgb: true);
        }

        // =====================================================================
        // PROCEDURAL MESH BUILDER PRIMITIVES
        // =====================================================================

        private class MeshBuilder
        {
            private readonly List<Vector3> _verts = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<int> _tris = new List<int>();

            public int VertCount => _verts.Count;

            public int AddVertex(Vector3 pos, Vector2 uv)
            {
                int idx = _verts.Count;
                _verts.Add(pos);
                _uvs.Add(uv);
                return idx;
            }

            public void AddQuad(int a, int b, int c, int d)
            {
                _tris.Add(a); _tris.Add(b); _tris.Add(c);
                _tris.Add(a); _tris.Add(c); _tris.Add(d);
            }

            public void AddBox(Vector3 center, Vector3 size, Rect uv)
            {
                Vector3 h = size * 0.5f;
                Vector3[] p =
                {
                    center + new Vector3(-h.x, -h.y,  h.z), center + new Vector3( h.x, -h.y,  h.z),
                    center + new Vector3( h.x,  h.y,  h.z), center + new Vector3(-h.x,  h.y,  h.z),
                    center + new Vector3(-h.x, -h.y, -h.z), center + new Vector3( h.x, -h.y, -h.z),
                    center + new Vector3( h.x,  h.y, -h.z), center + new Vector3(-h.x,  h.y, -h.z)
                };
                int[,] faces = {
                    {0,1,2,3}, {5,4,7,6}, {4,0,3,7}, {1,5,6,2}, {3,2,6,7}, {4,5,1,0}
                };
                for (int f = 0; f < 6; f++)
                {
                    int a = AddVertex(p[faces[f, 0]], MapUv(uv, 0, 0));
                    int b = AddVertex(p[faces[f, 1]], MapUv(uv, 1, 0));
                    int c = AddVertex(p[faces[f, 2]], MapUv(uv, 1, 1));
                    int d = AddVertex(p[faces[f, 3]], MapUv(uv, 0, 1));
                    AddQuad(a, b, c, d);
                }
            }

            public void AddRoundedBox(Vector3 center, Vector3 size, Rect uv)
            {
                AddBox(center, size, uv);
            }

            public void AddEllipsoid(Vector3 center, Vector3 radii, int radialSegs, int ringSegs, Rect uv)
            {
                int start = VertCount;
                for (int r = 0; r <= ringSegs; r++)
                {
                    float v = r / (float)ringSegs;
                    float phi = v * Mathf.PI;
                    float sinP = Mathf.Sin(phi);
                    float cosP = Mathf.Cos(phi);
                    for (int s = 0; s <= radialSegs; s++)
                    {
                        float u = s / (float)radialSegs;
                        float theta = u * Mathf.PI * 2f;
                        Vector3 p = new Vector3(
                            Mathf.Cos(theta) * sinP * radii.x,
                            cosP * radii.y,
                            Mathf.Sin(theta) * sinP * radii.z);
                        AddVertex(center + p, MapUv(uv, u, v));
                    }
                }
                int stride = radialSegs + 1;
                for (int r = 0; r < ringSegs; r++)
                {
                    for (int s = 0; s < radialSegs; s++)
                    {
                        int a = start + r * stride + s;
                        int b = a + stride;
                        AddQuad(a, a + 1, b + 1, b);
                    }
                }
            }

            public void AddTeardropPod(Vector3 center, Vector3 radii, int radialSegs, int ringSegs, Rect uv)
            {
                int start = VertCount;
                for (int r = 0; r <= ringSegs; r++)
                {
                    float v = r / (float)ringSegs;
                    float phi = v * Mathf.PI;
                    float sinP = Mathf.Sin(phi);
                    float cosP = Mathf.Cos(phi);
                    for (int s = 0; s <= radialSegs; s++)
                    {
                        float u = s / (float)radialSegs;
                        float theta = u * Mathf.PI * 2f;
                        float nz = Mathf.Sin(theta) * sinP; // -1 rear .. +1 front
                        // Taper rear tail smoothly into classic aerodynamic teardrop
                        float taper = nz < 0f ? Mathf.Lerp(1f, 0.58f, -nz) : 1f;
                        Vector3 p = new Vector3(
                            Mathf.Cos(theta) * sinP * radii.x * taper,
                            cosP * radii.y * taper,
                            nz * radii.z);
                        AddVertex(center + p, MapUv(uv, u, v));
                    }
                }
                int stride = radialSegs + 1;
                for (int r = 0; r < ringSegs; r++)
                {
                    for (int s = 0; s < radialSegs; s++)
                    {
                        int a = start + r * stride + s;
                        int b = a + stride;
                        AddQuad(a, a + 1, b + 1, b);
                    }
                }
            }

            public void AddSculptedSaddle(Vector3 center, float halfW, float halfH, float halfL, int radialSegs, int ringSegs, Rect uv)
            {
                int start = VertCount;
                for (int r = 0; r <= ringSegs; r++)
                {
                    float v = r / (float)ringSegs;
                    float phi = v * Mathf.PI;
                    float sinP = Mathf.Sin(phi);
                    float cosP = Mathf.Cos(phi);
                    for (int s = 0; s <= radialSegs; s++)
                    {
                        float u = s / (float)radialSegs;
                        float theta = u * Mathf.PI * 2f;
                        float nz = Mathf.Sin(theta) * sinP; // +1 nose, -1 rear
                        float nx = Mathf.Cos(theta) * sinP;
                        float ny = cosP;

                        // Narrow front nose, wider sculpted rear seat, subtle rider contour dish
                        float widthMod = nz > 0f ? Mathf.Lerp(1.0f, 0.68f, nz) : Mathf.Lerp(1.0f, 1.06f, -nz);
                        float heightDish = (ny > 0f) ? (nz < -0.2f ? 0.024f * (-nz - 0.2f) : -0.012f * (1f - Mathf.Abs(nz))) : 0f;
                        Vector3 p = new Vector3(nx * halfW * widthMod, ny * halfH + heightDish, nz * halfL);
                        AddVertex(center + p, MapUv(uv, u, v));
                    }
                }
                int stride = radialSegs + 1;
                for (int r = 0; r < ringSegs; r++)
                {
                    for (int s = 0; s < radialSegs; s++)
                    {
                        int a = start + r * stride + s;
                        int b = a + stride;
                        AddQuad(a, a + 1, b + 1, b);
                    }
                }
            }

            public void AddFrontFenderArc(Vector3 wheelCenter, float radius, float halfWidth, int arcSegs, int profileSegs, Rect uv)
            {
                // Sculpted smooth Vespa dome fender (solid closed curved shell, zero z-fighting)
                float startAng = -8f * Mathf.Deg2Rad;
                float endAng   = 112f * Mathf.Deg2Rad;
                int stride = profileSegs + 1;

                int start = VertCount;
                for (int i = 0; i <= arcSegs; i++)
                {
                    float v = i / (float)arcSegs;
                    float ang = Mathf.Lerp(startAng, endAng, v);
                    Vector3 radialDir = new Vector3(0f, Mathf.Sin(ang), Mathf.Cos(ang));
                    float tipPinch = Mathf.Sin(v * Mathf.PI);
                    float w = halfWidth * Mathf.Lerp(0.68f, 1.0f, tipPinch);

                    for (int j = 0; j <= profileSegs; j++)
                    {
                        float u = j / (float)profileSegs;
                        float profAng = Mathf.Lerp(-Mathf.PI * 0.48f, Mathf.PI * 0.48f, u);
                        float x = Mathf.Sin(profAng) * w;
                        float crown = Mathf.Cos(profAng) * 0.055f;
                        Vector3 p = wheelCenter + radialDir * (radius + crown) + new Vector3(x, 0f, 0f);
                        AddVertex(p, MapUv(uv, u, v));
                    }
                }
                for (int i = 0; i < arcSegs; i++)
                {
                    for (int j = 0; j < profileSegs; j++)
                    {
                        int a = start + i * stride + j;
                        int b = a + stride;
                        AddQuad(a, b, b + 1, a + 1);
                    }
                }
            }

            public void AddLoftedTube(Vector3[] centers, Vector2[] radiiXY, int sides, Rect uv)
            {
                int start = VertCount;
                for (int r = 0; r < centers.Length; r++)
                {
                    float v = r / (float)Mathf.Max(1, centers.Length - 1);
                    for (int s = 0; s <= sides; s++)
                    {
                        float u = s / (float)sides;
                        float a = u * Mathf.PI * 2f;
                        Vector3 p = centers[r] + new Vector3(Mathf.Cos(a) * radiiXY[r].x, 0f, Mathf.Sin(a) * radiiXY[r].y);
                        AddVertex(p, MapUv(uv, u, v));
                    }
                }
                int stride = sides + 1;
                for (int r = 0; r < centers.Length - 1; r++)
                {
                    for (int s = 0; s < sides; s++)
                    {
                        int a = start + r * stride + s;
                        int b = a + stride;
                        AddQuad(a, a + 1, b + 1, b);
                    }
                }
            }

            public void AddCylinder(Vector3 p0, Vector3 p1, float r0, float r1, int sides, Rect uv)
            {
                Vector3 axis = p1 - p0;
                if (axis.sqrMagnitude < 0.000001f) return;
                Vector3 up = axis.normalized;
                Vector3 right = Vector3.Cross(up, Mathf.Abs(up.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                Vector3 fwd = Vector3.Cross(right, up).normalized;

                int start = VertCount;
                for (int s = 0; s <= sides; s++)
                {
                    float u = s / (float)sides;
                    float a = u * Mathf.PI * 2f;
                    Vector3 radial = right * Mathf.Cos(a) + fwd * Mathf.Sin(a);
                    AddVertex(p0 + radial * r0, MapUv(uv, u, 0f));
                    AddVertex(p1 + radial * r1, MapUv(uv, u, 1f));
                }
                for (int s = 0; s < sides; s++)
                {
                    int i = start + s * 2;
                    AddQuad(i, i + 2, i + 3, i + 1);
                }
                // End caps
                int c0 = AddVertex(p0, MapUv(uv, 0.5f, 0.5f));
                int c1 = AddVertex(p1, MapUv(uv, 0.5f, 0.5f));
                for (int s = 0; s < sides; s++)
                {
                    int i = start + s * 2;
                    _tris.Add(c0); _tris.Add(i + 2); _tris.Add(i);
                    _tris.Add(c1); _tris.Add(i + 1); _tris.Add(i + 3);
                }
            }

            public void AddTorus(Vector3 center, Quaternion rot, float majorR, float minorR, int majSegs, int minSegs, Rect uv)
            {
                int start = VertCount;
                for (int i = 0; i <= majSegs; i++)
                {
                    float u = i / (float)majSegs;
                    float a = u * Mathf.PI * 2f;
                    Vector3 ringCenter = new Vector3(Mathf.Cos(a) * majorR, 0f, Mathf.Sin(a) * majorR);
                    Vector3 radial = ringCenter.normalized;
                    for (int j = 0; j <= minSegs; j++)
                    {
                        float v = j / (float)minSegs;
                        float b = v * Mathf.PI * 2f;
                        Vector3 local = ringCenter + radial * (Mathf.Cos(b) * minorR) + Vector3.up * (Mathf.Sin(b) * minorR);
                        AddVertex(center + rot * local, MapUv(uv, u, v));
                    }
                }
                int stride = minSegs + 1;
                for (int i = 0; i < majSegs; i++)
                {
                    for (int j = 0; j < minSegs; j++)
                    {
                        int a = start + i * stride + j;
                        int b = a + stride;
                        AddQuad(a, a + 1, b + 1, b);
                    }
                }
            }

            public Mesh ToMesh(string name)
            {
                Mesh m = new Mesh { name = name };
                m.SetVertices(_verts);
                m.SetUVs(0, _uvs);
                m.SetTriangles(_tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        // =====================================================================
        // UTILITIES
        // =====================================================================

        private static Vector2 MapUv(Rect r, float u, float v)
        {
            return new Vector2(r.x + u * r.width, r.y + v * r.height);
        }

        private static GameObject CreateChild(Transform parent, string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go;
        }

        private static void EnsureDirectories()
        {
            Directory.CreateDirectory(MeshesFolder);
            Directory.CreateDirectory(MaterialsFolder);
            Directory.CreateDirectory(TexturesFolder);
            Directory.CreateDirectory(PrefabFolder);
        }

        private static Material CreateOrUpdateMaterial(string name, Shader shader)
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
            return mat;
        }

        private static Mesh SaveMeshAsset(Mesh mesh, string fileName)
        {
            mesh.name = Path.GetFileNameWithoutExtension(fileName);
            string path = $"{MeshesFolder}/{fileName}";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                existing.UploadMeshData(false);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Texture2D SaveTextureAsset(Texture2D tex, string fileName, TextureWrapMode wrap, bool srgb)
        {
            string path = $"{TexturesFolder}/{fileName}";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                ti.wrapMode = wrap;
                ti.filterMode = FilterMode.Bilinear;
                ti.sRGBTexture = srgb;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static int CountTris(List<Renderer> renderers)
        {
            int sum = 0;
            foreach (Renderer r in renderers)
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                    sum += mf.sharedMesh.triangles.Length / 3;
            }
            return sum;
        }

        private static Bounds CalculateCombinedBounds(List<Renderer> renderers)
        {
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            bool init = false;
            foreach (Renderer r in renderers)
            {
                if (!init) { b = r.bounds; init = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}
