using UnityEngine;
using UnityEngine.UI;

namespace EarthOL.BodyThrow
{
    [DisallowMultipleComponent]
    public sealed class CartoonGravestone : MaskableGraphic
    {
        static readonly Vector2[][] Shapes =
        {
            new[] { new Vector2(-.46f,-.5f), new Vector2(.46f,-.5f), new Vector2(.46f,.18f), new Vector2(.32f,.42f), new Vector2(-.32f,.42f), new Vector2(-.46f,.18f) },
            new[] { new Vector2(-.46f,-.5f), new Vector2(.46f,-.5f), new Vector2(.46f,.12f), new Vector2(.34f,.22f), new Vector2(.34f,.40f), new Vector2(-.34f,.40f), new Vector2(-.34f,.22f), new Vector2(-.46f,.12f) },
            new[] { new Vector2(-.46f,-.5f), new Vector2(.46f,-.5f), new Vector2(.46f,.12f), new Vector2(.30f,.12f), new Vector2(.30f,.42f), new Vector2(-.30f,.42f), new Vector2(-.30f,.12f), new Vector2(-.46f,.12f) },
            new[] { new Vector2(-.46f,-.5f), new Vector2(.46f,-.5f), new Vector2(.46f,.18f), new Vector2(0f,.48f), new Vector2(-.46f,.18f) }
        };

        Vector2[] m_Shape = Shapes[0];
        public void Randomize(int seed)
        {
            var random = new System.Random(seed);
            m_Shape = Shapes[random.Next(Shapes.Length)];
            color = new Color(.35f + (float)random.NextDouble() * .25f, .36f + (float)random.NextDouble() * .23f,
                .38f + (float)random.NextDouble() * .22f, 1f);
            SetVerticesDirty();
        }

        /// <summary>按随机墓碑形状生成一个世界空间用的平面网格（保持原地，不跟屏幕走）。</summary>
        public static Mesh BuildWorldMesh(int seed, float width, float height, out Color gravestoneColor)
        {
            var random = new System.Random(seed);
            var shape = Shapes[random.Next(Shapes.Length)];
            gravestoneColor = new Color(.35f + (float)random.NextDouble() * .25f, .36f + (float)random.NextDouble() * .23f,
                .38f + (float)random.NextDouble() * .22f, 1f);
            var mesh = new Mesh { name = "World Gravestone" };
            var vertices = new Vector3[shape.Length + 1];
            vertices[0] = Vector3.zero;
            for (int i = 0; i < shape.Length; i++)
                vertices[i + 1] = new Vector3(shape[i].x * width, shape[i].y * height, 0f);
            var triangles = new int[shape.Length * 3];
            for (int i = 0; i < shape.Length; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = (i + 1) % shape.Length + 1;
            }
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            vh.AddVert(new Vector3(rect.center.x, rect.center.y), color, Vector2.zero);
            for (int i = 0; i < m_Shape.Length; i++)
            {
                var point = m_Shape[i];
                vh.AddVert(new Vector3(rect.center.x + point.x * rect.width, rect.center.y + point.y * rect.height), color, Vector2.zero);
            }
            for (int i = 0; i < m_Shape.Length; i++) vh.AddTriangle(0, i + 1, (i + 1) % m_Shape.Length + 1);
        }
    }
}
