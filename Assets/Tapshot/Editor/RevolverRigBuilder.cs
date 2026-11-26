using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Tapshot.EditorTools
{
    /// <summary>
    /// Builds a first-person revolver rig in the open scene: a Player (look + shoot) with the camera,
    /// the revolver in a held pose with a gloved hand, a muzzle flash and a tracer. Also makes every balloon
    /// under "BalloonGrid" shootable. Safe to re-run; it rebuilds the rig from scratch.
    /// </summary>
    public static class RevolverRigBuilder
    {
        const string PrefabDir = "Assets/Tapshot/Prefabs";
        const string MaterialDir = "Assets/Tapshot/Materials";

        // Revolver mesh (FBX units): barrel tip is at local -Y, butt at +Y, local +Z is up.
        // Rotating by (270,0,0) lays it along +Z; scaling by 4 makes it about 26 cm long.
        const float GunScale = 4f;
        static readonly Vector3 GunOffset = new Vector3(0.026f, -0.068f, 0.128f);   // puts the grip centre at the rig origin
        static readonly Vector3 MuzzleLocal = new Vector3(0f, 0.106f, 0.234f);      // barrel tip in rig space

        // Where the rig sits relative to the camera: low and to the right, angled slightly toward the crosshair.
        static readonly Vector3 RigPosition = new Vector3(0.11f, -0.15f, 0.34f);
        static readonly Vector3 RigEuler = new Vector3(-2f, -2f, 0f);
        const float RigScale = 1.3f;   // makes the whole viewmodel (gun + hand) bigger on screen

        [MenuItem("Tools/Tapshot/Build Revolver Rig In Scene")]
        public static string Build()
        {
            var revolver = FindByName("revolver") ?? FindByName("Revolver");
            var camGo = FindByName("Camera") ?? (Camera.main != null ? Camera.main.gameObject : null);
            if (camGo == null) return "No Camera in the open scene.";

            // Clear any earlier rig. A revolver that was parented inside it goes with it and is re-created below.
            foreach (var old in Object.FindObjectsByType<RevolverViewmodel>(FindObjectsInactive.Include))
            {
                if (revolver != null && revolver.transform.IsChildOf(old.transform)) revolver = null;
                Undo.DestroyObjectImmediate(old.gameObject);
            }
            if (revolver == null)
            {
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Tapshot/revolver.fbx");
                if (fbx == null) return "Missing Assets/Tapshot/revolver.fbx";
                revolver = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                Undo.RegisterCreatedObjectUndo(revolver, "Create revolver");
            }

            // ---- Player + camera
            var player = FindByName("Player");
            if (player == null)
            {
                player = new GameObject("Player", typeof(PlayerController));
                Undo.RegisterCreatedObjectUndo(player, "Create Player");
            }
            player.transform.position = new Vector3(-349.5f, 135.0f, -3462.6f);   // 15 units in front of the wall's centre
            player.transform.rotation = Quaternion.Euler(0f, 90f, 0f);            // wall faces -X, so look along +X
            Undo.SetTransformParent(camGo.transform, player.transform, "Parent camera");
            camGo.transform.localPosition = Vector3.zero;
            camGo.transform.localRotation = Quaternion.identity;
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.05f;
            var controller = player.GetComponent<PlayerController>();
            controller.Setup(cam);

            // ---- Rig
            var rig = new GameObject("RevolverRig");
            Undo.RegisterCreatedObjectUndo(rig, "Create rig");
            rig.transform.SetParent(camGo.transform, false);
            rig.transform.localPosition = RigPosition;
            rig.transform.localRotation = Quaternion.Euler(RigEuler);
            rig.transform.localScale = Vector3.one * RigScale;

            revolver.name = "Revolver";
            revolver.transform.SetParent(rig.transform, false);
            revolver.transform.localScale = Vector3.one * GunScale;
            revolver.transform.localRotation = Quaternion.Euler(270f, 0f, 0f);
            revolver.transform.localPosition = GunOffset;

            BuildHand(rig.transform);

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(rig.transform, false);
            muzzle.localPosition = MuzzleLocal;

            var flashMat = MakeMaterial("Revolver_Flash", new Color(1f, 0.72f, 0.25f), unlit: true);
            var flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "MuzzleFlash";
            StripCollider(flash);
            flash.GetComponent<Renderer>().sharedMaterial = flashMat;
            flash.transform.SetParent(muzzle, false);
            flash.transform.localPosition = new Vector3(0f, 0f, 0.04f);
            flash.transform.localScale = new Vector3(0.06f, 0.06f, 0.12f);
            flash.SetActive(false);

            var lightGo = new GameObject("FlashLight", typeof(Light));
            lightGo.transform.SetParent(muzzle, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, 0.08f);
            var flashLight = lightGo.GetComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1f, 0.7f, 0.3f);
            flashLight.intensity = 4f;
            flashLight.range = 5f;
            flashLight.enabled = false;

            var tracerGo = new GameObject("Tracer", typeof(LineRenderer));
            tracerGo.transform.SetParent(rig.transform, false);
            var tracer = tracerGo.GetComponent<LineRenderer>();
            tracer.useWorldSpace = true;
            tracer.positionCount = 2;
            tracer.numCapVertices = 4;
            tracer.alignment = LineAlignment.View;
            tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tracer.sharedMaterial = MakeMaterial("Revolver_Tracer", new Color(1f, 0.9f, 0.6f), unlit: true);
            tracer.enabled = false;

            var vm = rig.AddComponent<RevolverViewmodel>();
            vm.Setup(null, muzzle, flash, flashLight, tracer);

            // ---- Balloons: colliders + pop behaviour
            int balloons = 0;
            var grid = FindByName("BalloonGrid");
            if (grid != null)
            {
                foreach (Transform b in grid.transform)
                {
                    if (b.GetComponent<Balloon>() == null) b.gameObject.AddComponent<Balloon>();
                    var sphere = b.GetComponent<SphereCollider>();
                    if (sphere == null) sphere = b.gameObject.AddComponent<SphereCollider>();
                    sphere.center = new Vector3(0f, 0.986f, 0f);      // the balloon body, in mesh units
                    sphere.radius = 0.34f;
                    balloons++;
                }
            }

            // Keep the rig as a prefab so it can be dropped into Drill_Track too.
            Directory.CreateDirectory(PrefabDir);
            PrefabUtility.SaveAsPrefabAsset(rig, PrefabDir + "/RevolverRig.prefab");

            EditorSceneManager.MarkSceneDirty(player.scene);
            return "Rig built; " + balloons + " balloons made shootable.";
        }

        // ---------------------------------------------------------------- hand

        static void BuildHand(Transform rig)
        {
            var glove = MakeMaterial("Revolver_Glove", new Color(0.17f, 0.18f, 0.21f), unlit: false);
            var hand = new GameObject("Hand").transform;
            hand.SetParent(rig, false);

            // Rear/right of the grip: the web and back of the hand.
            Blob(hand, "Palm", glove, new Vector3(0.036f, -0.004f, -0.03f), new Vector3(0.05f, 0.085f, 0.05f));

            // Fingers wrap the grip: three along the right side, tips curling round the front to the left.
            float[] rows = { -0.028f, -0.006f, 0.016f };
            for (int i = 0; i < rows.Length; i++)
            {
                Limb(hand, "Finger" + (i + 2), glove, new Vector3(0.036f, rows[i], -0.034f), new Vector3(0.036f, rows[i], 0.046f), 0.0125f);
                Limb(hand, "FingerWrap" + (i + 2), glove, new Vector3(0.036f, rows[i], 0.046f), new Vector3(-0.026f, rows[i], 0.046f), 0.0125f);
            }

            // Index finger rests on the trigger, inside the trigger guard.
            Limb(hand, "Index", glove, new Vector3(0.034f, 0.04f, -0.03f), new Vector3(0.026f, 0.036f, 0.085f), 0.0105f);

            // Thumb rests on the left side of the frame.
            Limb(hand, "Thumb", glove, new Vector3(-0.004f, 0.03f, -0.046f), new Vector3(-0.03f, 0.062f, 0.02f), 0.0125f);

            // Wrist and forearm leaving the bottom-right of the screen.
            Limb(hand, "Wrist", glove, new Vector3(0.04f, -0.01f, -0.045f), new Vector3(0.07f, -0.1f, -0.1f), 0.026f);
            Limb(hand, "Forearm", glove, new Vector3(0.07f, -0.1f, -0.1f), new Vector3(0.14f, -0.32f, -0.3f), 0.034f);
        }

        static void Blob(Transform parent, string name, Material mat, Vector3 pos, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            StripCollider(go);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
        }

        static void Box(Transform parent, string name, Material mat, Vector3 pos, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            StripCollider(go);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
        }

        static void Limb(Transform parent, string name, Material mat, Vector3 a, Vector3 b, float radius)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            StripCollider(go);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (a + b) * 0.5f;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
            go.transform.localScale = new Vector3(radius * 2f, (b - a).magnitude * 0.5f + radius, radius * 2f);
        }

        // ---------------------------------------------------------------- helpers

        static void StripCollider(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
        }

        static GameObject FindByName(string name)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                if (t.name == name && t.gameObject.scene.IsValid()) return t.gameObject;
            return null;
        }

        static Material MakeMaterial(string name, Color color, bool unlit)
        {
            Directory.CreateDirectory(MaterialDir);
            string path = MaterialDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit")
                             ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (!unlit && mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
