using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shashmaty.View
{
    /// <summary>Процедурные меши: тела вращения, плоские Quad'ы и стилизованный конь.</summary>
    public static class MeshFactory
    {
        /// <summary>Тело вращения по профилю (радиус, высота), снизу вверх.</summary>
        public static Mesh CreateLathe(IList<Vector2> profile, int segments = 32)
        {
            if (profile == null || profile.Count < 2)
            {
                throw new ArgumentException("Профиль должен содержать минимум две точки");
            }
            int rings = profile.Count;
            var vertices = new List<Vector3>(rings * (segments + 1));
            var uvs = new List<Vector2>(rings * (segments + 1));
            var triangles = new List<int>((rings - 1) * segments * 6);

            for (int i = 0; i < rings; i++)
            {
                float radius = Mathf.Max(0f, profile[i].x);
                float y = profile[i].y;
                for (int j = 0; j <= segments; j++)
                {
                    float angle = (float)j / segments * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius));
                    uvs.Add(new Vector2((float)j / segments, (float)i / (rings - 1)));
                }
            }

            int row = segments + 1;
            for (int i = 0; i < rings - 1; i++)
            {
                for (int j = 0; j < segments; j++)
                {
                    int a = i * row + j;
                    int b = (i + 1) * row + j;
                    int c = i * row + j + 1;
                    int d = (i + 1) * row + j + 1;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);
                    triangles.Add(c);
                    triangles.Add(b);
                    triangles.Add(d);
                }
            }

            var mesh = new Mesh { name = "Lathe" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Плоский квадрат в плоскости XZ с нормалью вверх, UV от 0 до 1.</summary>
        public static Mesh CreateGroundQuad(float size, float aspectX = 1f, float aspectZ = 1f)
        {
            float hx = size * aspectX * 0.5f;
            float hz = size * aspectZ * 0.5f;
            var mesh = new Mesh { name = "GroundQuad" };
            mesh.SetVertices(new List<Vector3>
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3(-hx, 0f, hz),
                new Vector3(hx, 0f, hz),
                new Vector3(hx, 0f, -hz)
            });
            mesh.SetUVs(0, new List<Vector2>
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Вертикальный Quad в плоскости XY (для фонового градиента).</summary>
        public static Mesh CreateVerticalQuad(float width, float height)
        {
            float hw = width * 0.5f;
            float hh = height * 0.5f;
            var mesh = new Mesh { name = "VerticalQuad" };
            mesh.SetVertices(new List<Vector3>
            {
                new Vector3(-hw, -hh, 0f),
                new Vector3(-hw, hh, 0f),
                new Vector3(hw, hh, 0f),
                new Vector3(hw, -hh, 0f)
            });
            mesh.SetUVs(0, new List<Vector2>
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Выдавливает плоский силуэт (например, голову коня) в объёмную деталь.
        /// Толщина распределяется симметрично относительно z = 0.
        /// </summary>
        public static Mesh CreateExtrudedPolygon(IList<Vector2> polygon, float thickness)
        {
            var pts = new List<Vector2>(polygon);
            if (SignedArea(pts) < 0f)
            {
                pts.Reverse();
            }
            List<int> caps = Triangulate(pts);
            float half = thickness * 0.5f;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            // Задняя грань (z = +half) — обычный порядок CCW в XY.
            int backStart = vertices.Count;
            for (int i = 0; i < pts.Count; i++)
            {
                vertices.Add(new Vector3(pts[i].x, pts[i].y, half));
            }
            for (int i = 0; i < caps.Count; i += 3)
            {
                triangles.Add(backStart + caps[i]);
                triangles.Add(backStart + caps[i + 1]);
                triangles.Add(backStart + caps[i + 2]);
            }

            // Передняя грань (z = -half) — обратный порядок.
            int frontStart = vertices.Count;
            for (int i = 0; i < pts.Count; i++)
            {
                vertices.Add(new Vector3(pts[i].x, pts[i].y, -half));
            }
            for (int i = 0; i < caps.Count; i += 3)
            {
                triangles.Add(frontStart + caps[i]);
                triangles.Add(frontStart + caps[i + 2]);
                triangles.Add(frontStart + caps[i + 1]);
            }

            // Боковые грани: у каждой своя пара вершин, чтобы рёбра оставались чёткими.
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 a = pts[i];
                Vector2 b = pts[(i + 1) % pts.Count];
                int start = vertices.Count;
                vertices.Add(new Vector3(a.x, a.y, -half)); // 0: A front
                vertices.Add(new Vector3(b.x, b.y, -half)); // 1: B front
                vertices.Add(new Vector3(a.x, a.y, half));  // 2: A back
                vertices.Add(new Vector3(b.x, b.y, half));  // 3: B back
                triangles.Add(start + 0);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
                triangles.Add(start + 1);
                triangles.Add(start + 3);
                triangles.Add(start + 2);
            }

            var mesh = new Mesh { name = "ExtrudedPolygon" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float SignedArea(IList<Vector2> pts)
        {
            float area = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 a = pts[i];
                Vector2 b = pts[(i + 1) % pts.Count];
                area += a.x * b.y - b.x * a.y;
            }
            return area * 0.5f;
        }

        private static float Cross(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }

        private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, p - a);
            float d2 = Cross(c - b, p - b);
            float d3 = Cross(a - c, p - c);
            bool hasNegative = d1 < -1e-6f || d2 < -1e-6f || d3 < -1e-6f;
            bool hasPositive = d1 > 1e-6f || d2 > 1e-6f || d3 > 1e-6f;
            return !(hasNegative && hasPositive);
        }

        /// <summary>Триангуляция простого многоугольника методом отрезания ушей.</summary>
        private static List<int> Triangulate(List<Vector2> pts)
        {
            var indices = new List<int>();
            for (int i = 0; i < pts.Count; i++) indices.Add(i);
            var result = new List<int>();
            int guard = 0;
            while (indices.Count > 3 && guard++ < 4096)
            {
                bool cut = false;
                for (int i = 0; i < indices.Count; i++)
                {
                    int ia = indices[(i - 1 + indices.Count) % indices.Count];
                    int ib = indices[i];
                    int ic = indices[(i + 1) % indices.Count];
                    Vector2 a = pts[ia], b = pts[ib], c = pts[ic];
                    if (Cross(b - a, c - b) <= 1e-7f)
                    {
                        continue; // вогнутая или вырожденная вершина
                    }
                    bool contains = false;
                    for (int k = 0; k < indices.Count; k++)
                    {
                        int ik = indices[k];
                        if (ik == ia || ik == ib || ik == ic) continue;
                        if (PointInTriangle(pts[ik], a, b, c))
                        {
                            contains = true;
                            break;
                        }
                    }
                    if (contains) continue;
                    result.Add(ia);
                    result.Add(ib);
                    result.Add(ic);
                    indices.RemoveAt(i);
                    cut = true;
                    break;
                }
                if (!cut)
                {
                    break; // защита от самопересекающегося контура
                }
            }
            if (indices.Count == 3)
            {
                result.Add(indices[0]);
                result.Add(indices[1]);
                result.Add(indices[2]);
            }
            else if (indices.Count > 3)
            {
                // Аварийный веер: силуэт коня корректен, сюда попадать не должны.
                for (int i = 1; i < indices.Count - 1; i++)
                {
                    result.Add(indices[0]);
                    result.Add(indices[i]);
                    result.Add(indices[i + 1]);
                }
            }
            return result;
        }
    }
}
