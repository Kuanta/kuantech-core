using System;
using System.Collections.Generic;
using Kuantech.Utils.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Kuantech.RogueLike
{
    /// <summary>
    /// Paints one graphic of a perk card from the perk's main color. Every graphic that should follow
    /// the perk's color gets one of these, and each decides for itself how its colors derive from the
    /// main one (a darker title ribbon, a lighter title text, a gradient body...). The card finds all of
    /// them and calls <see cref="Colorify"/>.
    ///
    /// Works on any Graphic, text included. With a <see cref="UIGradient"/> on the same object the start
    /// and end colors drive the gradient; without one the graphic gets the start color only.
    /// </summary>
    [AddComponentMenu("Kuantech/RogueLike/Perk Colorifier")]
    public class PerkColorifier : MonoBehaviour
    {
        /// <summary>A change in hue, saturation and value; applied on top of the perk's main color.</summary>
        [Serializable]
        public struct HsvShift
        {
            [Tooltip("Hue turn, 1 = a full circle. Small values (0.02) warm or cool the color a little.")]
            [Range(-0.5f, 0.5f)] public float Hue;
            [Tooltip("Added to saturation. Negative = paler.")]
            [Range(-1f, 1f)] public float Saturation;
            [Tooltip("Added to value (brightness). Negative = darker, positive = lighter.")]
            [Range(-1f, 1f)] public float Value;

            [Header("Floors (0 = off)")]
            [Tooltip("Saturation never goes below this, after the shift. For parts that must stay vivid " +
                     "whatever the perk's color is, like the icon frame.")]
            [Range(0f, 1f)] public float MinSaturation;
            [Tooltip("Value (brightness) never goes below this, after the shift. A shift alone can't make a " +
                     "frame pop on a dull color; a floor can.")]
            [Range(0f, 1f)] public float MinValue;

            public Color Apply(Color color)
            {
                Color.RGBToHSV(color, out float h, out float s, out float v);

                // White, grays and black have no hue (RGBToHSV hands back 0 = red). Adding saturation
                // to them would paint them red/pink, so they stay colorless and only brightness applies.
                bool colorless = s < 0.02f;
                if (!colorless)
                {
                    h = Mathf.Repeat(h + Hue, 1f);
                    s = Mathf.Clamp01(Mathf.Max(s + Saturation, MinSaturation));
                }
                v = Mathf.Clamp01(Mathf.Max(v + Value, MinValue));
                Color result = Color.HSVToRGB(h, s, v);
                result.a = color.a;
                return result;
            }
        }

        [Tooltip("Which color of the perk's palette this part is painted from: 0 = Main Color, 1 = the first " +
                 "Additional Color, 2 = the second... No color at that index: Main Color is used.")]
        [SerializeField, Min(0)] private int ColorIndex = 0;

        [Header("Start color (bottom of a gradient, or the only color)")]
        [SerializeField] private HsvShift StartShift;

        [Header("End color (top of a gradient)")]
        [Tooltip("Only used when the object has a UIGradient.")]
        [SerializeField] private HsvShift EndShift;

        [Tooltip("Alpha the colors end up with. The perk's own color alpha is ignored, as an unset color has none.")]
        [SerializeField, Range(0f, 1f)] private float Alpha = 1f;

        private Graphic _graphic;
        private UIGradient _gradient;

        /// <param name="palette">The perk's colors: [Main, Additional 0, Additional 1...]. This part uses the one at
        /// <see cref="ColorIndex"/>; Main (index 0) when there is none there or it was left empty.</param>
        public void Colorify(IReadOnlyList<Color> palette)
        {
            if (palette == null || palette.Count == 0) return;
            if (_graphic == null) _graphic = GetComponent<Graphic>();
            if (_graphic == null) return;
            if (_gradient == null) _gradient = GetComponent<UIGradient>();

            Color mainColor = palette[0];
            if (ColorIndex > 0 && ColorIndex < palette.Count && !IsUnset(palette[ColorIndex]))
            {
                mainColor = palette[ColorIndex];
            }

            mainColor.a = Alpha;
            Color start = StartShift.Apply(mainColor);

            if (_gradient != null)
            {
                // The gradient multiplies with the graphic's own color, so that stays white or the
                // color would be applied twice.
                Color graphicColor = Color.white;
                graphicColor.a = _graphic.color.a;
                _graphic.color = graphicColor;
                _gradient.SetColors(start, EndShift.Apply(mainColor));
            }
            else
            {
                _graphic.color = start;
            }
        }

        /// <summary>A color slot left at its default (all zero) counts as not set.</summary>
        public static bool IsUnset(Color color) => color.r + color.g + color.b <= 0f;
    }
}
