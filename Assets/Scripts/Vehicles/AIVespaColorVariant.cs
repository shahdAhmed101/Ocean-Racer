using System.Collections.Generic;
using UnityEngine;

namespace OceanRacer.Vehicles
{
    public enum RivalPaintPreset
    {
        ElectricTurquoise,
        CoralOrange,
        SunnyYellow,
        Custom
    }

    /// <summary>
    /// Applies per-instance body paint tinting via MaterialPropertyBlock on URP Lit materials.
    /// Preserves GPU Instancing across all AI Opponent Vespa instances without duplicating materials.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class AIVespaColorVariant : MonoBehaviour
    {
        public static readonly Color ColorElectricTurquoise = new Color(0.000f, 0.776f, 0.843f, 1f); // #00C6D7
        public static readonly Color ColorCoralOrange       = new Color(0.910f, 0.478f, 0.282f, 1f); // #E87A48
        public static readonly Color ColorSunnyYellow       = new Color(0.910f, 0.722f, 0.420f, 1f); // #E8B86B

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Header("Rival Paint Variant")]
        [SerializeField] private RivalPaintPreset preset = RivalPaintPreset.ElectricTurquoise;
        [SerializeField] private Color customColor = new Color(0.000f, 0.776f, 0.843f, 1f);

        [Header("Painted Renderers (Auto-Populated)")]
        [SerializeField] private Renderer[] paintRenderers;

        private MaterialPropertyBlock _mpb;

        private void OnEnable()
        {
            ApplyColor();
        }

        private void OnValidate()
        {
            ApplyColor();
        }

        public void SetPreset(RivalPaintPreset newPreset)
        {
            preset = newPreset;
            ApplyColor();
        }

        public void SetCustomColor(Color color)
        {
            preset = RivalPaintPreset.Custom;
            customColor = color;
            ApplyColor();
        }

        public void SetPaintRenderers(Renderer[] renderers)
        {
            paintRenderers = renderers;
            ApplyColor();
        }

        public Color GetActiveColor()
        {
            switch (preset)
            {
                case RivalPaintPreset.ElectricTurquoise: return ColorElectricTurquoise;
                case RivalPaintPreset.CoralOrange:       return ColorCoralOrange;
                case RivalPaintPreset.SunnyYellow:       return ColorSunnyYellow;
                default:                                 return customColor;
            }
        }

        public void ApplyColor()
        {
            if (paintRenderers == null || paintRenderers.Length == 0)
            {
                AutoCollectPaintRenderers();
            }
            if (paintRenderers == null || paintRenderers.Length == 0) return;

            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            Color targetColor = GetActiveColor();
            for (int i = 0; i < paintRenderers.Length; i++)
            {
                Renderer r = paintRenderers[i];
                if (r == null) continue;

                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, targetColor);
                r.SetPropertyBlock(_mpb);
            }
        }

        private void AutoCollectPaintRenderers()
        {
            var found = new List<Renderer>();
            Renderer[] all = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Material mat = all[i].sharedMaterial;
                if (mat != null && mat.name.Contains("BodyPaint"))
                {
                    found.Add(all[i]);
                }
            }
            paintRenderers = found.ToArray();
        }
    }
}
