using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tapshot.EditorTools
{
    /// <summary>Builds the Water Clean drill: a dirty car, a water gun, and the round HUD.</summary>
    public static partial class TapshotMenuBuilder
    {
        public const string WaterScenePath = SceneDir + "/Drill_waterclean.unity";
        const string CarMeshPath = Root + "/Meshes/DirtyCar.asset";
        const string DirtTexturePath = Root + "/Materials/dirt-text.jpg";
        const float PanelCell = 0.065f;   // size of one dirt "pixel" on the car, metres

        [MenuItem("Tools/Tapshot/Build Water Clean Scene")]
        public static string BuildWaterCleanDrill()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    return "Aborted: save open scenes first (" + SceneManager.GetSceneAt(i).path + " has unsaved changes).";
            CreateFonts();
            BuildWaterCleanScene(WaterScenePath);

            var scenes = EditorBuildSettings.scenes.Where(s => File.Exists(s.path) && s.path != WaterScenePath).ToList();
            scenes.Add(new EditorBuildSettingsScene(WaterScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            return "Water Clean scene built.";
        }

        static string BuildWaterCleanScene(string path)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.64f);

            var lightGo = new GameObject("Directional Light", typeof(Light));
            lightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var sun = lightGo.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.shadows = LightShadows.Soft;

            BuildWashBay();
            var car = BuildCar();

            // Player: stands beside the car, looking slightly down at it.
            var playerGo = new GameObject("Player", typeof(PlayerController));
            playerGo.transform.position = new Vector3(0f, 2.05f, -4.8f);
            playerGo.transform.rotation = Quaternion.Euler(13f, 0f, 0f);
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(playerGo.transform, false);
            var cam = camGo.GetComponent<Camera>();
            cam.fieldOfView = 65f;
            cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.76f, 0.9f);
            var player = playerGo.GetComponent<PlayerController>();
            player.Setup(cam);
            player.SetLookOnly(13f);
            playerGo.AddComponent<WalkAroundCar>();

            BuildWaterGun(camGo.transform, player, car, cam);

            BuildHud(player, null, typeof(WaterCleanDrill), "Hold click to spray  ·  A/D walk around  ·  W/S closer  ·  Esc for menu");
            var drill = Object.FindAnyObjectByType<WaterCleanDrill>();
            drill.SetCar(car);
            EditorUtility.SetDirty(drill);

            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        // ---------------------------------------------------------------- environment

        static GameObject Block(Transform parent, string name, PrimitiveType type, Material mat, Vector3 pos, Vector3 scale,
            Vector3 euler = default, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            return go;
        }

        static void BuildWashBay()
        {
            var bay = new GameObject("WashBay").transform;
            var floor = MakeMaterial("Wash_Floor", new Color(0.36f, 0.38f, 0.41f), 0.35f);
            var stripe = MakeMaterial("Wash_Stripe", new Color(0.95f, 0.75f, 0.12f), 0.2f);
            var wall = MakeMaterial("Wash_Wall", new Color(0.78f, 0.82f, 0.86f), 0.15f);
            var trim = MakeMaterial("Wash_Trim", new Color(0.12f, 0.35f, 0.7f), 0.3f);

            Block(bay, "Floor", PrimitiveType.Cube, floor, new Vector3(0, -0.25f, 0), new Vector3(30, 0.5f, 30));
            foreach (float z in new[] { -2.1f, 2.1f })
                Block(bay, "BayLine", PrimitiveType.Cube, stripe, new Vector3(0, 0.005f, z), new Vector3(6.4f, 0.01f, 0.12f));
            Block(bay, "BackWall", PrimitiveType.Cube, wall, new Vector3(0, 2f, 8f), new Vector3(18, 4, 0.3f));
            Block(bay, "BackWallTrim", PrimitiveType.Cube, trim, new Vector3(0, 3.6f, 7.82f), new Vector3(18, 0.5f, 0.05f));
        }

        // ---------------------------------------------------------------- car

        static DirtyCar BuildCar()
        {
            var root = new GameObject("DirtyCar", typeof(DirtyCar));
            var t = root.transform;

            var dirt = AssetDatabase.LoadAssetAtPath<Texture2D>(DirtTexturePath);
            var paint = DirtMaterial("Car_Paint", new Color(0.82f, 0.09f, 0.07f), dirt);
            var glass = DirtMaterial("Car_Glass", new Color(0.18f, 0.3f, 0.42f), dirt);
            var head = DirtMaterial("Car_Headlight", new Color(1f, 0.93f, 0.6f), dirt);
            var tail = DirtMaterial("Car_Taillight", new Color(0.45f, 0.02f, 0.02f), dirt);

            Directory.CreateDirectory(Root + "/Meshes");
            AssetDatabase.DeleteAsset(CarMeshPath);
            var meshes = new List<Mesh>();

            // Body: x = length (front is +x), y = up, z = width.
            const float xf = 2.2f, xb = -2.2f, yl = 0.36f, yd = 0.98f, w = 0.95f;
            // Cabin corners: bottom (on the deck) and top (roof).
            const float cbf = 0.85f, cbb = -1.35f, ctf = 0.3f, ctb = -0.95f, yr = 1.62f, wb = 0.9f, wt = 0.8f;

            void Panel(string name, Material mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var mesh = PanelMesh(a, b, c, d);
                mesh.name = name;
                meshes.Add(mesh);
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider), typeof(DirtPanel));
                go.transform.SetParent(t, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
                go.GetComponent<MeshCollider>().sharedMesh = mesh;
            }

            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

            Panel("Front", paint, V(xf, yl, -w), V(xf, yl, w), V(xf, yd, w), V(xf, yd, -w));
            Panel("Back", paint, V(xb, yl, -w), V(xb, yl, w), V(xb, yd, w), V(xb, yd, -w));
            foreach (float s in new[] { -1f, 1f })
            {
                string side = s < 0 ? "Right" : "Left";
                Panel("Side" + side, paint, V(xb, yl, s * w), V(xf, yl, s * w), V(xf, yd, s * w), V(xb, yd, s * w));
                Panel("Ledge" + side, paint, V(cbb, yd, s * wb), V(cbf, yd, s * wb), V(cbf, yd, s * w), V(cbb, yd, s * w));
                Panel("Window" + side, glass, V(cbb, yd, s * wb), V(cbf, yd, s * wb), V(ctf, yr, s * wt), V(ctb, yr, s * wt));
            }
            Panel("Hood", paint, V(cbf, yd, -w), V(xf, yd, -w), V(xf, yd, w), V(cbf, yd, w));
            Panel("Trunk", paint, V(xb, yd, -w), V(cbb, yd, -w), V(cbb, yd, w), V(xb, yd, w));
            Panel("Windshield", glass, V(cbf, yd, -wb), V(cbf, yd, wb), V(ctf, yr, wt), V(ctf, yr, -wt));
            Panel("RearWindow", glass, V(cbb, yd, -wb), V(cbb, yd, wb), V(ctb, yr, wt), V(ctb, yr, -wt));
            Panel("Roof", paint, V(ctb, yr, -wt), V(ctf, yr, -wt), V(ctf, yr, wt), V(ctb, yr, wt));

            foreach (float s in new[] { -1f, 1f })
            {
                float z0 = s * 0.45f, z1 = s * 0.8f;
                Panel("Headlight", head, V(xf + 0.012f, 0.68f, z0), V(xf + 0.012f, 0.68f, z1), V(xf + 0.012f, 0.86f, z1), V(xf + 0.012f, 0.86f, z0));
                Panel("Taillight", tail, V(xb - 0.012f, 0.68f, z0), V(xb - 0.012f, 0.68f, z1), V(xb - 0.012f, 0.86f, z1), V(xb - 0.012f, 0.86f, z0));
            }

            AssetDatabase.CreateAsset(meshes[0], CarMeshPath);
            for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], CarMeshPath);

            // Trim, pillars and wheels (these stay as they are).
            var trim = MakeMaterial("Car_Trim", new Color(0.08f, 0.08f, 0.09f), 0.3f);
            var tyre = MakeMaterial("Car_Tyre", new Color(0.05f, 0.05f, 0.055f), 0.1f);
            var hub = MakeMaterial("Car_Hub", new Color(0.72f, 0.74f, 0.78f), 0.7f);
            Block(t, "Underside", PrimitiveType.Cube, trim, V(0, yl - 0.04f, 0), V(4.3f, 0.08f, 1.86f));
            foreach (float s in new[] { -1f, 1f })
                Block(t, "Pillar", PrimitiveType.Cube, trim, V(-0.3f, (yd + yr) * 0.5f, s * 0.85f), V(0.09f, yr - yd, 0.03f),
                    new Vector3(s * -9f, 0, 0));
            foreach (float x in new[] { -1.4f, 1.4f })
            foreach (float s in new[] { -1f, 1f })
            {
                Block(t, "Wheel", PrimitiveType.Cylinder, tyre, V(x, 0.42f, s * 0.94f), V(0.84f, 0.14f, 0.84f), new Vector3(90, 0, 0), true);
                Block(t, "Hubcap", PrimitiveType.Cylinder, hub, V(x, 0.42f, s * 1.09f), V(0.4f, 0.02f, 0.4f), new Vector3(90, 0, 0));
            }

            return root.GetComponent<DirtyCar>();
        }

        // A subdivided quad a-b-c-d facing away from the middle of the car, fully dirty.
        static Mesh PanelMesh(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 middle = (a + b + c + d) * 0.25f;
            Vector3 outward = middle - new Vector3(0f, 0.8f, 0f);
            // Unity's front face is the side Cross(b - a, d - a) points to; mirror the quad if that is inward.
            if (Vector3.Dot(Vector3.Cross(b - a, d - a), outward) < 0f)
            {
                (a, b) = (b, a);
                (c, d) = (d, c);
            }
            Vector3 normal = Vector3.Cross(b - a, d - a).normalized;

            float width = Mathf.Max((b - a).magnitude, (c - d).magnitude);
            float height = Mathf.Max((d - a).magnitude, (c - b).magnitude);
            int nx = Mathf.Max(2, Mathf.CeilToInt(width / PanelCell));
            int ny = Mathf.Max(2, Mathf.CeilToInt(height / PanelCell));

            var verts = new Vector3[(nx + 1) * (ny + 1)];
            var normals = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var colors = new Color[verts.Length];
            var offset = new Vector2(middle.x + middle.z, middle.y + middle.z);   // so panels don't repeat the same mud
            for (int y = 0; y <= ny; y++)
            for (int x = 0; x <= nx; x++)
            {
                int i = y * (nx + 1) + x;
                float u = (float)x / nx, v = (float)y / ny;
                verts[i] = Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(d, c, u), v);
                normals[i] = normal;
                uvs[i] = new Vector2(u * width, v * height) + offset;
                colors[i] = new Color(0f, 0f, 0f, 1f);   // dry, dirty
            }

            var tris = new int[nx * ny * 6];
            int n = 0;
            for (int y = 0; y < ny; y++)
            for (int x = 0; x < nx; x++)
            {
                int i = y * (nx + 1) + x;
                tris[n++] = i; tris[n++] = i + 1; tris[n++] = i + nx + 1;
                tris[n++] = i + 1; tris[n++] = i + nx + 2; tris[n++] = i + nx + 1;
            }

            var mesh = new Mesh { vertices = verts, normals = normals, uv = uvs, colors = colors, triangles = tris };
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material DirtMaterial(string name, Color paint, Texture2D dirt)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Tapshot/CarDirt"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", paint);
            mat.SetTexture("_DirtMap", dirt);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------------------------------------------------------- water gun

        static void BuildWaterGun(Transform camera, PlayerController player, DirtyCar car, Camera cam)
        {
            var rig = new GameObject("WaterGun").transform;
            rig.SetParent(camera, false);
            rig.localPosition = new Vector3(0.23f, -0.185f, 0.55f);
            rig.localEulerAngles = new Vector3(-3f, -6f, 0f);

            var body = MakeMaterial("Gun_Blue", new Color(0.08f, 0.45f, 0.85f), 0.6f);
            var accent = MakeMaterial("Gun_Yellow", new Color(1f, 0.72f, 0.08f), 0.5f);
            var glove = MakeMaterial("Revolver_Glove", new Color(0.17f, 0.18f, 0.21f), 0.25f);

            Block(rig, "Barrel", PrimitiveType.Cylinder, body, new Vector3(0, 0, 0.04f), new Vector3(0.06f, 0.14f, 0.06f), new Vector3(90, 0, 0));
            Block(rig, "Tip", PrimitiveType.Cylinder, accent, new Vector3(0, 0, 0.2f), new Vector3(0.045f, 0.025f, 0.045f), new Vector3(90, 0, 0));
            Block(rig, "Tank", PrimitiveType.Capsule, accent, new Vector3(0, 0.065f, -0.03f), new Vector3(0.075f, 0.075f, 0.075f), new Vector3(90, 0, 0));
            Block(rig, "Grip", PrimitiveType.Cube, body, new Vector3(0, -0.07f, -0.07f), new Vector3(0.04f, 0.11f, 0.055f), new Vector3(18, 0, 0));
            Block(rig, "Hand", PrimitiveType.Sphere, glove, new Vector3(0.012f, -0.085f, -0.08f), new Vector3(0.085f, 0.095f, 0.09f));
            Block(rig, "Forearm", PrimitiveType.Capsule, glove, new Vector3(0.08f, -0.19f, -0.2f), new Vector3(0.08f, 0.17f, 0.08f), new Vector3(52, -28, 0));

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(rig, false);
            muzzle.localPosition = new Vector3(0, 0, 0.23f);

            var water = MakeUnlit("Water_Drop", new Color(0.62f, 0.85f, 1f));
            var stream = Particles(muzzle, "Stream", water, new Vector3(0.022f, 0.022f, 0.07f), 500f);
            var shape = stream.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 1.1f;
            shape.radius = 0.012f;

            var splashGo = Particles(null, "Splash", water, new Vector3(0.025f, 0.025f, 0.025f), 0f);
            var splashMain = splashGo.main;
            splashMain.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.2f);
            splashMain.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            splashMain.gravityModifier = 0.9f;
            var splashShape = splashGo.shape;
            splashShape.shapeType = ParticleSystemShapeType.Cone;
            splashShape.angle = 65f;
            splashShape.radius = 0.06f;

            rig.gameObject.AddComponent<WaterSprayer>().Setup(player, car, cam, muzzle, stream, splashGo);
        }

        static ParticleSystem Particles(Transform parent, string name, Material mat, Vector3 size, float rate)
        {
            var go = new GameObject(name, typeof(ParticleSystem));
            if (parent != null) go.transform.SetParent(parent, false);
            var ps = go.GetComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            main.startSize3D = true;
            main.startSizeX = size.x;
            main.startSizeY = size.y;
            main.startSizeZ = size.z;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
            renderer.alignment = ParticleSystemRenderSpace.Velocity;
            renderer.sharedMaterial = mat;
            renderer.enableGPUInstancing = false;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        static Material MakeUnlit(string name, Color color)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
