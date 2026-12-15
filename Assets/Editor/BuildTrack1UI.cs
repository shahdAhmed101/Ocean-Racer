using System;
using System.Collections.Generic;
using System.IO;
using OceanRacer.UI.Track1;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace OceanRacer.UI.Track1.Editor
{
    /// <summary>
    /// Procedural VR UI Prefab Builder for "Ocean Racer — Level 1: RACE TRACK (BEACH BEGINNER)".
    /// Generates a shared coastal UI sprite atlas + material and builds all 4 Quest 3 VR UI prefabs:
    ///   - UI_001_HumanFormWristTimer.prefab (<= 300 tris)
    ///   - UI_003_RaceDashHUD.prefab         (<= 400 tris)
    ///   - UI_004_RewardSummaryCard.prefab   (<= 300 tris)
    ///   - UI_006_DialogueSubtitleBar.prefab (<= 100 tris)
    /// Accessible via Tools > Ocean Racer > Build Track 1 UI.
    /// </summary>
    public static class BuildTrack1UI
    {
        private const string AssetRoot    = "Assets/OceanRacer_Level1/UI/Track1";
        private const string AtlasPath    = AssetRoot + "/TEX_Track1_UIAtlas.png";
        private const string MatPath      = AssetRoot + "/Mat_Track1_UI_Shared.mat";
        private const string PrefabFolder = "Assets/Prefabs/UI/Track1";

        // Exact Coastal Mid-Stylized Palette
        private static readonly Color ColFrostedBacking = HexAlpha("#1E3141", 0.78f);
        private static readonly Color ColTurquoiseRim   = Hex("#289E9B");
        private static readonly Color ColElectricTurq   = Hex("#00C6D7");
        private static readonly Color ColCoralOrange    = Hex("#E86F52");
        private static readonly Color ColGoldenSand     = Hex("#E8B86B");
        private static readonly Color ColTropicalGreen  = Hex("#27AE60");
        private static readonly Color ColOffWhite       = Hex("#EAEAE4");
        private static readonly Color ColDropShadow     = new Color(0.05f, 0.08f, 0.12f, 0.75f);

        private struct UIAtlasSprites
        {
            public Sprite RoundedPanel;
            public Sprite WatchFace;
            public Sprite RadialRing;
            public Sprite PillFill;
            public Sprite DiamondPip;
            public Sprite SpeakerIcon;
        }

        [MenuItem("Tools/Ocean Racer/Build Track 1 UI", false, 30)]
        public static void BuildAllTrack1UI()
        {
            Directory.CreateDirectory(AssetRoot);
            Directory.CreateDirectory(PrefabFolder);

            UIAtlasSprites sprites = GenerateAndSliceSharedUIAtlas();
            Material sharedUiMat = CreateSharedUIMaterial();
            TMP_FontAsset font = FindCoastalTMPFont();

            string p1 = BuildUI001WristTimer(sprites, sharedUiMat, font);
            string p3 = BuildUI003RaceDashHUD(sprites, sharedUiMat, font);
            string p4 = BuildUI004RewardSummaryCard(sprites, sharedUiMat, font);
            string p6 = BuildUI006DialogueSubtitleBar(sprites, sharedUiMat, font);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Budget & Draw-Call Audit
            int t1 = EstimateUITriangles(AssetDatabase.LoadAssetAtPath<GameObject>(p1));
            int t3 = EstimateUITriangles(AssetDatabase.LoadAssetAtPath<GameObject>(p3));
            int t4 = EstimateUITriangles(AssetDatabase.LoadAssetAtPath<GameObject>(p4));
            int t6 = EstimateUITriangles(AssetDatabase.LoadAssetAtPath<GameObject>(p6));
            int total = t1 + t3 + t4 + t6;

            Debug.Log(
                $"[Ocean Racer] Built Track 1 VR UI Prefabs in {PrefabFolder}\n" +
                $"  UI_001_HumanFormWristTimer : ~{t1} tris (budget <= 300)\n" +
                $"  UI_003_RaceDashHUD         : ~{t3} tris (budget <= 400)\n" +
                $"  UI_004_RewardSummaryCard   : ~{t4} tris (budget <= 300)\n" +
                $"  UI_006_DialogueSubtitleBar : ~{t6} tris (budget <= 100)\n" +
                $"  COMBINED TOTAL             : ~{total} tris (budget <= 1,100) | Shared Atlas: {AtlasPath} | Font: {(font != null ? font.name : "Default")}");
        }

        [MenuItem("Tools/Ocean Racer/Spawn Track 1 UI Showcase in Scene", false, 31)]
        public static void SpawnShowcaseInScene()
        {
            GameObject existing = GameObject.Find("Track1_UI_Showcase");
            if (existing != null) Undo.DestroyObjectImmediate(existing);

            GameObject root = new GameObject("Track1_UI_Showcase");
            Undo.RegisterCreatedObjectUndo(root, "Spawn Track 1 UI Showcase");

            string[] names =
            {
                "UI_001_HumanFormWristTimer",
                "UI_003_RaceDashHUD",
                "UI_004_RewardSummaryCard",
                "UI_006_DialogueSubtitleBar"
            };
            Vector3[] offsets =
            {
                new Vector3(-0.65f, 1.35f, 0f),
                new Vector3(-0.20f, 1.35f, 0f),
                new Vector3( 0.55f, 1.45f, 0f),
                new Vector3( 0.00f, 0.95f, 0f)
            };

            for (int i = 0; i < names.Length; i++)
            {
                GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{names[i]}.prefab");
                if (pf == null) continue;
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(pf, root.transform);
                inst.transform.localPosition = offsets[i];
            }

            Selection.activeGameObject = root;
        }

        // =====================================================================
        // 1. UI_001_HumanFormWristTimer.prefab (Budget <= 300 tris)
        // =====================================================================

        private static string BuildUI001WristTimer(UIAtlasSprites sprites, Material uiMat, TMP_FontAsset font)
        {
            // 76 x 76 mm chunky coastal sport watch face (0.076m) mounted on Wrist_TimerAnchor
            GameObject root = CreateWorldSpaceCanvas("UI_001_HumanFormWristTimer", new Vector2(180f, 180f), 0.00045f, addRaycaster: false);
            try
            {
                RectTransform pulseRoot = CreateRect("WatchFace_Root", root.transform, Vector2.zero, new Vector2(176f, 176f));

                // Frosted circular watch face with turquoise rim
                Image faceBg = AddUIImage(pulseRoot, "WatchFace_BG", sprites.WatchFace, Color.white, uiMat, Vector2.zero, new Vector2(174f, 174f));
                faceBg.type = Image.Type.Simple;

                // Subtle dark track behind radial ring
                Image ringTrack = AddUIImage(pulseRoot, "Ring_Track", sprites.RadialRing, new Color(0.12f, 0.20f, 0.27f, 0.55f), uiMat, Vector2.zero, new Vector2(154f, 154f));
                ringTrack.type = Image.Type.Simple;

                // Coral-Orange Radial360 countdown ring
                Image ringFill = AddUIImage(pulseRoot, "Ring_Progress", sprites.RadialRing, ColCoralOrange, uiMat, Vector2.zero, new Vector2(154f, 154f));
                ringFill.type = Image.Type.Filled;
                ringFill.fillMethod = Image.FillMethod.Radial360;
                ringFill.fillOrigin = (int)Image.Origin360.Top;
                ringFill.fillClockwise = true;
                ringFill.fillAmount = 1f;

                // Bold digital countdown text ("01:30")
                TextMeshProUGUI timerTxt = AddTMPText(pulseRoot, "Timer_Text", "01:30", font, 44f, ColOffWhite, new Vector2(0f, 4f), new Vector2(130f, 64f));
                timerTxt.fontStyle = FontStyles.Bold;

                // Compact sub-label
                TextMeshProUGUI subTxt = AddTMPText(pulseRoot, "Timer_SubLabel", "TIME", font, 16f, ColElectricTurq, new Vector2(0f, -34f), new Vector2(100f, 26f));
                subTxt.characterSpacing = 6f;

                WristTimerUI ctrl = root.AddComponent<WristTimerUI>();
                ctrl.ConfigureReferences(ringFill, timerTxt, pulseRoot);

                string path = $"{PrefabFolder}/UI_001_HumanFormWristTimer.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return path;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // =====================================================================
        // 2. UI_003_RaceDashHUD.prefab (Budget <= 400 tris)
        // =====================================================================

        private static string BuildUI003RaceDashHUD(UIAtlasSprites sprites, Material uiMat, TMP_FontAsset font)
        {
            // 320 x 130 mm compact diegetic Vespa dashboard (0.32m x 0.13m) on HUD_DashAnchor
            GameObject root = CreateWorldSpaceCanvas("UI_003_RaceDashHUD", new Vector2(320f, 130f), 0.001f, addRaycaster: false);
            try
            {
                // Rounded frosted-glass backing with turquoise rim
                Image bg = AddUIImage(root.transform, "Dash_BG", sprites.RoundedPanel, Color.white, uiMat, Vector2.zero, new Vector2(316f, 126f));
                bg.type = Image.Type.Sliced;

                // Left Zone: Speedometer Number + Bar
                TextMeshProUGUI spdNum = AddTMPText(root.transform, "Speed_Value", "00", font, 46f, ColElectricTurq, new Vector2(-102f, 14f), new Vector2(96f, 54f));
                spdNum.fontStyle = FontStyles.Bold;
                AddTMPText(root.transform, "Speed_Unit", "KM/H", font, 14f, ColOffWhite, new Vector2(-102f, -16f), new Vector2(80f, 22f));

                Image spdBg = AddUIImage(root.transform, "SpeedBar_BG", sprites.PillFill, new Color(0.08f, 0.14f, 0.20f, 0.75f), uiMat, new Vector2(-102f, -40f), new Vector2(96f, 16f));
                spdBg.type = Image.Type.Sliced;

                Image spdFill = AddUIImage(spdBg.transform, "SpeedBar_Fill", sprites.PillFill, ColElectricTurq, uiMat, Vector2.zero, new Vector2(92f, 12f));
                spdFill.type = Image.Type.Filled;
                spdFill.fillMethod = Image.FillMethod.Horizontal;
                spdFill.fillOrigin = (int)Image.OriginHorizontal.Left;
                spdFill.fillAmount = 0.35f;

                // Right-Top Zone: Checkpoint Progress ("CP 0 / 3") + 3 Glowing Pip Icons
                TextMeshProUGUI cpTxt = AddTMPText(root.transform, "CP_Label", "CP 0 / 3", font, 20f, ColOffWhite, new Vector2(54f, 34f), new Vector2(160f, 30f));
                cpTxt.fontStyle = FontStyles.Bold;

                Image[] pips = new Image[3];
                for (int i = 0; i < 3; i++)
                {
                    float px = 14f + i * 40f;
                    pips[i] = AddUIImage(root.transform, $"CP_Icon_{i + 1}", sprites.DiamondPip, RaceDashHUD.ColorPipOff, uiMat, new Vector2(px, 2f), new Vector2(24f, 24f));
                    pips[i].type = Image.Type.Simple;
                }

                // Right-Bottom Zone: Lap Counter ("LAP 1 / 1") & Race Timer ("00:00.0")
                TextMeshProUGUI lapTxt = AddTMPText(root.transform, "Lap_Label", "LAP 1 / 1", font, 16f, ColGoldenSand, new Vector2(6f, -36f), new Vector2(86f, 26f));
                lapTxt.fontStyle = FontStyles.Bold;

                TextMeshProUGUI timeTxt = AddTMPText(root.transform, "RaceTime_Label", "00:00.0", font, 20f, ColOffWhite, new Vector2(100f, -36f), new Vector2(98f, 28f));
                timeTxt.fontStyle = FontStyles.Bold;

                RaceDashHUD ctrl = root.AddComponent<RaceDashHUD>();
                ctrl.ConfigureReferences(spdFill, spdNum, cpTxt, pips, lapTxt, timeTxt);

                string path = $"{PrefabFolder}/UI_003_RaceDashHUD.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return path;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // =====================================================================
        // 3. UI_004_RewardSummaryCard.prefab (Budget <= 300 tris — Pooled)
        // =====================================================================

        private static string BuildUI004RewardSummaryCard(UIAtlasSprites sprites, Material uiMat, TMP_FontAsset font)
        {
            // 860 x 520 mm floating modal card (0.86m x 0.52m at 1.8m VR distance)
            GameObject root = CreateWorldSpaceCanvas("UI_004_RewardSummaryCard", new Vector2(860f, 520f), 0.001f, addRaycaster: true);
            try
            {
                Image panelBg = AddUIImage(root.transform, "Modal_BG", sprites.RoundedPanel, Color.white, uiMat, Vector2.zero, new Vector2(850f, 510f));
                panelBg.type = Image.Type.Sliced;

                // Header ("VICTORY!" / "TIME'S UP!")
                TextMeshProUGUI header = AddTMPText(root.transform, "Header_Text", "VICTORY!", font, 64f, ColGoldenSand, new Vector2(0f, 175f), new Vector2(720f, 82f));
                header.fontStyle = FontStyles.Bold;

                // Final Race Time
                TextMeshProUGUI finalTime = AddTMPText(root.transform, "FinalTime_Text", "TIME  01:12.4", font, 34f, ColElectricTurq, new Vector2(0f, 102f), new Vector2(560f, 48f));
                finalTime.fontStyle = FontStyles.Bold;

                // Sage's Congratulatory / Retry Message
                TextMeshProUGUI body = AddTMPText(root.transform, "Message_Text", "Sage: \"Great ride, Fin!\"", font, 28f, ColOffWhite, new Vector2(0f, 34f), new Vector2(740f, 76f));
                body.textWrappingMode = TextWrappingModes.Normal;

                // Highlighted Reward Badge ("+180s Human-Form Time Unlocked!")
                Image badgeImg = AddUIImage(root.transform, "RewardBadge_BG", sprites.PillFill, new Color(0.153f, 0.682f, 0.376f, 0.28f), uiMat, new Vector2(0f, -54f), new Vector2(680f, 72f));
                badgeImg.type = Image.Type.Sliced;
                TextMeshProUGUI badgeTxt = AddTMPText(badgeImg.transform, "RewardBadge_Text", "+180s Human-Form Time Unlocked!", font, 28f, ColGoldenSand, Vector2.zero, new Vector2(650f, 56f));
                badgeTxt.fontStyle = FontStyles.Bold;

                // VR-Clickable Action Button ("Continue" / "Retry Race") — ONLY element with raycastTarget = true!
                Image btnImg = AddUIImage(root.transform, "Action_Button", sprites.PillFill, ColTropicalGreen, uiMat, new Vector2(0f, -168f), new Vector2(320f, 84f), raycastTarget: true);
                btnImg.type = Image.Type.Sliced;

                Button btn = btnImg.gameObject.AddComponent<Button>();
                btn.targetGraphic = btnImg;
                ColorBlock cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
                cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
                btn.colors = cb;

                TextMeshProUGUI btnLbl = AddTMPText(btnImg.transform, "Button_Label", "Continue", font, 34f, ColOffWhite, Vector2.zero, new Vector2(280f, 64f));
                btnLbl.fontStyle = FontStyles.Bold;

                RewardSummaryCardUI ctrl = root.AddComponent<RewardSummaryCardUI>();
                ctrl.ConfigureReferences(header, finalTime, body, badgeImg.gameObject, badgeTxt, btn, btnImg, btnLbl);

                string path = $"{PrefabFolder}/UI_004_RewardSummaryCard.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return path;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // =====================================================================
        // 4. UI_006_DialogueSubtitleBar.prefab (Budget <= 100 tris — Single Canvas)
        // =====================================================================

        private static string BuildUI006DialogueSubtitleBar(UIAtlasSprites sprites, Material uiMat, TMP_FontAsset font)
        {
            // 740 x 120 mm lazy-follow lower-FOV frosted pill bar (0.74m x 0.12m at 1.5m distance)
            GameObject root = CreateWorldSpaceCanvas("UI_006_DialogueSubtitleBar", new Vector2(740f, 120f), 0.001f, addRaycaster: false);
            try
            {
                CanvasGroup cg = root.AddComponent<CanvasGroup>();
                cg.alpha = 1f;
                cg.interactable = false;
                cg.blocksRaycasts = false;

                Image pillBg = AddUIImage(root.transform, "Subtitle_BG", sprites.RoundedPanel, Color.white, uiMat, Vector2.zero, new Vector2(732f, 114f));
                pillBg.type = Image.Type.Sliced; // crisp non-stretched turquoise rim (~56 tris total <= 100!)

                // Speaker Badge Icon (Sage)
                Image icon = AddUIImage(root.transform, "Speaker_Icon", sprites.SpeakerIcon, Color.white, uiMat, new Vector2(-304f, 0f), new Vector2(72f, 72f));
                icon.type = Image.Type.Simple;

                // Speaker Name Tag
                TextMeshProUGUI speaker = AddTMPText(root.transform, "Speaker_Name", "Sage", font, 24f, ColElectricTurq, new Vector2(-190f, 24f), new Vector2(130f, 32f));
                speaker.alignment = TextAlignmentOptions.Left;
                speaker.fontStyle = FontStyles.Bold;

                // Subtitle Text (1-2 clean readable lines)
                TextMeshProUGUI body = AddTMPText(root.transform, "Subtitle_Text", "Watch the turns!", font, 24f, ColOffWhite, new Vector2(46f, -12f), new Vector2(580f, 68f));
                body.alignment = TextAlignmentOptions.Left;
                body.textWrappingMode = TextWrappingModes.Normal;

                LazyFollowSubtitleUI ctrl = root.AddComponent<LazyFollowSubtitleUI>();
                ctrl.ConfigureReferences(cg, speaker, body);

                string path = $"{PrefabFolder}/UI_006_DialogueSubtitleBar.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return path;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // =====================================================================
        // SHARED COASTAL UI SPRITE ATLAS GENERATOR (SINGLE ATLAS & MATERIAL)
        // =====================================================================

        private static UIAtlasSprites GenerateAndSliceSharedUIAtlas()
        {
            const int W = 1024, H = 512;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            Color[] clear = new Color[W * H];
            tex.SetPixels(clear);

            // 6 clean 256x256 tiles in 4x2 grid:
            // (0,0) RoundedPanel | (1,0) WatchFace | (2,0) RadialRing | (3,0) PillFill
            // (0,1) DiamondPip   | (1,1) SpeakerIcon
            DrawRoundedRectTile(tex,   0, 0, 256, 256, radius: 44f, border: 8f, fill: ColFrostedBacking, rim: ColTurquoiseRim);
            DrawCircleWatchTile(tex, 256, 0, 256, 256, outerR: 118f, rimW: 10f, fill: HexAlpha("#1E3141", 0.84f), rim: ColTurquoiseRim);
            DrawRadialRingTile (tex, 512, 0, 256, 256, outerR: 116f, innerR: 92f);
            DrawRoundedRectTile(tex, 768, 0, 256, 256, radius: 44f, border: 6f, fill: Color.white, rim: new Color(1f, 1f, 1f, 0.92f));
            DrawDiamondPipTile (tex,   0, 256, 256, 256);
            DrawSpeakerIconTile(tex, 256, 256, 256, 256);

            tex.Apply();
            File.WriteAllBytes(AtlasPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceUpdate);

            TextureImporter ti = AssetImporter.GetAtPath(AtlasPath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Multiple;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = true;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = 1024;

#pragma warning disable CS0618
                ti.spritesheet = new SpriteMetaData[]
                {
                    new SpriteMetaData { name = "Sprite_RoundedPanel", rect = new Rect(  0,   0, 256, 256), pivot = new Vector2(0.5f, 0.5f), border = new Vector4(64, 64, 64, 64) },
                    new SpriteMetaData { name = "Sprite_WatchFace",    rect = new Rect(256,   0, 256, 256), pivot = new Vector2(0.5f, 0.5f), border = Vector4.zero },
                    new SpriteMetaData { name = "Sprite_RadialRing",   rect = new Rect(512,   0, 256, 256), pivot = new Vector2(0.5f, 0.5f), border = Vector4.zero },
                    new SpriteMetaData { name = "Sprite_PillFill",     rect = new Rect(768,   0, 256, 256), pivot = new Vector2(0.5f, 0.5f), border = new Vector4(48, 48, 48, 48) },
                    new SpriteMetaData { name = "Sprite_DiamondPip",   rect = new Rect(  0, 256, 256, 256), pivot = new Vector2(0.5f, 0.5f), border = Vector4.zero },
                    new SpriteMetaData { name = "Sprite_SpeakerIcon",  rect = new Rect(256, 256, 256, 256), pivot = new Vector2(0.5f, 0.5f), border = Vector4.zero }
                };
#pragma warning restore CS0618
                ti.SaveAndReimport();
            }

            UnityEngine.Object[] loaded = AssetDatabase.LoadAllAssetsAtPath(AtlasPath);
            var map = new Dictionary<string, Sprite>();
            foreach (UnityEngine.Object o in loaded)
            {
                if (o is Sprite sp) map[sp.name] = sp;
            }

            return new UIAtlasSprites
            {
                RoundedPanel = map.TryGetValue("Sprite_RoundedPanel", out Sprite s0) ? s0 : null,
                WatchFace    = map.TryGetValue("Sprite_WatchFace", out Sprite s1) ? s1 : null,
                RadialRing   = map.TryGetValue("Sprite_RadialRing", out Sprite s2) ? s2 : null,
                PillFill     = map.TryGetValue("Sprite_PillFill", out Sprite s3) ? s3 : null,
                DiamondPip   = map.TryGetValue("Sprite_DiamondPip", out Sprite s4) ? s4 : null,
                SpeakerIcon  = map.TryGetValue("Sprite_SpeakerIcon", out Sprite s5) ? s5 : null
            };
        }

        private static void DrawRoundedRectTile(Texture2D tex, int ox, int oy, int w, int h, float radius, float border, Color fill, Color rim)
        {
            float halfW = w * 0.5f - 6f;
            float halfH = h * 0.5f - 6f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector2 p = new Vector2(x - w * 0.5f, y - h * 0.5f);
                    Vector2 q = new Vector2(Mathf.Abs(p.x) - (halfW - radius), Mathf.Abs(p.y) - (halfH - radius));
                    float d = Mathf.Sqrt(Mathf.Max(q.x, 0f) * Mathf.Max(q.x, 0f) + Mathf.Max(q.y, 0f) * Mathf.Max(q.y, 0f))
                              + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;

                    if (d <= 1.5f)
                    {
                        float aa = Mathf.Clamp01(1f - (d / 1.5f));
                        Color c = (d > -border) ? rim : fill;
                        // Subtle top coastal highlight gradient
                        if (d <= -border)
                        {
                            float topGlow = Mathf.Clamp01((y / (float)h - 0.5f) * 0.25f);
                            c = Color.Lerp(c, new Color(c.r + 0.08f, c.g + 0.12f, c.b + 0.12f, c.a), topGlow);
                        }
                        c.a *= aa;
                        tex.SetPixel(ox + x, oy + y, c);
                    }
                }
            }
        }

        private static void DrawCircleWatchTile(Texture2D tex, int ox, int oy, int w, int h, float outerR, float rimW, Color fill, Color rim)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.5f, h * 0.5f)) - outerR;
                    if (d <= 1.5f)
                    {
                        float aa = Mathf.Clamp01(1f - (d / 1.5f));
                        Color c = (d > -rimW) ? rim : fill;
                        c.a *= aa;
                        tex.SetPixel(ox + x, oy + y, c);
                    }
                }
            }
        }

        private static void DrawRadialRingTile(Texture2D tex, int ox, int oy, int w, int h, float outerR, float innerR)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.5f, h * 0.5f));
                    float aOut = Mathf.Clamp01((outerR - r) / 2f + 0.5f);
                    float aIn  = Mathf.Clamp01((r - innerR) / 2f + 0.5f);
                    float a = Mathf.Min(aOut, aIn);
                    if (a > 0.001f)
                        tex.SetPixel(ox + x, oy + y, new Color(1f, 1f, 1f, a));
                }
            }
        }

        private static void DrawDiamondPipTile(Texture2D tex, int ox, int oy, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector2 p = new Vector2(Mathf.Abs(x - w * 0.5f), Mathf.Abs(y - h * 0.5f));
                    float d = (p.x + p.y) - 96f;
                    if (d <= 2f)
                    {
                        float aa = Mathf.Clamp01(1f - (d / 2f));
                        tex.SetPixel(ox + x, oy + y, new Color(1f, 1f, 1f, aa));
                    }
                }
            }
        }

        private static void DrawSpeakerIconTile(Texture2D tex, int ox, int oy, int w, int h)
        {
            // Friendly coastal sea-turtle shell badge icon for Sage
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.5f, h * 0.5f));
                    if (r <= 116f)
                    {
                        float aa = Mathf.Clamp01((116f - r) / 2f);
                        Color c = (r > 100f) ? ColGoldenSand : (r > 78f ? ColTropicalGreen : ColTurquoiseRim);
                        // Cute stylized hex shell center highlight
                        if (r < 42f) c = ColGoldenSand;
                        c.a = aa;
                        tex.SetPixel(ox + x, oy + y, c);
                    }
                }
            }
        }

        private static Material CreateSharedUIMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                Shader uiShader = Shader.Find("UI/Default");
                mat = new Material(uiShader);
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =====================================================================
        // CANVAS & COMPONENT HELPERS
        // =====================================================================

        private static GameObject CreateWorldSpaceCanvas(string name, Vector2 sizePx, float vrScale, bool addRaycaster)
        {
            GameObject go = new GameObject(name);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = sizePx;
            rt.localScale = Vector3.one * vrScale;

            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;

            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.dynamicPixelsPerUnit = 10f;

            if (addRaycaster)
            {
                // Prefer XR Interaction Toolkit TrackedDeviceGraphicRaycaster if installed; otherwise GraphicRaycaster
                Type xriRaycaster = Type.GetType("UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster, Unity.XR.Interaction.Toolkit");
                if (xriRaycaster != null)
                {
                    go.AddComponent(xriRaycaster);
                }
                else
                {
                    go.AddComponent<GraphicRaycaster>();
                }
            }

            return go;
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchoredPos, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        private static Image AddUIImage(Transform parent, string name, Sprite sprite, Color color, Material mat, Vector2 pos, Vector2 size, bool raycastTarget = false)
        {
            RectTransform rt = CreateRect(name, parent, pos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.material = mat;
            img.raycastTarget = raycastTarget;
            return img;
        }

        private static TextMeshProUGUI AddTMPText(Transform parent, string name, string text, TMP_FontAsset font, float fontSize, Color color, Vector2 pos, Vector2 size)
        {
            RectTransform rt = CreateRect(name, parent, pos, size);
            TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;

            // Zero-extra-triangle crisp VR drop shadow via TMP SDF Underlay
            if (font != null && font.material != null)
            {
                string tmpMatPath = $"{AssetRoot}/Mat_Track1_TMP_DropShadow.mat";
                Material tmpMat = AssetDatabase.LoadAssetAtPath<Material>(tmpMatPath);
                if (tmpMat == null)
                {
                    tmpMat = new Material(font.material);
                    tmpMat.EnableKeyword("UNDERLAY_ON");
                    tmpMat.SetColor("_UnderlayColor", ColDropShadow);
                    tmpMat.SetFloat("_UnderlayOffsetX", 0.45f);
                    tmpMat.SetFloat("_UnderlayOffsetY", -0.45f);
                    tmpMat.SetFloat("_UnderlayDilate", 0.15f);
                    tmpMat.SetFloat("_UnderlaySoftness", 0.25f);
                    AssetDatabase.CreateAsset(tmpMat, tmpMatPath);
                }
                tmp.fontSharedMaterial = tmpMat;
            }

            return tmp;
        }

        private static TMP_FontAsset FindCoastalTMPFont()
        {
            // Prefer chunky friendly coastal font (Baloo), fallback to Roboto-Bold or any TMP_FontAsset
            string[] preferred =
            {
                "Assets/Skyden_Games/Free_Casual_GUI/Demo/Fonts/Baloo/Baloo-Regular SDF.asset",
                "Packages/com.meta.xr.sdk.interaction/Runtime/Sample/Fonts/Roboto-Bold SDF.asset"
            };
            foreach (string p in preferred)
            {
                TMP_FontAsset f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(p);
                if (f != null) return f;
            }
            string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset");
            if (guids.Length > 0)
                return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
            return null;
        }

        private static int EstimateUITriangles(GameObject prefab)
        {
            if (prefab == null) return 0;
            int tris = 0;
            foreach (Image img in prefab.GetComponentsInChildren<Image>(true))
            {
                if (img.type == Image.Type.Sliced) tris += 18;
                else if (img.type == Image.Type.Filled && img.fillMethod == Image.FillMethod.Radial360) tris += 8;
                else tris += 2;
            }
            foreach (TextMeshProUGUI tmp in prefab.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                int visibleChars = 0;
                if (!string.IsNullOrEmpty(tmp.text))
                {
                    foreach (char c in tmp.text)
                        if (!char.IsWhiteSpace(c)) visibleChars++;
                }
                // Each TMP glyph = 2 tris (plus Shadow duplicates geometry -> x2)
                int mult = tmp.GetComponent<Shadow>() != null ? 4 : 2;
                tris += visibleChars * mult;
            }
            return tris;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }

        private static Color HexAlpha(string hex, float alpha)
        {
            Color c = Hex(hex);
            c.a = alpha;
            return c;
        }
    }
}
