using System.IO;
using UnityEditor;
using UnityEngine;

namespace Tapshot.EditorTools
{
    /// <summary>Builds the Christmas easter egg prefabs (the star and Santa's sleigh) into a Resources folder.</summary>
    public static partial class TapshotMenuBuilder
    {
        const string XmasDir = Root + "/Resources/Christmas";

        [MenuItem("Tools/Tapshot/Build Christmas Assets")]
        public static string BuildChristmasAssets()
        {
            Directory.CreateDirectory(XmasDir);
            BuildStarPrefab();
            BuildSantaPrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return "Christmas prefabs built in " + XmasDir;
        }

        static void BuildStarPrefab()
        {
            var mat = MakeUnlit("Xmas_Star", new Color(1f, 0.9f, 0.35f));
            var root = new GameObject("Star", typeof(ChristmasStar), typeof(SphereCollider));
            var sphere = root.GetComponent<SphereCollider>();
            sphere.radius = 0.8f;   // forgiving: the star is small and moving

            var visual = new GameObject("Mesh", typeof(MeshFilter), typeof(MeshRenderer));
            visual.transform.SetParent(root.transform, false);
            visual.GetComponent<MeshFilter>().sharedMesh = SaveStarMesh();
            var r = visual.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            PrefabUtility.SaveAsPrefabAsset(root, XmasDir + "/Star.prefab");
            Object.DestroyImmediate(root);
        }

