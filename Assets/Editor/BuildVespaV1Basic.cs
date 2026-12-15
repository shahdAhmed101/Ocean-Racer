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
    /// Procedural 3D Hero Player Vehicle Builder for "VEH-001: Vespa v1 Basic" (Ocean Racer — Level 1).
    /// Exact dimensions: 1.62m L x 0.65m W x 1.02m H (~82 kg).
    /// Builds LOD0 (<= 12,000 tris), LOD1 (~50%), LOD2 (~25%), GPU-instanced URP materials,
    /// VR handlebar/HUD/rider anchors, BoxCollider + interpolated Rigidbody, and VespaColorSwapMPB.
    /// Accessible via Tools > Ocean Racer > Build Vespa v1 Basic (VEH-001).
    /// </summary>
    public static class BuildVespaV1Basic
    {
        private const string AssetRoot = "Assets/OceanRacer_Level1/Vehicles/VEH_001";
        private const string MeshesFolder = AssetRoot + "/Meshes";
        private const string MaterialsFolder = AssetRoot + "/Materials";
        private const string TexturesFolder = AssetRoot + "/Textures";
        private const string PrefabFolder = "Assets/Prefabs/Vehicles";
        private const string PrefabPath = PrefabFolder + "/VEH_001_VespaV1Basic.prefab";

        // Exact Palette Hex Codes
        private static readonly Color ColBodyPaint   = Hex("#E86F52"); // Salmon-Coral Red (default)
        private static readonly Color ColCharcoal    = Hex("#3A3A3A"); // Dark Charcoal Saddle/Floorboard/Grips
        private static readonly Color ColHeadlamp    = Hex("#F8F1DE"); // Glowing Headlamp Lens (Emissive)
        private static readonly Color ColChrome      = Hex("#C4CCD4"); // Chrome / Silver Trim, Mirrors, Bezel & Rims
        private static readonly Color ColSandDust    = Hex("#D8AA78"); // Subtle Weathered Sand/Dust Accent
        private static readonly Color ColTireSlate   = Hex("#2B3442"); // Deep Slate Rubber Tires & Undercarriage
        private static readonly Color ColTaillight   = Hex("#D62828"); // Rear Red Taillight

        // Trim Atlas UV Regions
        private static readonly Rect UvCharcoal  = new Rect(0.04f, 0.04f, 0.42f, 0.42f);
        private static readonly Rect UvChrome    = new Rect(0.54f, 0.04f, 0.42f, 0.42f);
        private static readonly Rect UvTireSlate = new Rect(0.04f, 0.54f, 0.42f, 0.42f);
        private static readonly Rect UvTaillight = new Rect(0.54f, 0.54f, 0.42f, 0.42f);

        private struct V1Materials
        {
            public Material BodyPaint;
            public Material TrimAtlas;
            public Material HeadlampGlow;
        }

        [MenuItem("Tools/Ocean Racer/Build Vespa v1 Basic (VEH-001)", false, 15)]
        public static GameObject BuildPrefab()
        {
            EnsureDirectories();
            V1Materials mats = CreateAndSaveMaterials();

            GameObject root = new GameObject("VEH_001_VespaV1Basic");

            try
            {
                // Physics: Smooth BoxCollider (1.62m L x 0.65m W x 1.02m H) + 82kg Interpolated Rigidbody for VR
                BoxCollider box = root.AddComponent<BoxCollider>();
                box.size = new Vector3(0.65f, 1.02f, 1.62f);
                box.center = new Vector3(0f, 0.51f, 0f);

                Rigidbody rb = root.AddComponent<Rigidbody>();
                rb.mass = 82f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

                var lod0Renderers = new List<Renderer>();
                var lod1Renderers = new List<Renderer>();
                var lod2Renderers = new List<Renderer>();
                var paintedRenderers = new List<Renderer>();

                // 1. Body_Chassis (painted + dark floorboard/louvers/exhaust)
                GameObject bodyChassis = CreateChild(root.transform, "Body_Chassis", Vector3.zero);
                BuildLodPart(bodyChassis.transform, "ChassisPaint", mats.BodyPaint,
                    lod => BuildChassisPaintMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, paintedRenderers);
                BuildLodPart(bodyChassis.transform, "ChassisTrim", mats.TrimAtlas,
                    lod => BuildChassisTrimMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, null);

                // 2. Chrome_Trim_And_Headlamp (silver leg-shield trim, horn crest grill, headlamp bezel + emissive lens, taillight, license backing, saddle rivets)
                GameObject chromeAndLamp = CreateChild(root.transform, "Chrome_Trim_And_Headlamp", Vector3.zero);
                BuildLodPart(chromeAndLamp.transform, "ChromeTrim", mats.TrimAtlas,
                    lod => BuildChromeTrimMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, null);
                BuildLodPart(chromeAndLamp.transform, "HeadlampLens", mats.HeadlampGlow,
                    lod => BuildHeadlampLensMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, null);

                // 3. Saddle_Charcoal (single dark charcoal contoured leather saddle)
                GameObject saddle = CreateChild(root.transform, "Saddle_Charcoal", Vector3.zero);
                BuildLodPart(saddle.transform, "Saddle", mats.TrimAtlas,
                    lod => BuildSaddleMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, null);

                // 4. Handlebar_Assembly (steering pivot on local Y)
                GameObject handlebar = CreateChild(root.transform, "Handlebar_Assembly", new Vector3(0f, 0f, 0.54f));
                BuildLodPart(handlebar.transform, "HandlebarHardware", mats.TrimAtlas,
                    lod => BuildHandlebarHardwareMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, null);

                // 4a. Handlebar_Cowling (painted)
                GameObject hbCowling = CreateChild(handlebar.transform, "Handlebar_Cowling", Vector3.zero);
                BuildLodPart(hbCowling.transform, "Cowling", mats.BodyPaint,
                    lod => BuildHandlebarCowlingMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, paintedRenderers);

                // 4b. Front_Mudguard (painted — silky-smooth sculpted retro dome fender)
                GameObject frontMudguard = CreateChild(handlebar.transform, "Front_Mudguard", Vector3.zero);
                BuildLodPart(frontMudguard.transform, "Mudguard", mats.BodyPaint,
                    lod => BuildFrontMudguardMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, paintedRenderers);

                // 4c. Wheel_Front (spins on local X)
                GameObject wheelFront = CreateChild(handlebar.transform, "Wheel_Front", new Vector3(0f, 0.23f, 0.01f));
                BuildLodPart(wheelFront.transform, "Wheel", mats.TrimAtlas,
                    lod => BuildWheelMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, null, shareMeshName: "VEH001_Wheel");

                // 4d. VR Handlebar & Diegetic HUD Anchors
                GameObject gripLeft = CreateChild(handlebar.transform, "Grip_LeftAnchor", new Vector3(-0.265f, 0.835f, -0.145f));
                gripLeft.transform.localRotation = Quaternion.Euler(0f, 12f, 0f);

                GameObject gripRight = CreateChild(handlebar.transform, "Grip_RightAnchor", new Vector3(0.265f, 0.835f, -0.145f));
                gripRight.transform.localRotation = Quaternion.Euler(0f, -12f, 0f);

                GameObject hudDash = CreateChild(handlebar.transform, "HUD_DashAnchor", new Vector3(0f, 0.965f, -0.055f));
                hudDash.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);

                // 5. Wheel_Rear (spins on local X)
                GameObject wheelRear = CreateChild(root.transform, "Wheel_Rear", new Vector3(0f, 0.23f, -0.54f));
                BuildLodPart(wheelRear.transform, "Wheel", mats.TrimAtlas,
                    lod => BuildWheelMesh(lod), lod0Renderers, lod1Renderers, lod2Renderers, null, shareMeshName: "VEH001_Wheel");

                // 6. VR_RiderOrigin (XR Origin rig mount positioned above saddle for comfortable VR eye height)
                CreateChild(root.transform, "VR_RiderOrigin", new Vector3(0f, 0.72f, -0.24f));

                // 7. Configure LODGroup (0-5m LOD0, 5-15m LOD1, >15m LOD2)
                LODGroup lodGroup = root.AddComponent<LODGroup>();
                lodGroup.fadeMode = LODFadeMode.None;
                LOD[] lods = new LOD[]
                {
                    new LOD(0.16f,  lod0Renderers.ToArray()), // 0 - 5 m (100% Hero)
                    new LOD(0.054f, lod1Renderers.ToArray()), // 5 - 15 m (~50%)
                    new LOD(0.005f, lod2Renderers.ToArray())  // > 15 m (~25%)
                };
                lodGroup.SetLODs(lods);
                lodGroup.RecalculateBounds();

                // 8. Attach & wire VespaColorSwapMPB on root (painted parts only!)
                VespaColorSwapMPB colorSwap = root.AddComponent<VespaColorSwapMPB>();
                colorSwap.SetPaintedRenderers(paintedRenderers.ToArray());
                colorSwap.SetPreset(VespaV1PaintPreset.CoralRed);

                int tris0 = CountTris(lod0Renderers);
                int tris1 = CountTris(lod1Renderers);
                int tris2 = CountTris(lod2Renderers);
                Bounds b = CalculateCombinedBounds(lod0Renderers);

                AssetDatabase.SaveAssets();
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log(
                    $"[Ocean Racer] Built VEH-001 Vespa v1 Basic Prefab -> {PrefabPath}\n" +
                    $"  LOD0: {tris0} tris (budget <= 12,000) | LOD1: {tris1} tris | LOD2: {tris2} tris\n" +
                    $"  Dimensions (W x H x L): {b.size.x:F2}m x {b.size.y:F2}m x {b.size.z:F2}m (target 0.65m x 1.02m x 1.62m)");

                Selection.activeObject = prefab;
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [MenuItem("Tools/Ocean Racer/Spawn Player Vespa v1 Basic at Start Grid", false, 16)]
        public static void SpawnPlayerVespaAtStartGrid()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) prefab = BuildPrefab();

            GameObject existing = GameObject.Find("Player_VEH_001_VespaV1Basic");
            if (existing != null) Undo.DestroyObjectImmediate(existing);

            GameObject startGate = GameObject.Find("RACE_START_Gate");
            Vector3 pos = startGate != null
                ? startGate.transform.position - startGate.transform.forward * 7.2f
                : Vector3.zero;
            Quaternion rot = startGate != null ? startGate.transform.rotation : Quaternion.identity;

            if (Physics.Raycast(pos + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 15f))
            {
                pos.y = hit.point.y;
            }

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = "Player_VEH_001_VespaV1Basic";
            inst.transform.position = pos;
            inst.transform.rotation = rot;
            Undo.RegisterCreatedObjectUndo(inst, "Spawn Player Vespa v1 Basic");

            Selection.activeGameObject = inst;
            Debug.Log("[Ocean Racer] Spawned Player VEH-001 Vespa v1 Basic at Track 1 Start Grid.");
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
                    ? $"VEH001_{partName}_LOD{lod}"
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
        // PROCEDURAL RETRO ITALIAN VESPA GEOMETRY (LOD0 / LOD1 / LOD2)
        // =====================================================================

        private static Mesh BuildChassisPaintMesh(int lod)
        {
            var mb = new MeshBuilder();
            int radial = lod == 0 ? 22 : (lod == 1 ? 14 : 9);
            int rings  = lod == 0 ? 14 : (lod == 1 ? 9 : 6);
            Rect uv = new Rect(0.05f, 0.05f, 0.90f, 0.90f);

            // 1. Compact curved retro leg shield (sweeping cleanly from floorboard to steering neck)
            int sRows = lod == 0 ? 12 : (lod == 1 ? 7 : 4);
            int sCols = lod == 0 ? 12 : (lod == 1 ? 7 : 4);
            AddRetroLegShield(mb, sRows, sCols, uv);

            // 2. Classic retro vertical horn crest down the center of the leg shield
            mb.AddLoftedTube(new Vector3[]
            {
                new Vector3(0f, 0.35f, 0.44f),
                new Vector3(0f, 0.50f, 0.485f),
                new Vector3(0f, 0.65f, 0.48f),
                new Vector3(0f, 0.77f, 0.44f)
            }, new Vector2[]
            {
                new Vector2(0.052f, 0.042f),
                new Vector2(0.064f, 0.052f),
                new Vector2(0.056f, 0.045f),
                new Vector2(0.038f, 0.032f)
            }, lod == 0 ? 12 : (lod == 1 ? 8 : 5), uv);

            // 3. Compact floorboard pan + center tunnel spine
            mb.AddBox(new Vector3(0f, 0.205f, 0.05f), new Vector3(0.40f, 0.065f, 0.54f), uv);
            mb.AddBox(new Vector3(0f, 0.265f, 0.06f), new Vector3(0.135f, 0.085f, 0.48f), uv);

            // 4. Low-slung rounded rear cowling core (retro Vespa proportions)
            mb.AddEllipsoid(new Vector3(0f, 0.44f, -0.37f), new Vector3(0.21f, 0.20f, 0.39f), radial, rings, uv);

            // 5. Low-slung bulbous left & right retro rear cheeks
            int podRad = lod == 0 ? 20 : (lod == 1 ? 12 : 8);
            int podRng = lod == 0 ? 12 : (lod == 1 ? 7 : 5);
            mb.AddTeardropPod(new Vector3(-0.175f, 0.39f, -0.43f), new Vector3(0.135f, 0.165f, 0.34f), podRad, podRng, uv);
            mb.AddTeardropPod(new Vector3( 0.175f, 0.39f, -0.43f), new Vector3(0.135f, 0.165f, 0.34f), podRad, podRng, uv);

            // 6. Rounded rear tail apron (reaches Z = -0.81m)
            mb.AddEllipsoid(new Vector3(0f, 0.37f, -0.66f), new Vector3(0.135f, 0.145f, 0.145f), podRad, podRng, uv);

            return mb.ToMesh("ChassisPaint");
        }

        private static void AddRetroLegShield(MeshBuilder mb, int rows, int cols, Rect uv)
        {
            float thickness = 0.042f;
            int frontStart = mb.VertCount;

            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows;
                float y = Mathf.Lerp(0.205f, 0.775f, v);
                float zBase = Mathf.Lerp(0.25f, 0.415f, Mathf.Sin(v * Mathf.PI * 0.56f));
                float halfW = Mathf.Lerp(0.235f, 0.13f, Mathf.Pow(v, 1.35f)) + Mathf.Sin(v * Mathf.PI) * 0.032f;

                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols;
                    float nx = (u - 0.5f) * 2f;
                    float x = nx * halfW;
                    float zBow = (1f - nx * nx) * 0.09f;
                    mb.AddVertex(new Vector3(x, y, zBase + zBow), MapUv(uv, u, v));
                }
            }

            int backStart = mb.VertCount;
            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows;
                float y = Mathf.Lerp(0.205f, 0.775f, v);
                float zBase = Mathf.Lerp(0.25f, 0.415f, Mathf.Sin(v * Mathf.PI * 0.56f)) - thickness;
                float halfW = Mathf.Lerp(0.235f, 0.13f, Mathf.Pow(v, 1.35f)) + Mathf.Sin(v * Mathf.PI) * 0.032f;

                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols;
                    float nx = (u - 0.5f) * 2f;
                    float x = nx * halfW;
                    float zBow = (1f - nx * nx) * 0.08f;
                    mb.AddVertex(new Vector3(x, y, zBase + zBow), MapUv(uv, u, v));
                }
            }

            int stride = cols + 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int f00 = frontStart + r * stride + c;
                    mb.AddQuad(f00, f00 + 1, f00 + stride + 1, f00 + stride);

                    int b00 = backStart + r * stride + c;
                    mb.AddQuad(b00, b00 + stride, b00 + stride + 1, b00 + 1);
                }
            }

            for (int r = 0; r < rows; r++)
            {
                int fl0 = frontStart + r * stride;
                int bl0 = backStart + r * stride;
                mb.AddQuad(bl0, fl0, fl0 + stride, bl0 + stride);

                int fr0 = frontStart + r * stride + cols;
                int br0 = backStart + r * stride + cols;
                mb.AddQuad(fr0, br0, br0 + stride, fr0 + stride);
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

            // 1. Dark charcoal floorboard rubber strips (4 classic retro ribs)
            float[] stripXs = { -0.145f, -0.08f, 0.08f, 0.145f };
            for (int i = 0; i < stripXs.Length; i++)
            {
                mb.AddBox(new Vector3(stripXs[i], 0.245f, 0.05f), new Vector3(0.025f, 0.015f, 0.43f), UvCharcoal);
            }

            // 2. Horizontal side ventilation slots on rear cowling cheeks (5 crisp retro louvers!)
            int louverCount = lod == 0 ? 5 : (lod == 1 ? 3 : 0);
            for (int v = 0; v < louverCount; v++)
            {
                mb.AddBox(
                    new Vector3(0.285f, 0.34f + v * 0.022f, -0.54f),
                    new Vector3(0.028f, 0.011f, 0.125f),
                    UvCharcoal);
                mb.AddBox(
                    new Vector3(-0.285f, 0.34f + v * 0.022f, -0.54f),
                    new Vector3(0.028f, 0.011f, 0.125f),
                    UvCharcoal);
            }

            // 3. Undercarriage engine block + rear exhaust pipe (#2B3442 slate + #C4CCD4 muffler tip)
            mb.AddBox(new Vector3(0f, 0.22f, -0.40f), new Vector3(0.23f, 0.12f, 0.32f), UvTireSlate);
            mb.AddCylinder(new Vector3(0.15f, 0.19f, -0.53f), new Vector3(0.16f, 0.20f, -0.76f), 0.038f, 0.028f, cylSegs, UvChrome);
            mb.AddCylinder(new Vector3(0.16f, 0.20f, -0.75f), new Vector3(0.16f, 0.20f, -0.78f), 0.024f, 0.024f, cylSegs, UvTireSlate);

            // 4. Rear mudflap
            mb.AddBox(new Vector3(0f, 0.22f, -0.76f), new Vector3(0.135f, 0.13f, 0.022f), UvTireSlate);

            return mb.ToMesh("ChassisTrim");
        }

        private static Mesh BuildChromeTrimMesh(int lod)
        {
            var mb = new MeshBuilder();
            int segs = lod == 0 ? 14 : (lod == 1 ? 8 : 5);

            // 1. Silver/Chrome outer edge trim beading along left & right edges of leg shield
            int trimSteps = lod == 0 ? 10 : (lod == 1 ? 6 : 4);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 prev = Vector3.zero;
                for (int r = 0; r <= trimSteps; r++)
                {
                    float v = r / (float)trimSteps;
                    float y = Mathf.Lerp(0.21f, 0.775f, v);
                    float zBase = Mathf.Lerp(0.25f, 0.415f, Mathf.Sin(v * Mathf.PI * 0.56f));
                    float halfW = Mathf.Lerp(0.238f, 0.133f, Mathf.Pow(v, 1.35f)) + Mathf.Sin(v * Mathf.PI) * 0.032f;
                    Vector3 cur = new Vector3(side * halfW, y, zBase - 0.01f);
                    if (r > 0)
                    {
                        mb.AddCylinder(prev, cur, 0.012f, 0.012f, Mathf.Max(5, segs / 2), UvChrome);
                    }
                    prev = cur;
                }
            }

            // 2. Round retro chrome horn grill at bottom of front horn crest + upper emblem badge
            mb.AddCylinder(new Vector3(0f, 0.44f, 0.525f), new Vector3(0f, 0.44f, 0.545f), 0.034f, 0.032f, segs, UvChrome);
            mb.AddBox(new Vector3(0.085f, 0.65f, 0.485f), new Vector3(0.068f, 0.020f, 0.015f), UvChrome);

            // 3. Round Chrome Headlamp Bezel Ring (at front of handlebar cowling: world Z = 0.54 + 0.015 = 0.555)
            mb.AddTorus(new Vector3(0f, 0.84f, 0.552f), Quaternion.Euler(90f, 0f, 0f), 0.074f, 0.015f, segs + 4, Mathf.Max(6, segs / 2), UvChrome);

            // 4. Subtle silver side rivets along lower edge of charcoal saddle
            if (lod < 2)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int r = 0; r < 4; r++)
                    {
                        float rz = -0.14f - r * 0.095f;
                        mb.AddEllipsoid(new Vector3(side * 0.148f, 0.628f, rz), new Vector3(0.010f, 0.010f, 0.010f), 6, 4, UvChrome);
                    }
                }
            }

            // 5. Rear Red Taillight with Chrome Bezel + Small License Plate Backing below
            mb.AddBox(new Vector3(0f, 0.495f, -0.785f), new Vector3(0.076f, 0.062f, 0.034f), UvChrome);
            mb.AddBox(new Vector3(0f, 0.495f, -0.805f), new Vector3(0.058f, 0.044f, 0.020f), UvTaillight);
            mb.AddBox(new Vector3(0f, 0.39f, -0.795f), new Vector3(0.115f, 0.095f, 0.018f), UvChrome);

            return mb.ToMesh("ChromeTrim");
        }

        private static Mesh BuildHeadlampLensMesh(int lod)
        {
            var mb = new MeshBuilder();
            int segs = lod == 0 ? 16 : (lod == 1 ? 10 : 6);
            int rings = lod == 0 ? 8 : (lod == 1 ? 5 : 4);
            Rect uv = new Rect(0.05f, 0.05f, 0.90f, 0.90f);

            // Round glowing warm headlamp lens sitting cleanly inside chrome bezel
            mb.AddEllipsoid(new Vector3(0f, 0.84f, 0.550f), new Vector3(0.069f, 0.069f, 0.028f), segs, rings, uv);
            return mb.ToMesh("HeadlampLens");
        }

        private static Mesh BuildSaddleMesh(int lod)
        {
            var mb = new MeshBuilder();
            int radial = lod == 0 ? 20 : (lod == 1 ? 12 : 7);
            int rings  = lod == 0 ? 12 : (lod == 1 ? 7 : 5);

            // Contoured single dark charcoal leather saddle (#3A3A3A)
            mb.AddSculptedSaddle(new Vector3(0f, 0.665f, -0.28f), 0.145f, 0.072f, 0.275f, radial, rings, UvCharcoal);
            mb.AddEllipsoid(new Vector3(0f, 0.618f, -0.28f), new Vector3(0.148f, 0.028f, 0.270f), radial, Mathf.Max(3, rings / 2), UvTireSlate);

            return mb.ToMesh("Saddle");
        }

        private static Mesh BuildHandlebarCowlingMesh(int lod)
        {
            var mb = new MeshBuilder();
            int segs = lod == 0 ? 18 : (lod == 1 ? 12 : 7);
            int rings = lod == 0 ? 12 : (lod == 1 ? 7 : 5);
            Rect uv = new Rect(0.05f, 0.05f, 0.90f, 0.90f);

            // Classic rounded retro handlebar headlamp nacelle (painted)
            mb.AddEllipsoid(new Vector3(0f, 0.84f, -0.09f), new Vector3(0.118f, 0.086f, 0.112f), segs, rings, uv);
            return mb.ToMesh("HandlebarCowling");
        }

        private static Mesh BuildFrontMudguardMesh(int lod)
        {
            var mb = new MeshBuilder();
            int segs = lod == 0 ? 20 : (lod == 1 ? 12 : 7);
            int rings = lod == 0 ? 12 : (lod == 1 ? 7 : 5);
            Rect uv = new Rect(0.05f, 0.05f, 0.90f, 0.90f);

            // Silky-smooth sculpted retro Italian dome front mudguard hugging the front wheel
            // Local Z extends to +0.27 -> world Z = 0.54 + 0.27 = +0.81m (exact 1.62m total length!)
            mb.AddEllipsoid(new Vector3(0f, 0.42f, 0.07f), new Vector3(0.105f, 0.082f, 0.198f), segs, rings, uv);
            return mb.ToMesh("FrontMudguard");
        }

        private static Mesh BuildHandlebarHardwareMesh(int lod)
        {
            var mb = new MeshBuilder();
            int cylSegs = lod == 0 ? 12 : (lod == 1 ? 8 : 5);
            int sphSegs = lod == 0 ? 14 : (lod == 1 ? 8 : 5);

            // 1. Front silver alloy steering fork tube & axle
            mb.AddCylinder(new Vector3(0f, 0.77f, -0.09f), new Vector3(0f, 0.23f, 0.01f), 0.030f, 0.026f, cylSegs, UvChrome);
            mb.AddCylinder(new Vector3(-0.068f, 0.23f, 0.01f), new Vector3(0.068f, 0.23f, 0.01f), 0.021f, 0.021f, cylSegs, UvChrome);

            // 2. Chrome handlebar arms + dark charcoal grips (total width = 0.65m: X = -0.325..+0.325)
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 inner = new Vector3(side * 0.095f, 0.84f, -0.095f);
                Vector3 mid   = new Vector3(side * 0.205f, 0.84f, -0.135f);
                Vector3 outer = new Vector3(side * 0.322f, 0.835f, -0.160f);

                mb.AddCylinder(inner, mid, 0.020f, 0.018f, cylSegs, UvChrome);
                mb.AddCylinder(mid, outer, 0.023f, 0.022f, cylSegs, UvCharcoal); // Dark charcoal grip

                if (lod < 2)
                {
                    mb.AddCylinder(
                        new Vector3(side * 0.20f, 0.83f, -0.09f),
                        new Vector3(side * 0.29f, 0.825f, -0.118f),
                        0.008f, 0.007f, Mathf.Max(5, cylSegs / 2), UvChrome);
                }

                // Dual ROUND retro Chrome Side Mirrors (topping out cleanly at Y = 1.02m!)
                Vector3 stalkBase = new Vector3(side * 0.155f, 0.86f, -0.105f);
                Vector3 stalkTop  = new Vector3(side * 0.245f, 0.975f, -0.095f);
                mb.AddCylinder(stalkBase, stalkTop, 0.008f, 0.007f, Mathf.Max(5, cylSegs / 2), UvChrome);
                mb.AddEllipsoid(new Vector3(side * 0.258f, 0.982f, -0.095f), new Vector3(0.038f, 0.038f, 0.018f), sphSegs, Mathf.Max(5, sphSegs / 2), UvChrome);
            }

            return mb.ToMesh("HandlebarHardware");
        }

        private static Mesh BuildWheelMesh(int lod)
        {
            var mb = new MeshBuilder();
            int majSegs = lod == 0 ? 24 : (lod == 1 ? 14 : 10);
            int minSegs = lod == 0 ? 12 : (lod == 1 ? 7 : 5);
            int spokes  = lod == 0 ? 5  : (lod == 1 ? 5 : 3);

            // Deep slate rubber treaded tire (outer radius = 0.23m -> majorR 0.168 + minorR 0.062)
            mb.AddTorus(Vector3.zero, Quaternion.Euler(0f, 0f, 90f), 0.168f, 0.062f, majSegs, minSegs, UvTireSlate);

            // Silver/chrome retro alloy rim barrel + hub + spokes
            mb.AddTorus(Vector3.zero, Quaternion.Euler(0f, 0f, 90f), 0.118f, 0.015f, majSegs, Mathf.Max(5, minSegs / 2), UvChrome);
            mb.AddCylinder(new Vector3(-0.040f, 0f, 0f), new Vector3(0.040f, 0f, 0f), 0.044f, 0.044f, Mathf.Max(6, majSegs / 2), UvChrome);

            for (int i = 0; i < spokes; i++)
            {
                float a = (i / (float)spokes) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                mb.AddCylinder(dir * 0.032f, dir * 0.120f, 0.015f, 0.012f, lod == 0 ? 6 : 4, UvChrome);
            }

            return mb.ToMesh("Wheel");
        }

        // =====================================================================
        // STYLIZED URP MATERIALS (ALL GPU INSTANCED)
        // =====================================================================

        private static V1Materials CreateAndSaveMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Texture2D paintTex = GenerateWeatheredPaintTexture();
            GenerateTrimAtlasTextures(out Texture2D trimAlbedo, out Texture2D trimMetSmooth);

            // 1. Primary Body Paint (Salmon-Coral Red #E86F52, Smoothness ~0.68, GPU Instancing ON)
            Material bodyPaint = CreateOrUpdateMaterial("Mat_VEH001_BodyPaint", urpLit);
            bodyPaint.enableInstancing = true;
            bodyPaint.SetColor("_BaseColor", ColBodyPaint);
            bodyPaint.SetTexture("_BaseMap", paintTex);
            bodyPaint.SetFloat("_Metallic", 0.12f);
            bodyPaint.SetFloat("_Smoothness", 0.68f);
            EditorUtility.SetDirty(bodyPaint);

            // 2. Shared Trim Atlas (Charcoal Saddle/Grips, Chrome Trim/Rims/Mirrors, Slate Tires, Taillight)
            Material trimAtlas = CreateOrUpdateMaterial("Mat_VEH001_TrimAtlas", urpLit);
            trimAtlas.enableInstancing = true;
            trimAtlas.SetColor("_BaseColor", Color.white);
            trimAtlas.SetTexture("_BaseMap", trimAlbedo);
            trimAtlas.SetTexture("_MetallicGlossMap", trimMetSmooth);
            trimAtlas.EnableKeyword("_METALLICSPECGLOSSMAP");
            trimAtlas.SetFloat("_Metallic", 1.0f);
            trimAtlas.SetFloat("_Smoothness", 1.0f);
            EditorUtility.SetDirty(trimAtlas);

            // 3. Glowing Headlamp Lens (Emissive #F8F1DE, GPU Instancing ON)
            Material headlamp = CreateOrUpdateMaterial("Mat_VEH001_HeadlampGlow", urpLit);
            headlamp.enableInstancing = true;
            headlamp.SetColor("_BaseColor", ColHeadlamp);
            headlamp.SetFloat("_Metallic", 0.05f);
            headlamp.SetFloat("_Smoothness", 0.92f);
            headlamp.EnableKeyword("_EMISSION");
            headlamp.SetColor("_EmissionColor", ColHeadlamp * 1.45f);
            EditorUtility.SetDirty(headlamp);

            return new V1Materials
            {
                BodyPaint = bodyPaint,
                TrimAtlas = trimAtlas,
                HeadlampGlow = headlamp
            };
        }

        private static Texture2D GenerateWeatheredPaintTexture()
        {
            // Lightly weathered white-base mask with subtle hand-painted edge wear & sandy lower patina
            const int s = 256;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            for (int y = 0; y < s; y++)
            {
                float v = y / (float)s;
                for (int x = 0; x < s; x++)
                {
                    float u = x / (float)s;
                    float brush = Mathf.PerlinNoise(u * 12f, v * 12f) * 0.055f;
                    float edge = Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) * 2f;
                    float wear = Mathf.SmoothStep(0.82f, 0.98f, edge) * 0.09f;
                    float shade = Mathf.Clamp01(0.94f + brush + wear);
                    Color baseMask = new Color(shade, shade, shade, 1f);
                    // Subtle warm sand-dust tint near lower edges (v < 0.16)
                    float dust = Mathf.SmoothStep(0.18f, 0.0f, v) * 0.14f;
                    Color c = Color.Lerp(baseMask, new Color(1.0f, 0.95f, 0.88f, 1f), dust);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return SaveTextureAsset(tex, "Tex_VEH001_PaintWear.png", TextureWrapMode.Clamp, srgb: true);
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
                        // Dark Charcoal Saddle & Grips (#3A3A3A, Smoothness ~0.25) with subtle leather grain & edge wear
                        float grain = Mathf.PerlinNoise(u * 55f, v * 55f) * 0.08f - 0.04f;
                        c = new Color(ColCharcoal.r + grain, ColCharcoal.g + grain, ColCharcoal.b + grain, 1f);
                        float edge = Mathf.Max(Mathf.Abs((u / 0.5f) - 0.5f), Mathf.Abs((v / 0.5f) - 0.5f)) * 2f;
                        if (edge > 0.80f && edge < 0.84f && ((x + y) / 6) % 2 == 0)
                            c = Color.Lerp(c, ColChrome, 0.25f); // subtle light stitch detail
                        metallic = 0.0f;
                        smoothness = 0.25f;
                    }
                    else if (u >= 0.5f && v < 0.5f)
                    {
                        // Chrome / Silver Trim, Mirrors, Bezel & Rims (#C4CCD4, Metallic ~0.82, Smoothness ~0.80)
                        c = ColChrome;
                        metallic = 0.82f;
                        smoothness = 0.80f;
                    }
                    else if (u < 0.5f && v >= 0.5f)
                    {
                        // Deep Slate Rubber Tires & Undercarriage (#2B3442, Smoothness ~0.18) with subtle sand dust #D8AA78
                        float tread = Mathf.Sin(u * 140f) * Mathf.Sin(v * 95f) > 0.22f ? 1.12f : 0.90f;
                        c = new Color(ColTireSlate.r * tread, ColTireSlate.g * tread, ColTireSlate.b * tread, 1f);
                        float dustNoise = Mathf.PerlinNoise(u * 26f, v * 26f);
                        if (dustNoise > 0.68f)
                            c = Color.Lerp(c, ColSandDust, (dustNoise - 0.68f) * 0.55f);
                        metallic = 0.0f;
                        smoothness = 0.18f;
                    }
                    else
                    {
                        // Rear Red Taillight
                        c = ColTaillight;
                        metallic = 0.10f;
                        smoothness = 0.90f;
                    }

                    albTex.SetPixel(x, y, c);
                    msTex.SetPixel(x, y, new Color(metallic, metallic, metallic, smoothness));
                }
            }

            albTex.Apply();
            msTex.Apply();
            albedo = SaveTextureAsset(albTex, "Tex_VEH001_TrimAlbedo.png", TextureWrapMode.Clamp, srgb: true);
            metSmooth = SaveTextureAsset(msTex, "Tex_VEH001_TrimMetSmooth.png", TextureWrapMode.Clamp, srgb: false);
        }

        // =====================================================================
        // PROCEDURAL MESH BUILDER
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
                        float nz = Mathf.Sin(theta) * sinP;
                        float taper = nz < 0f ? Mathf.Lerp(1f, 0.62f, -nz) : 1f;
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
                        float nz = Mathf.Sin(theta) * sinP;
                        float nx = Mathf.Cos(theta) * sinP;
                        float ny = cosP;

                        float widthMod = nz > 0f ? Mathf.Lerp(1.0f, 0.72f, nz) : Mathf.Lerp(1.0f, 1.04f, -nz);
                        float heightDish = (ny > 0f) ? (nz < -0.2f ? 0.022f * (-nz - 0.2f) : -0.010f * (1f - Mathf.Abs(nz))) : 0f;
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
