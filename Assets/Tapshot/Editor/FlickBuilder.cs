using TMPro;

using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tapshot.EditorTools
{
    /// <summary>Builds the Flick drill: coins are thrown up in the air and the player shoots them with the revolver.</summary>
    public static partial class TapshotMenuBuilder
    {
        public const string FlickScenePath = SceneDir + "/Drill_Flick.unity";
        const string CoinPrefabPath = Root + "/Prefabs/CoinModel.prefab";
        const string CoinMaterialPath = Root + "/Materials/coin.mat";

        [MenuItem("Tools/Tapshot/Build Flick (Coin) Scene")]
        public static string BuildFlickDrill()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    return "Aborted: save open scenes first (" + SceneManager.GetSceneAt(i).path + " has unsaved changes).";
            CreateFonts();
            BuildFlickScene(FlickScenePath);

            var scenes = EditorBuildSettings.scenes.Where(s => File.Exists(s.path) && s.path != FlickScenePath).ToList();
            scenes.Add(new EditorBuildSettingsScene(FlickScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            return "Flick scene built.";
        }

        static string BuildFlickScene(string path)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.65f);

            var lightGo = new GameObject("Directional Light", typeof(Light));
            lightGo.transform.rotation = Quaternion.Euler(40f, -25f, 0f);
            var sun = lightGo.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.color = new Color(1f, 0.96f, 0.9f);

            // Room: an enclosed game room. Blue walls make the gold coin pop; a wooden floor and a felt table give depth.
            var room = new GameObject("Room").transform;
            var wallMat = MakeMaterial("Flick_Wall", new Color(0.13f, 0.27f, 0.36f), 0.1f);
            var panelMat = MakeMaterial("Flick_WallPanel", new Color(0.09f, 0.19f, 0.26f), 0.15f);
            var floorMat = MakeMaterial("Flick_Floor", new Color(0.42f, 0.27f, 0.15f), 0.3f);
            var plankMat = MakeMaterial("Flick_Plank", new Color(0.34f, 0.21f, 0.11f), 0.3f);
            var ceilMat = MakeMaterial("Flick_Ceiling", new Color(0.8f, 0.82f, 0.85f), 0.05f);
            var trimMat = MakeMaterial("Flick_Trim", new Color(0.92f, 0.86f, 0.7f), 0.2f);
            var feltMat = MakeMaterial("Flick_Felt", new Color(0.07f, 0.42f, 0.24f), 0.05f);
            var woodMat = MakeMaterial("Flick_TableWood", new Color(0.3f, 0.16f, 0.08f), 0.45f);
            var lampMat = MakeMaterial("Flick_Lamp", new Color(1f, 0.93f, 0.72f), 0.2f);
            lampMat.EnableKeyword("_EMISSION");
            lampMat.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.5f) * 2f);

            Block(room, "BackWall", PrimitiveType.Cube, wallMat, new Vector3(0f, 4f, 18f), new Vector3(30f, 8f, 0.4f));
            Block(room, "LeftWall", PrimitiveType.Cube, wallMat, new Vector3(-15f, 4f, 7f), new Vector3(0.4f, 8f, 50f));
            Block(room, "RightWall", PrimitiveType.Cube, wallMat, new Vector3(15f, 4f, 7f), new Vector3(0.4f, 8f, 50f));
            Block(room, "BehindWall", PrimitiveType.Cube, wallMat, new Vector3(0f, 4f, -17f), new Vector3(30f, 8f, 0.4f));
            Block(room, "Ceiling", PrimitiveType.Cube, ceilMat, new Vector3(0f, 8.2f, 7f), new Vector3(30f, 0.4f, 50f));
            Block(room, "Floor", PrimitiveType.Cube, floorMat, new Vector3(0f, -0.25f, 7f), new Vector3(30f, 0.5f, 50f));
            for (int i = -7; i <= 7; i++)   // floor planks
                Block(room, "Plank", PrimitiveType.Cube, plankMat, new Vector3(i * 2f, 0.003f, 7f), new Vector3(0.05f, 0.005f, 50f));

            // Back wall: wainscot panels, a cream rail and a skirting strip.
            Block(room, "Wainscot", PrimitiveType.Cube, panelMat, new Vector3(0f, 1.4f, 17.75f), new Vector3(30f, 2.8f, 0.1f));
            Block(room, "Rail", PrimitiveType.Cube, trimMat, new Vector3(0f, 2.85f, 17.7f), new Vector3(30f, 0.14f, 0.16f));
            Block(room, "Skirting", PrimitiveType.Cube, trimMat, new Vector3(0f, 0.12f, 17.7f), new Vector3(30f, 0.24f, 0.16f));
            for (int i = -6; i <= 6; i++)
                Block(room, "PanelLine", PrimitiveType.Cube, wallMat, new Vector3(i * 2.4f, 1.4f, 17.68f), new Vector3(0.08f, 2.5f, 0.05f));
            // Ceiling lamps over the table
            for (int i = -2; i <= 2; i++)
                Block(room, "Lamp", PrimitiveType.Sphere, lampMat, new Vector3(i * 4f, 7.4f, 9.5f), new Vector3(1f, 0.35f, 1f));

            // Table under the throws: felt top at tableTop, wooden rim and legs.
            const float tableTop = 0.9f, tx = 8.2f, tz0 = 6.2f, tz1 = 12.8f;
            float tcz = (tz0 + tz1) * 0.5f, tdz = tz1 - tz0;
            var table = new GameObject("Table").transform;
            Block(table, "Felt", PrimitiveType.Cube, feltMat, new Vector3(0f, tableTop - 0.06f, tcz), new Vector3(tx * 2f, 0.12f, tdz));
            Block(table, "RimFront", PrimitiveType.Cube, woodMat, new Vector3(0f, tableTop - 0.04f, tz0 - 0.1f), new Vector3(tx * 2f + 0.4f, 0.2f, 0.2f));
            Block(table, "RimBack", PrimitiveType.Cube, woodMat, new Vector3(0f, tableTop - 0.04f, tz1 + 0.1f), new Vector3(tx * 2f + 0.4f, 0.2f, 0.2f));
            Block(table, "RimLeft", PrimitiveType.Cube, woodMat, new Vector3(-tx - 0.1f, tableTop - 0.04f, tcz), new Vector3(0.2f, 0.2f, tdz));
            Block(table, "RimRight", PrimitiveType.Cube, woodMat, new Vector3(tx + 0.1f, tableTop - 0.04f, tcz), new Vector3(0.2f, 0.2f, tdz));
            Block(table, "Apron", PrimitiveType.Cube, woodMat, new Vector3(0f, tableTop - 0.32f, tcz), new Vector3(tx * 2f - 0.6f, 0.4f, tdz - 0.6f));
            foreach (float lx in new[] { -tx + 0.5f, tx - 0.5f })
                foreach (float lz in new[] { tz0 + 0.4f, tz1 - 0.4f })
                    Block(table, "Leg", PrimitiveType.Cube, woodMat, new Vector3(lx, (tableTop - 0.2f) * 0.5f, lz), new Vector3(0.4f, tableTop - 0.2f, 0.4f));

            // Player + camera, then the revolver rig (the rig builder expects a "Player" and a camera).
            var playerGo = new GameObject("Player", typeof(PlayerController));
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(playerGo.transform, false);
            SetupCamera(camGo.GetComponent<Camera>());
            var urpData = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpData != null) camGo.AddComponent(urpData);
            RevolverRigBuilder.Build();
            playerGo.transform.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
            var player = playerGo.GetComponent<PlayerController>();

            // Three coin slots (levels use 1 to 3 at once). Each is a hit sphere + the user's two-cylinder coin (face + rim) + a launch pad.
            var coinMat = AssetDatabase.LoadAssetAtPath<Material>(CoinMaterialPath);
            var blackMat = MakeMaterial("Flick_BlackCoin", new Color(0.03f, 0.03f, 0.035f), 0.75f);
            blackMat.SetFloat("_Metallic", 0.6f);
            blackMat.EnableKeyword("_EMISSION");
            blackMat.SetColor("_EmissionColor", new Color(0.9f, 0.05f, 0.05f) * 0.8f);   // faint red glow: danger
            var padMat = MakeMaterial("Flick_Pad", new Color(1f, 0.78f, 0.2f), 0.3f);
            var coinPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CoinPrefabPath);
            var coins = new CoinTarget[3];
            for (int i = 0; i < coins.Length; i++)
            {
                var coinGo = new GameObject("Coin" + (i + 1), typeof(SphereCollider), typeof(CoinTarget));
                coinGo.transform.position = new Vector3(0f, tableTop + 0.5f, 9f);
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(coinPrefab);
                visual.name = "CoinMesh";
                visual.transform.SetParent(coinGo.transform, false);
                visual.transform.localPosition = Vector3.zero;
                var pad = Block(room, "LaunchPad" + (i + 1), PrimitiveType.Cylinder, padMat, new Vector3(0f, tableTop + 0.01f, 9f), new Vector3(1.1f, 0.01f, 1.1f));
                pad.SetActive(false);
                coins[i] = coinGo.GetComponent<CoinTarget>();
                coins[i].Setup(visual.transform, pad.transform, player, coinMat, blackMat, tableTop);
            }

            BuildHud(player, null, typeof(FlickDrill), "Shoot gold coins in the air  ·  Black coins cost 3 points  ·  Esc for menu");
            var hud = GameObject.Find("HUDCanvas").transform;
            var levelRt = UI("Level", hud);
            levelRt.anchorMin = levelRt.anchorMax = levelRt.pivot = new Vector2(0.5f, 1f);
            levelRt.anchoredPosition = new Vector2(0, -84);
            levelRt.sizeDelta = new Vector2(520, 60);
            var levelText = Text(levelRt, "LEVEL  1", jbMedium, 22, Palette.Text, TextAlignmentOptions.Top, 2, true);
            var drill = Object.FindAnyObjectByType<FlickDrill>();
            drill.Setup(coins, levelText);
            EditorUtility.SetDirty(drill);

            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

    }
}