        // A five-pointed star, 0.7 m across, a little thick.
        static Mesh SaveStarMesh()
        {
            const float outer = 0.35f, inner = 0.15f, half = 0.04f;
            var ring = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float r = i % 2 == 0 ? outer : inner;
                ring[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }

            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) >= 0f) { tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); }
                else { tris.Add(i); tris.Add(i + 2); tris.Add(i + 1); }
            }

            for (int i = 0; i < 10; i++)
            {
                Vector2 p = ring[i], q = ring[(i + 1) % 10];
                Vector3 pf = new Vector3(p.x, p.y, -half), qf = new Vector3(q.x, q.y, -half);
                Vector3 pb = new Vector3(p.x, p.y, half), qb = new Vector3(q.x, q.y, half);
                Tri(new Vector3(0, 0, -half), pf, qf, Vector3.back);       // front (faces the player)
                Tri(new Vector3(0, 0, half), pb, qb, Vector3.forward);     // back
                Vector3 outward = new Vector3((p.x + q.x) * 0.5f, (p.y + q.y) * 0.5f, 0f);
                Tri(pf, qf, pb, outward);                                  // rim
                Tri(qf, qb, pb, outward);
            }

            var mesh = new Mesh { name = "Star" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            string path = XmasDir + "/Star.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }

        // Santa on a sleigh pulled by two reindeer. Faces +z, about 5 m long.
        static void BuildSantaPrefab()
        {
            var red = MakeMaterial("Xmas_Red", new Color(0.8f, 0.05f, 0.06f), 0.3f);
            var white = MakeMaterial("Xmas_White", new Color(0.96f, 0.96f, 0.98f), 0.2f);
            var gold = MakeMaterial("Xmas_Gold", new Color(0.9f, 0.7f, 0.15f), 0.7f);
            var brown = MakeMaterial("Xmas_Brown", new Color(0.45f, 0.28f, 0.15f), 0.2f);
            var tan = MakeMaterial("Xmas_Tan", new Color(0.75f, 0.6f, 0.4f), 0.2f);
            var skin = MakeMaterial("Xmas_Skin", new Color(0.95f, 0.72f, 0.6f), 0.2f);
            var dark = MakeMaterial("Xmas_Dark", new Color(0.08f, 0.08f, 0.09f), 0.2f);
            var sack = MakeMaterial("Xmas_Sack", new Color(0.55f, 0.4f, 0.22f), 0.1f);
            var nose = MakeMaterial("Xmas_Nose", new Color(1f, 0.1f, 0.1f), 0.6f);

            var root = new GameObject("Santa").transform;
            Block(root, "Sleigh", PrimitiveType.Cube, red, V(0, 0.55f, 0), V(0.9f, 0.4f, 1.7f));
            Block(root, "SleighFront", PrimitiveType.Cube, red, V(0, 0.75f, 0.85f), V(0.9f, 0.5f, 0.2f), V(-25, 0, 0));
            Block(root, "SeatBack", PrimitiveType.Cube, red, V(0, 0.95f, -0.75f), V(0.9f, 0.6f, 0.15f));
            foreach (float x in new[] { -0.38f, 0.38f })
            {
                Block(root, "Runner", PrimitiveType.Cube, gold, V(x, 0.15f, 0), V(0.08f, 0.08f, 2.2f));
                Block(root, "RunnerCurl", PrimitiveType.Cube, gold, V(x, 0.3f, 1.15f), V(0.08f, 0.3f, 0.08f), V(-35, 0, 0));
                Block(root, "Post", PrimitiveType.Cube, gold, V(x, 0.32f, 0.4f), V(0.06f, 0.3f, 0.06f));
                Block(root, "Post", PrimitiveType.Cube, gold, V(x, 0.32f, -0.5f), V(0.06f, 0.3f, 0.06f));
                Block(root, "Arm", PrimitiveType.Capsule, red, V(x * 0.75f, 1.05f, 0.05f), V(0.14f, 0.22f, 0.14f), V(70, 0, x < 0 ? 15 : -15));
            }

            Block(root, "Body", PrimitiveType.Capsule, red, V(0, 1.0f, -0.2f), V(0.5f, 0.38f, 0.5f));
            Block(root, "Head", PrimitiveType.Sphere, skin, V(0, 1.55f, -0.1f), V(0.3f, 0.3f, 0.3f));
            Block(root, "Beard", PrimitiveType.Sphere, white, V(0, 1.42f, 0.03f), V(0.28f, 0.25f, 0.2f));
            Block(root, "Hat", PrimitiveType.Capsule, red, V(0, 1.8f, -0.14f), V(0.26f, 0.2f, 0.26f), V(-20, 0, 0));
            Block(root, "HatBand", PrimitiveType.Cylinder, white, V(0, 1.7f, -0.1f), V(0.33f, 0.03f, 0.33f));
            Block(root, "Pom", PrimitiveType.Sphere, white, V(0, 1.95f, -0.32f), V(0.1f, 0.1f, 0.1f));
            Block(root, "Sack", PrimitiveType.Sphere, sack, V(0, 0.95f, -0.85f), V(0.7f, 0.7f, 0.7f));

            for (int i = 0; i < 2; i++)
            {
                float z = 2.4f + i * 1.5f;
                Block(root, "Reindeer", PrimitiveType.Capsule, brown, V(0, 0.95f, z), V(0.4f, 0.45f, 0.4f), V(90, 0, 0));
                Block(root, "Head", PrimitiveType.Sphere, brown, V(0, 1.25f, z + 0.65f), V(0.28f, 0.28f, 0.28f));
                Block(root, "Snout", PrimitiveType.Sphere, i == 1 ? nose : brown, V(0, 1.18f, z + 0.85f), V(0.14f, 0.14f, 0.14f));
                foreach (float x in new[] { -0.12f, 0.12f })
                {
                    foreach (float dz in new[] { -0.3f, 0.3f })
                        Block(root, "Leg", PrimitiveType.Cylinder, brown, V(x, 0.45f, z + dz), V(0.07f, 0.45f, 0.07f));
                    Block(root, "Antler", PrimitiveType.Cylinder, tan, V(x * 1.1f, 1.52f, z + 0.6f), V(0.03f, 0.22f, 0.03f), V(0, 0, x < 0 ? 25 : -25));
                }
                Block(root, "Harness", PrimitiveType.Cube, dark, V(0, 0.78f, z - 0.75f), V(0.04f, 0.04f, 1.0f));
            }

            PrefabUtility.SaveAsPrefabAsset(root.gameObject, XmasDir + "/Santa.prefab");
            Object.DestroyImmediate(root.gameObject);
        }
    }
}
