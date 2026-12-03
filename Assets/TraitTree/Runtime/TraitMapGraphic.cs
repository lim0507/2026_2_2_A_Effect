using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SkillTree.Traits
{
    // Draws the placeholder vector artwork without loading any textures or shaders.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TraitMapGraphic : MaskableGraphic
    {
        [Serializable]
        public struct StaticLink
        {
            public Vector2 From;
            public Vector2 To;

            public StaticLink(Vector2 from, Vector2 to)
            {
                From = from;
                To = to;
            }
        }

        private enum Shape { None, Icon, Grid, Links }

        [SerializeField] private Shape shape;
        [SerializeField] private string iconKey;
        [SerializeField] private float iconSize;
        [SerializeField] private List<StaticLink> staticLinks = new();

        internal static readonly Color32 LockedLinkColor = new(63, 83, 110, 255);
        internal Action<VertexHelper> Paint;

        public void SetStaticIcon(string icon, float size)
        {
            shape = Shape.Icon;
            iconKey = icon;
            iconSize = size;
            SetVerticesDirty();
        }

        public void SetStaticGrid()
        {
            shape = Shape.Grid;
            SetVerticesDirty();
        }

        public void SetStaticLinks(List<StaticLink> previewLinks)
        {
            shape = Shape.Links;
            staticLinks = previewLinks ?? new List<StaticLink>();
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (Paint != null)
            {
                Paint(vertices);
                return;
            }

            switch (shape)
            {
                case Shape.Icon:
                    Icon(vertices, iconKey, iconSize, color);
                    break;
                case Shape.Grid:
                    Rect bounds = rectTransform.rect;
                    for (float y = bounds.yMin + 15; y < bounds.yMax - 9; y += 27)
                        for (float x = bounds.xMin + 15; x < bounds.xMax - 9; x += 27)
                            Dot(vertices, new Vector2(x, y), 1.15f, color);
                    break;
                case Shape.Links:
                    foreach (StaticLink link in staticLinks)
                        DashedLine(vertices, link.From, link.To, LockedLinkColor);
                    break;
            }
        }

        internal static void DashedLine(VertexHelper vertices, Vector2 from, Vector2 to, Color32 tint)
        {
            float length = Vector2.Distance(from, to);
            if (float.IsNaN(length) || float.IsInfinity(length) || length <= 0) return;
            const int maxDashes = 128;
            float spacing = Mathf.Max(13f, length / maxDashes);
            float dashLength = spacing * (7f / 13f);
            int dashCount = Mathf.Min(maxDashes, Mathf.CeilToInt(length / spacing));
            for (int i = 0; i < dashCount; i++)
            {
                float distance = i * spacing;
                Line(vertices, Vector2.Lerp(from, to, distance / length),
                    Vector2.Lerp(from, to, Mathf.Min(distance + dashLength, length) / length), 1.4f, tint);
            }
        }

        internal static void Dot(VertexHelper vertices, Vector2 center, float radius, Color32 tint)
        {
            int start = vertices.currentVertCount;
            vertices.AddVert(center, tint, Vector2.zero);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                vertices.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, tint, Vector2.zero);
            }

            for (int i = 0; i < 8; i++)
                vertices.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 8);
        }

        internal static void Line(VertexHelper vertices, Vector2 start, Vector2 end, float width, Color32 tint)
        {
            Vector2 delta = end - start;
            if (delta.sqrMagnitude < 0.0001f) return;
            Vector2 normal = new Vector2(-delta.y, delta.x).normalized * (width * 0.5f);
            int index = vertices.currentVertCount;
            vertices.AddVert(start - normal, tint, Vector2.zero);
            vertices.AddVert(start + normal, tint, Vector2.zero);
            vertices.AddVert(end + normal, tint, Vector2.zero);
            vertices.AddVert(end - normal, tint, Vector2.zero);
            vertices.AddTriangle(index, index + 1, index + 2);
            vertices.AddTriangle(index, index + 2, index + 3);
        }

        internal static void Icon(VertexHelper vertices, string icon, float size, Color32 tint)
        {
            const float stroke = 0.13f;
            void Shape(params Vector2[] points)
            {
                for (int i = 1; i < points.Length; i++)
                    Line(vertices, points[i - 1] * size, points[i] * size, stroke * size, tint);
            }

            static Vector2 P(float x, float y) => new(x, y);
            switch (icon?.Trim().ToLowerInvariant())
            {
                case "strike":
                    Shape(P(0.32f, 0.84f), P(-0.56f, -0.06f), P(-0.01f, -0.06f),
                        P(-0.32f, -0.84f), P(0.56f, 0.12f), P(0.02f, 0.12f), P(0.32f, 0.84f));
                    break;
                case "shield":
                    Shape(P(-0.59f, 0.65f), P(0.59f, 0.65f), P(0.52f, -0.22f),
                        P(0f, -0.78f), P(-0.52f, -0.22f), P(-0.59f, 0.65f));
                    Shape(P(-0.24f, -0.01f), P(-0.02f, -0.24f), P(0.31f, 0.22f));
                    break;
                case "focus":
                    Shape(P(-0.73f, 0.25f), P(-0.73f, 0.73f), P(-0.25f, 0.73f));
                    Shape(P(0.25f, 0.73f), P(0.73f, 0.73f), P(0.73f, 0.25f));
                    Shape(P(0.73f, -0.25f), P(0.73f, -0.73f), P(0.25f, -0.73f));
                    Shape(P(-0.25f, -0.73f), P(-0.73f, -0.73f), P(-0.73f, -0.25f));
                    Dot(vertices, Vector2.zero, size * 0.25f, tint);
                    break;
                case "wing":
                    Shape(P(-0.81f, -0.36f), P(-0.15f, 0.45f), P(0.02f, 0.03f),
                        P(0.82f, 0.55f), P(0.37f, -0.31f), P(-0.81f, -0.36f));
                    break;
                case "leaf":
                    Shape(P(-0.61f, -0.49f), P(-0.56f, 0.17f), P(-0.04f, 0.53f),
                        P(0.69f, 0.68f), P(0.53f, -0.06f), P(0.13f, -0.47f), P(-0.61f, -0.49f));
                    Shape(P(-0.72f, -0.72f), P(0.25f, 0.23f));
                    break;
                case "star":
                    Shape(P(0f, 0.83f), P(0.22f, 0.23f), P(0.82f, 0f), P(0.22f, -0.23f),
                        P(0f, -0.83f), P(-0.22f, -0.23f), P(-0.82f, 0f), P(-0.22f, 0.23f), P(0f, 0.83f));
                    break;
                default:
                    Shape(P(0f, 0.89f), P(0.77f, 0.43f), P(0.77f, -0.43f), P(0f, -0.89f),
                        P(-0.77f, -0.43f), P(-0.77f, 0.43f), P(0f, 0.89f));
                    Dot(vertices, Vector2.zero, size * 0.29f, tint);
                    break;
            }
        }
    }
}
