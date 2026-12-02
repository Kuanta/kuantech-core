using UnityEngine;
using UnityEngine.UI;

namespace Kuantech.Utils.UI
{
    /// <summary>
    /// Two-color gradient for any uGUI Graphic (Image, RawImage...), applied through vertex colors.
    ///
    /// The gradient is MULTIPLIED with the graphic's own color and the sprite, so use it on a white
    /// sprite (or leave Graphic.color white) and the gradient shows as-is. It works on sliced images
    /// too: each vertex is colored by where it sits inside the rect, not by its index.
    /// </summary>
    [AddComponentMenu("Kuantech/UI/UI Gradient")]
    [RequireComponent(typeof(Graphic))]
    public class UIGradient : BaseMeshEffect
    {
        [SerializeField] private Color StartColor = Color.white;
        [SerializeField] private Color EndColor = Color.white;

        [Tooltip("Direction the gradient runs in, in degrees. 90 = Start at the bottom, End at the top. " +
                 "0 = Start at the left, End at the right.")]
        [SerializeField, Range(0f, 360f)] private float Angle = 90f;

        public Color Start => StartColor;
        public Color End => EndColor;

        /// <summary>Sets both colors at once and refreshes the graphic.</summary>
        public void SetColors(Color start, Color end)
        {
            StartColor = start;
            EndColor = end;
            Refresh();
        }

        public void SetAngle(float angle)
        {
            Angle = angle;
            Refresh();
        }

        public void Refresh()
        {
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;

            Rect rect = graphic.rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;

            float radians = Angle * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));

            // Project the rect's corners on the direction, so the gradient spans the whole rect
            // from corner to corner whatever the angle.
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector2 corner = new Vector2(
                    (i & 1) == 0 ? rect.xMin : rect.xMax,
                    (i & 2) == 0 ? rect.yMin : rect.yMax);
                float d = Vector2.Dot(corner, dir);
                if (d < min) min = d;
                if (d > max) max = d;
            }
            float range = max - min;
            if (range <= Mathf.Epsilon) return;

            UIVertex vertex = default;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref vertex, i);
                float t = Mathf.Clamp01((Vector2.Dot(vertex.position, dir) - min) / range);
                Color gradient = Color.Lerp(StartColor, EndColor, t);
                vertex.color = (Color)vertex.color * gradient;
                vh.SetUIVertex(vertex, i);
            }
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            Refresh();
        }
#endif
    }
}
