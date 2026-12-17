using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Tapshot.EditorTools
{
    /// <summary>The vehicles of the Water Clean drill, built from dirt-covered parametric surfaces.</summary>
    public static partial class TapshotMenuBuilder
    {
        static Transform vRoot;
        static float vCell;                 // size of one dirt "pixel" on the current vehicle, metres
        static List<Mesh> vMeshes;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static DirtyCar BeginVehicle(string name, float cell)
        {
            var root = new GameObject("Vehicle_" + name, typeof(DirtyCar));
            vRoot = root.transform;
            vCell = cell;
            vMeshes = new List<Mesh>();
            return root.GetComponent<DirtyCar>();
        }

        static void EndVehicle(string name)
        {
            Directory.CreateDirectory(Root + "/Meshes");
            string path = Root + "/Meshes/Vehicle_" + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(vMeshes[0], path);
            for (int i = 1; i < vMeshes.Count; i++) AssetDatabase.AddObjectToAsset(vMeshes[i], path);
        }

        static Transform Pivot(string name, Vector3 pos, Vector3 euler = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(vRoot, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            return go.transform;
        }

        // ---------------------------------------------------------------- surfaces

        // A surface f(u, v) over [0,1]x[0,1]. 'inside' gives a point inside the solid for the same (u, v);
        // the surface is oriented away from it, subdivided into roughly vCell-sized squares, and fully dirty.
        static void Surface(Transform parent, string name, Material mat, Func<float, float, Vector3> f,
            Func<float, float, Vector3> inside, float width, float height)
        {
            int nx = Mathf.Clamp(Mathf.CeilToInt(width / vCell), 2, 250);
            int ny = Mathf.Clamp(Mathf.CeilToInt(height / vCell), 2, 250);
            const float e = 0.01f;

            Vector3 mid = f(0.5f, 0.5f);
            Vector3 du0 = f(0.5f + e, 0.5f) - f(0.5f - e, 0.5f), dv0 = f(0.5f, 0.5f + e) - f(0.5f, 0.5f - e);
            bool flip = Vector3.Dot(Vector3.Cross(du0, dv0), mid - inside(0.5f, 0.5f)) < 0f;

            var verts = new Vector3[(nx + 1) * (ny + 1)];
            var normals = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var colors = new Color[verts.Length];
            var offset = new Vector2(mid.x + mid.z, mid.y + mid.z);   // so panels don't repeat the same mud
            for (int y = 0; y <= ny; y++)
            for (int x = 0; x <= nx; x++)
            {
                int i = y * (nx + 1) + x;
                float u = (float)x / nx, v = (float)y / ny;
                float uu = Mathf.Clamp(u, e, 1f - e), vv = Mathf.Clamp(v, e, 1f - e);
                Vector3 n = Vector3.Cross(f(uu + e, vv) - f(uu - e, vv), f(uu, vv + e) - f(uu, vv - e)).normalized;
                verts[i] = f(u, v);
                normals[i] = flip ? -n : n;
                uvs[i] = new Vector2(u * width, v * height) + offset;
                colors[i] = new Color(0f, 0f, 0f, 1f);   // dry, dirty
            }

            var tris = new int[nx * ny * 6];
            int t = 0;
            for (int y = 0; y < ny; y++)
            for (int x = 0; x < nx; x++)
            {
                int i = y * (nx + 1) + x;
                if (!flip)
                {
                    tris[t++] = i; tris[t++] = i + 1; tris[t++] = i + nx + 1;
                    tris[t++] = i + 1; tris[t++] = i + nx + 2; tris[t++] = i + nx + 1;
                }
                else
                {
                    tris[t++] = i; tris[t++] = i + nx + 1; tris[t++] = i + 1;
                    tris[t++] = i + 1; tris[t++] = i + nx + 1; tris[t++] = i + nx + 2;
                }
            }

            var mesh = new Mesh { name = name + vMeshes.Count, vertices = verts, normals = normals, uv = uvs, colors = colors, triangles = tris };
            mesh.RecalculateBounds();
            vMeshes.Add(mesh);

            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider), typeof(DirtPanel));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.GetComponent<MeshCollider>().sharedMesh = mesh;
        }

        static void DirtQuad(Transform parent, string name, Material mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            Surface(parent, name, mat,
                (u, v) => Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(d, c, u), v),
                (u, v) => inside,
                Mathf.Max((b - a).magnitude, (c - d).magnitude), Mathf.Max((d - a).magnitude, (c - b).magnitude));
        }

        static void DirtBox(Transform parent, string name, Material mat, Vector3 c, Vector3 s)
        {
            var h = s * 0.5f;
            Vector3 P(float x, float y, float z) => c + new Vector3(x * h.x, y * h.y, z * h.z);
            DirtQuad(parent, name + "+X", mat, P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), c);
            DirtQuad(parent, name + "-X", mat, P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), c);
            DirtQuad(parent, name + "+Y", mat, P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), c);
            DirtQuad(parent, name + "+Z", mat, P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), c);
            DirtQuad(parent, name + "-Z", mat, P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), c);
        }

        // (Box bottoms are left out: nobody can see them, so they must not count as dirt.)
        // A thin box from one point to another (frame tubes, struts).
        static void DirtTube(string name, Material mat, Vector3 from, Vector3 to, float thickness)
        {
            Vector3 dir = to - from;
            var pivot = Pivot(name, (from + to) * 0.5f, Quaternion.LookRotation(dir, Mathf.Abs(dir.normalized.y) > 0.99f ? Vector3.right : Vector3.up).eulerAngles);
            DirtBox(pivot, name, mat, Vector3.zero, new Vector3(thickness, thickness, dir.magnitude));
        }

        static void AxisBasis(int axis, out Vector3 ax, out Vector3 a1, out Vector3 a2)
        {
            ax = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
            a1 = axis == 0 ? Vector3.up : axis == 1 ? Vector3.forward : Vector3.right;
            a2 = Vector3.Cross(ax, a1);
        }

        // A solid of revolution around an axis (0=x, 1=y, 2=z) with radius(v) along its length. Ends are not closed.
        static void DirtRevolve(Transform parent, string name, Material mat, Vector3 center, int axis, float length,
            Func<float, float> radius, float sweepDegrees = 360f)
        {
            AxisBasis(axis, out var ax, out var a1, out var a2);
            float sweep = sweepDegrees * Mathf.Deg2Rad;   // centred on the top; a smaller sweep leaves out the hidden underside
            float maxR = 0f;
            for (int i = 0; i <= 20; i++) maxR = Mathf.Max(maxR, radius(i / 20f));
            Surface(parent, name, mat,
                (u, v) => center + ax * ((v - 0.5f) * length) + radius(v) * (Mathf.Cos((u - 0.5f) * sweep) * a1 + Mathf.Sin((u - 0.5f) * sweep) * a2),
                (u, v) => center + ax * ((v - 0.5f) * length),
                sweep * maxR, length);
        }

        static void DirtDisc(Transform parent, string name, Material mat, Vector3 center, int axis, float offset, float r, Vector3 inside)
        {
            AxisBasis(axis, out var ax, out var a1, out var a2);
            Vector3 c = center + ax * offset;
            Surface(parent, name, mat,
                (u, v) => c + r * v * (Mathf.Cos(u * Mathf.PI * 2f) * a1 + Mathf.Sin(u * Mathf.PI * 2f) * a2),
                (u, v) => inside,
                Mathf.PI * 2f * r * 0.5f, r);
        }

        static void DirtCylinder(Transform parent, string name, Material mat, Vector3 center, int axis, float radius, float length, float sweepDegrees = 360f, int hideCap = 0)
        {
            DirtRevolve(parent, name, mat, center, axis, length, v => radius, sweepDegrees);
            AxisBasis(axis, out var ax, out _, out _);
            if (hideCap != 1) DirtDisc(parent, name + "CapA", mat, center, axis, length * 0.5f, radius, center);
            if (hideCap != -1) DirtDisc(parent, name + "CapB", mat, center, axis, -length * 0.5f, radius, center);
        }

        // A wheel: tyre with a lighter rim disc that sticks out a hair on both sides.
        static void DirtWheel(Vector3 pos, int axis, float radius, float width, Material tyre, Material rim, int hideCap = 0)
        {
            var p = Pivot("Wheel", pos);
            DirtCylinder(p, "Tyre", tyre, Vector3.zero, axis, radius, width, 360f, hideCap);
            DirtCylinder(p, "Rim", rim, Vector3.zero, axis, radius * 0.6f, width + 0.008f, 360f, hideCap);
        }

        // ---------------------------------------------------------------- the vehicles

        static DirtyCar[] BuildVehicles()
        {
            var dirt = AssetDatabase.LoadAssetAtPath<Texture2D>(DirtTexturePath);
            return new[]
            {
                BuildBicycle(dirt), BuildMotorbike(dirt), BuildCar(), BuildBus(dirt), BuildPlane(dirt),
            };
        }

        static DirtyCar BuildBicycle(Texture2D dirt)
        {
            var car = BeginVehicle("Bicycle", 0.03f);
            var frame = DirtMaterial("Bike_Paint", new Color(0.1f, 0.5f, 0.9f), dirt);
            var tyre = DirtMaterial("Bike_Tyre", new Color(0.07f, 0.07f, 0.075f), dirt);
            var metal = DirtMaterial("Bike_Metal", new Color(0.62f, 0.64f, 0.68f), dirt);
            var seat = DirtMaterial("Bike_Seat", new Color(0.14f, 0.1f, 0.08f), dirt);

            foreach (float x in new[] { -0.55f, 0.55f }) DirtWheel(V(x, 0.34f, 0), 2, 0.34f, 0.05f, tyre, metal);
            DirtTube("SeatTube", frame, V(0, 0.3f, 0), V(-0.18f, 0.84f, 0), 0.04f);
            DirtTube("TopTube", frame, V(-0.17f, 0.78f, 0), V(0.38f, 0.76f, 0), 0.04f);
            DirtTube("DownTube", frame, V(0, 0.3f, 0), V(0.38f, 0.74f, 0), 0.045f);
            DirtTube("HeadTube", frame, V(0.38f, 0.72f, 0), V(0.36f, 0.9f, 0), 0.05f);
            foreach (float s in new[] { -1f, 1f })
            {
                DirtTube("ChainStay", frame, V(0, 0.3f, s * 0.05f), V(-0.55f, 0.34f, s * 0.05f), 0.03f);
                DirtTube("SeatStay", frame, V(-0.17f, 0.78f, s * 0.05f), V(-0.55f, 0.34f, s * 0.05f), 0.03f);
                DirtTube("Fork", metal, V(0.37f, 0.85f, s * 0.06f), V(0.55f, 0.34f, s * 0.06f), 0.03f);
                DirtBox(vRoot, "Pedal", metal, V(0, 0.3f, s * 0.12f), V(0.1f, 0.03f, 0.07f));
                DirtBox(vRoot, "Grip", seat, V(0.34f, 0.97f, s * 0.24f), V(0.05f, 0.05f, 0.1f));
            }
            DirtTube("Stem", metal, V(0.37f, 0.88f, 0), V(0.34f, 0.97f, 0), 0.035f);
            DirtBox(vRoot, "Handlebar", metal, V(0.34f, 0.97f, 0), V(0.035f, 0.035f, 0.5f));
            DirtBox(vRoot, "Saddle", seat, V(-0.2f, 0.88f, 0), V(0.26f, 0.06f, 0.14f));
            DirtCylinder(vRoot, "Chainring", metal, V(0, 0.3f, 0.035f), 2, 0.09f, 0.012f);

            car.Configure("Bicycle", 0.8f, 0.14f, 2.4f, 10f, V(0, 0.5f, 0), 1.5f, new Vector2(1.8f, 3.4f), 2f);
            EndVehicle("Bicycle");
            return car;
        }

        static DirtyCar BuildMotorbike(Texture2D dirt)
        {
            var car = BeginVehicle("Motorbike", 0.05f);
            var paint = DirtMaterial("Moto_Paint", new Color(0.85f, 0.1f, 0.08f), dirt);
            var dark = DirtMaterial("Moto_Dark", new Color(0.12f, 0.12f, 0.13f), dirt);
            var tyre = DirtMaterial("Moto_Tyre", new Color(0.06f, 0.06f, 0.065f), dirt);
            var metal = DirtMaterial("Moto_Metal", new Color(0.7f, 0.72f, 0.76f), dirt);
            var lamp = DirtMaterial("Moto_Light", new Color(1f, 0.93f, 0.6f), dirt);

            foreach (float x in new[] { -0.65f, 0.65f }) DirtWheel(V(x, 0.33f, 0), 2, 0.33f, 0.13f, tyre, metal);
            DirtBox(vRoot, "Tank", paint, V(0.15f, 0.8f, 0), V(0.55f, 0.28f, 0.32f));
            DirtBox(vRoot, "Seat", dark, V(-0.4f, 0.74f, 0), V(0.75f, 0.14f, 0.3f));
            DirtBox(vRoot, "Cowl", paint, V(-0.82f, 0.82f, 0), V(0.35f, 0.16f, 0.24f));
            DirtBox(vRoot, "Engine", dark, V(0.02f, 0.44f, 0), V(0.5f, 0.3f, 0.3f));
            DirtBox(vRoot, "Fender", paint, V(0.68f, 0.64f, 0), V(0.5f, 0.04f, 0.2f));
            DirtBox(vRoot, "Handlebar", metal, V(0.5f, 1.02f, 0), V(0.05f, 0.04f, 0.72f));
            DirtCylinder(vRoot, "Headlight", lamp, V(0.6f, 0.92f, 0), 0, 0.1f, 0.1f);
            DirtCylinder(vRoot, "Exhaust", metal, V(-0.45f, 0.3f, 0.2f), 0, 0.05f, 1.0f);
            foreach (float s in new[] { -1f, 1f })
            {
                DirtTube("Fork", metal, V(0.5f, 0.98f, s * 0.1f), V(0.65f, 0.33f, s * 0.1f), 0.05f);
                DirtTube("SwingArm", paint, V(-0.1f, 0.38f, s * 0.1f), V(-0.65f, 0.33f, s * 0.1f), 0.06f);
            }

            car.Configure("Motorbike", 1f, 0.2f, 2.6f, 12f, V(0, 0.6f, 0), 1.65f, new Vector2(2.4f, 4.4f), 2.6f);
            EndVehicle("Motorbike");
            return car;
        }

        static DirtyCar BuildBus(Texture2D dirt)
        {
            var car = BeginVehicle("Bus", 0.09f);
            var paint = DirtMaterial("Bus_Paint", new Color(0.95f, 0.74f, 0.08f), dirt);
            var glass = DirtMaterial("Bus_Glass", new Color(0.18f, 0.3f, 0.42f), dirt);
            var stripe = DirtMaterial("Bus_Stripe", new Color(0.75f, 0.08f, 0.08f), dirt);
            var roof = DirtMaterial("Bus_Roof", new Color(0.8f, 0.82f, 0.85f), dirt);
            var tyre = DirtMaterial("Bus_Tyre", new Color(0.06f, 0.06f, 0.065f), dirt);
            var metal = DirtMaterial("Bus_Metal", new Color(0.7f, 0.72f, 0.76f), dirt);
            var head = DirtMaterial("Bus_Headlight", new Color(1f, 0.93f, 0.6f), dirt);
            var tail = DirtMaterial("Bus_Taillight", new Color(0.55f, 0.03f, 0.03f), dirt);
            Vector3 inside = V(0, 1.9f, 0);

            DirtBox(vRoot, "Body", paint, V(0, 1.9f, 0), V(10.4f, 2.6f, 2.5f));
            DirtBox(vRoot, "RoofUnit", roof, V(-1.2f, 3.38f, 0), V(3f, 0.25f, 1.5f));
            foreach (float s in new[] { -1f, 1f })
            {
                float z = s * 1.262f;
                DirtQuad(vRoot, "Windows", glass, V(-4.4f, 1.85f, z), V(4f, 1.85f, z), V(4f, 2.85f, z), V(-4.4f, 2.85f, z), inside);
                DirtQuad(vRoot, "Stripe", stripe, V(-5.1f, 1.1f, z), V(5.1f, 1.1f, z), V(5.1f, 1.4f, z), V(-5.1f, 1.4f, z), inside);
                DirtQuad(vRoot, "Headlight", head, V(5.212f, 1.0f, s * 0.6f), V(5.212f, 1.0f, s * 0.95f), V(5.212f, 1.3f, s * 0.95f), V(5.212f, 1.3f, s * 0.6f), inside);
                DirtQuad(vRoot, "Taillight", tail, V(-5.212f, 1.0f, s * 0.6f), V(-5.212f, 1.0f, s * 0.95f), V(-5.212f, 1.3f, s * 0.95f), V(-5.212f, 1.3f, s * 0.6f), inside);
            }
            DirtQuad(vRoot, "Windshield", glass, V(5.212f, 1.7f, -1.1f), V(5.212f, 1.7f, 1.1f), V(5.212f, 2.95f, 1.1f), V(5.212f, 2.95f, -1.1f), inside);
            DirtQuad(vRoot, "RearWindow", glass, V(-5.212f, 1.9f, -0.9f), V(-5.212f, 1.9f, 0.9f), V(-5.212f, 2.8f, 0.9f), V(-5.212f, 2.8f, -0.9f), inside);
            foreach (float x in new[] { -3.3f, 3.4f })
            foreach (float s in new[] { -1f, 1f })
                DirtWheel(V(x, 0.5f, s * 1.42f), 2, 0.5f, 0.32f, tyre, metal, (int)-s);   // the face against the body is hidden

            car.Configure("Bus", 2.2f, 0.55f, 2.8f, 18f, V(0, 1.6f, 0), 4.4f, new Vector2(6.5f, 12f), 4.5f);
            EndVehicle("Bus");
            return car;
        }

        static DirtyCar BuildPlane(Texture2D dirt)
        {
            var car = BeginVehicle("Plane", 0.12f);
            var paint = DirtMaterial("Plane_Paint", new Color(0.92f, 0.93f, 0.96f), dirt);
            var accent = DirtMaterial("Plane_Accent", new Color(0.1f, 0.3f, 0.75f), dirt);
            var glass = DirtMaterial("Plane_Glass", new Color(0.18f, 0.3f, 0.42f), dirt);
            var metal = DirtMaterial("Plane_Metal", new Color(0.62f, 0.64f, 0.68f), dirt);
            var tyre = DirtMaterial("Plane_Tyre", new Color(0.06f, 0.06f, 0.065f), dirt);

            // Fuselage: rounded nose, long body, tapering tail.
            const float R = 1.1f, len = 15f;
            float Profile(float v)
            {
                if (v < 0.3f) { float t = v / 0.3f; return Mathf.Lerp(0.28f * R, R, t * t * (3f - 2f * t)); }
                if (v > 0.86f) { float t = (v - 0.86f) / 0.14f; return R * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)); }
                return R;
            }
            Vector3 axis = V(0, 2.2f, 0);
            DirtRevolve(vRoot, "Fuselage", paint, axis, 0, len, Profile, 280f);
            DirtDisc(vRoot, "TailCap", paint, axis, 0, -len * 0.5f, 0.28f * R, axis);

            foreach (float s in new[] { -1f, 1f })
            {
                // Swept wings, engines under them, tail planes.
                var wing = Pivot("Wing", V(0.4f, 1.85f, s * 1.07f), V(0, -s * 15f, 0));
                DirtBox(wing, "Wing", paint, V(0, 0, s * 3.4f), V(2.4f, 0.16f, 6.8f));
                DirtBox(wing, "Winglet", accent, V(-0.2f, 0.3f, s * 6.75f), V(1.0f, 0.6f, 0.08f));
                DirtCylinder(vRoot, "Engine", metal, V(0.9f, 1.35f, s * 2.8f), 0, 0.5f, 2f, 300f);
                DirtBox(vRoot, "Pylon", metal, V(0.9f, 1.62f, s * 2.8f), V(0.7f, 0.3f, 0.22f));
                var tailPlane = Pivot("TailPlane", V(-6.6f, 2.5f, s * 0.6f), V(0, -s * 20f, 0));
                DirtBox(tailPlane, "TailPlane", paint, V(0, 0, s * 1.5f), V(1.2f, 0.1f, 3f));

                // Cockpit and cabin windows sit just proud of the skin.
                DirtBox(vRoot, "CockpitWindow", glass, V(6f, 2.95f, s * 0.6f), V(0.55f, 0.28f, 0.3f));
                for (int i = 0; i < 10; i++)
                    DirtBox(vRoot, "CabinWindow", glass, V(-4.2f + i * 0.9f, 2.45f, s * 1.07f), V(0.32f, 0.34f, 0.08f));

                // Main landing gear under the wings.
                DirtTube("GearStrut", metal, V(0.3f, 0.45f, s * 1.8f), V(0.3f, 1.78f, s * 1.8f), 0.12f);
                DirtWheel(V(0.3f, 0.45f, s * 1.8f), 2, 0.45f, 0.3f, tyre, metal);
            }
            DirtBox(vRoot, "Fin", accent, V(-6.4f, 3.75f, 0), V(1.8f, 2.4f, 0.14f));
            DirtTube("NoseStrut", metal, V(4.8f, 0.3f, 0), V(4.8f, 1.2f, 0), 0.08f);
            DirtWheel(V(4.8f, 0.3f, 0), 2, 0.3f, 0.2f, tyre, metal);

            car.Configure("Plane", 3f, 0.8f, 3.2f, 32f, V(0, 2.2f, 0), 5.6f, new Vector2(11f, 20f), 6.5f);
            EndVehicle("Plane");
            return car;
        }
    }
}
