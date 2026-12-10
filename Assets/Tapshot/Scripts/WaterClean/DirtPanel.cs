using UnityEngine;

namespace Tapshot
{
    /// <summary>
    /// One dirty surface of the car. The mesh is finely subdivided and each vertex stores how much dirt is left
    /// (colour alpha) and how wet it is (colour red); water washes the vertices near where it lands.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public class DirtPanel : MonoBehaviour
    {
        const float DryRate = 0.45f;   // wetness lost per second

        Mesh mesh;
        Color[] colors;
        Vector3[] positions, normals;  // world space (the car doesn't move)
        Bounds bounds;
        float areaPerVertex;
        bool wet, changed;

        /// <summary>Dirt left on this panel, weighted by surface area.</summary>
        public float DirtAmount { get; private set; }

        void Awake()
        {
            var filter = GetComponent<MeshFilter>();
            mesh = filter.mesh;        // instance copy, so the saved asset stays dirty
            var verts = mesh.vertices;
            var meshNormals = mesh.normals;
            colors = mesh.colors;
            positions = new Vector3[verts.Length];
            normals = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                positions[i] = transform.TransformPoint(verts[i]);
                normals[i] = transform.TransformDirection(meshNormals[i]).normalized;
            }

            bounds = new Bounds(positions[0], Vector3.zero);
            foreach (var p in positions) bounds.Encapsulate(p);

            float area = 0f;
            var tris = mesh.triangles;
            for (int i = 0; i < tris.Length; i += 3)
                area += Vector3.Cross(positions[tris[i + 1]] - positions[tris[i]], positions[tris[i + 2]] - positions[tris[i]]).magnitude * 0.5f;
            areaPerVertex = area / verts.Length;
            Recount();
        }

        /// <summary>Washes dirt within <paramref name="radius"/> of a point, on surfaces facing the spray.</summary>
        public void Wash(Vector3 point, Vector3 sprayDirection, float radius, float amount)
        {
            if (bounds.SqrDistance(point) > radius * radius) return;

            for (int i = 0; i < positions.Length; i++)
            {
                float sqr = (positions[i] - point).sqrMagnitude;
                if (sqr > radius * radius) continue;
                if (Vector3.Dot(normals[i], sprayDirection) > 0.35f) continue;   // facing away: water can't reach it

                float falloff = 1f - Mathf.Sqrt(sqr) / radius;
                colors[i].a = Mathf.Max(0f, colors[i].a - amount * (0.35f + falloff));
                colors[i].r = Mathf.Min(1f, Mathf.Max(colors[i].r, falloff + 0.35f));
                changed = wet = true;
            }
        }

        /// <summary>Removes some dirt everywhere (used for the final rinse when the car is nearly clean).</summary>
        public void Rinse(float amount)
        {
            for (int i = 0; i < colors.Length; i++)
            {
                if (colors[i].a <= 0f) continue;
                colors[i].a = Mathf.Max(0f, colors[i].a - amount);
                changed = true;
            }
        }

        void LateUpdate()
        {
            if (wet)
            {
                wet = false;
                float dry = DryRate * Time.deltaTime;
                for (int i = 0; i < colors.Length; i++)
                {
                    if (colors[i].r <= 0f) continue;
                    colors[i].r = Mathf.Max(0f, colors[i].r - dry);
                    wet = true;
                }
                changed = true;
            }

            if (!changed) return;
            changed = false;
            mesh.colors = colors;
            Recount();
        }

        void Recount()
        {
            float sum = 0f;
            foreach (var c in colors) sum += c.a;
            DirtAmount = sum * areaPerVertex;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
