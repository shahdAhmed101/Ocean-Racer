using System.Collections.Generic;
using UnityEngine;

namespace OceanRacer.Vehicles
{
    public enum VespaV1PaintPreset
    {
        CoralRed,
        OceanTurquoise,
        SunnySand,
        SeafoamGreen,
        Custom
    }

    /// <summary>
    /// MaterialPropertyBlock-based body paint color swapper for VEH-001: Vespa v1 Basic.
    /// Targets URP's _BaseColor property on painted renderers only (Body_Chassis, Front_Mudguard,
    /// Handlebar_Cowling) without duplicating materials, preserving GPU Instancing and SRP Batcher.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class VespaColorSwapMPB : MonoBehaviour
    {
        public static readonly Color PresetCoralRed       = new Color(0.910f, 0.435f, 0.322f, 1f); // #E86F52
        public static readonly Color PresetOceanTurquoise = new Color(0.000f, 0.776f, 0.843f, 1f); // #00C6D7
        public static readonly Color PresetSunnySand      = new Color(0.910f, 0.722f, 0.420f, 1f); // #E8B86B
        public static readonly Color PresetSeafoamGreen   = new Color(0.153f, 0.682f, 0.376f, 1f); // #27AE60

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Header("Body Paint Color (MPB)")]
        [SerializeField] private VespaV1PaintPreset paintPreset = VespaV1PaintPreset.CoralRed;
        [SerializeField] private Color bodyColor = new Color(0.910f, 0.435f, 0.322f, 1f); // #E86F52

        [Header("Painted Body Renderers")]
        [Tooltip("Only painted parts (Body_Chassis, Front_Mudguard, Handlebar_Cowling) are tinted.")]
        [SerializeField] private Renderer[] paintedRenderers;

        private MaterialPropertyBlock _mpb;

        public Color BodyColor => bodyColor;
        public VespaV1PaintPreset PaintPreset => paintPreset;

        private void OnEnable()
        {
            SyncPresetToColor();
            ApplyBodyColor();
        }

        private void OnValidate()
        {
            SyncPresetToColor();
            ApplyBodyColor();
        }

        /// <summary>
        /// Sets a custom body paint color at runtime or in Editor via MaterialPropertyBlock.
        /// </summary>
        public void SetBodyColor(Color newColor)
        {
            paintPreset = VespaV1PaintPreset.Custom;
            bodyColor = newColor;
            ApplyBodyColor();
        }

        /// <summary>
        /// Applies one of the built-in Ocean Racer paint presets via MaterialPropertyBlock.
        /// </summary>
        public void SetPreset(VespaV1PaintPreset preset)
        {
            paintPreset = preset;
            SyncPresetToColor();
            ApplyBodyColor();
        }

        public void SetPaintedRenderers(Renderer[] renderers)
        {
            paintedRenderers = renderers;
            ApplyBodyColor();
        }

        private void SyncPresetToColor()
        {
            switch (paintPreset)
            {
                case VespaV1PaintPreset.CoralRed:       bodyColor = PresetCoralRed; break;
                case VespaV1PaintPreset.OceanTurquoise: bodyColor = PresetOceanTurquoise; break;
                case VespaV1PaintPreset.SunnySand:      bodyColor = PresetSunnySand; break;
                case VespaV1PaintPreset.SeafoamGreen:   bodyColor = PresetSeafoamGreen; break;
                case VespaV1PaintPreset.Custom:         break;
            }
        }

        public void ApplyBodyColor()
        {
            if (paintedRenderers == null || paintedRenderers.Length == 0)
            {
                AutoCollectPaintedRenderers();
            }
            if (paintedRenderers == null || paintedRenderers.Length == 0) return;

            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            for (int i = 0; i < paintedRenderers.Length; i++)
            {
                Renderer r = paintedRenderers[i];
                if (r == null) continue;

                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, bodyColor);
                r.SetPropertyBlock(_mpb);
            }
        }

        private void AutoCollectPaintedRenderers()
        {
            var found = new List<Renderer>();
            Renderer[] all = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Material mat = all[i].sharedMaterial;
                if (mat != null && mat.name.Contains("VEH001_BodyPaint"))
                {
                    found.Add(all[i]);
                }
            }
            paintedRenderers = found.ToArray();
        }
    }
}
