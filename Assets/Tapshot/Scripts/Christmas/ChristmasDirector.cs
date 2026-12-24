using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tapshot
{
    /// <summary>
    /// Runs the sky show in the 3D scenes. Before the egg is unlocked, a small star crosses the sky every so often
    /// (shoot it!). After that, Santa's sleigh flies around instead. The star and Santa are loaded from Resources
    /// only at the moment they are needed.
    /// </summary>
    public class ChristmasDirector : MonoBehaviour
    {
        // Scenes where the shot star can be shot, and where Santa may fly.
        static readonly HashSet<string> StarScenes = new HashSet<string> { "Drill_Grid", "Drill_Track" };
        static readonly HashSet<string> SantaScenes = new HashSet<string> { "Drill_Grid", "Drill_Track", "Drill_waterclean" };

        GameObject starPrefab, santaPrefab;
        GameObject actor;
        bool actorIsStar;
        float nextPass, t, duration, baseYaw, baseElev, dist, yawSpan, wobble, roll;
        Vector3 origin;
        int side;
        TMP_Text toast;
        float toastTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var go = new GameObject("ChristmasDirector");
            DontDestroyOnLoad(go);
            var d = go.AddComponent<ChristmasDirector>();
            d.OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            ChristmasStar.Shot += OnStarShot;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            ChristmasStar.Shot -= OnStarShot;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (actor != null) Destroy(actor);
            actor = null;
            toast = null;
            nextPass = Time.time + (ChristmasEgg.Unlocked ? 4f : 7f);
        }

        void Update()
        {
            if (toast != null)
            {
                toastTimer -= Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(toastTimer / 1f);
                toast.color = new Color(1f, 0.85f, 0.4f, a);
                if (toastTimer <= 0f) { Destroy(toast.transform.root.gameObject); toast = null; }
            }

            string scene = SceneManager.GetActiveScene().name;
            bool unlocked = ChristmasEgg.Unlocked;
            bool wantStar = !unlocked && StarScenes.Contains(scene);
            bool wantSanta = unlocked && SantaScenes.Contains(scene);
            if (!wantStar && !wantSanta) return;

            if (actor == null)
            {
                if (Time.time >= nextPass) Spawn(wantStar);
                return;
            }

            t += Time.deltaTime / duration;
            if (t >= 1f)
            {
                Destroy(actor);
                actor = null;
                nextPass = Time.time + (actorIsStar ? Random.Range(10f, 20f) : Random.Range(5f, 10f));
                return;
            }
            Place();
        }

        // ---------------------------------------------------------------- flight

        void Spawn(bool star)
        {
            var cam = Camera.main;
            if (cam == null) { nextPass = Time.time + 2f; return; }

            var prefab = star ? (starPrefab ??= Resources.Load<GameObject>("Christmas/Star")) : (santaPrefab ??= Resources.Load<GameObject>("Christmas/Santa"));
            if (prefab == null) { nextPass = Time.time + 30f; return; }   // assets not built

            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            baseYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            origin = cam.transform.position;
            side = Random.value < 0.5f ? -1 : 1;
            t = 0f;
            roll = Random.value * 360f;
            wobble = Random.Range(0f, 6.28f);
            actorIsStar = star;
            if (star) { dist = 14f; baseElev = Random.Range(20f, 28f); yawSpan = 40f; duration = 6f; }
            else { dist = 12f; baseElev = Random.Range(16f, 28f); yawSpan = 70f; duration = 10f; }

            actor = Instantiate(prefab);
            if (!star) actor.transform.localScale = Vector3.one * 1.2f;
            Place();
        }

        Vector3 PathPoint(float u)
        {
            float yaw = baseYaw + Mathf.Lerp(-yawSpan, yawSpan, side < 0 ? u : 1f - u);
            float elev = baseElev + Mathf.Sin(u * 7f + wobble) * (actorIsStar ? 3f : 2.5f);
            return origin + Quaternion.Euler(-elev, yaw, 0f) * Vector3.forward * dist;
        }

        void Place()
        {
            Vector3 p = PathPoint(t);
            actor.transform.position = p;
            if (actorIsStar)
            {
                // Always face the player, spinning slowly, twinkling.
                var cam = Camera.main;
                Vector3 toCam = cam != null ? cam.transform.position - p : Vector3.back;
                roll += 90f * Time.deltaTime;
                actor.transform.rotation = Quaternion.LookRotation(-toCam.normalized) * Quaternion.Euler(0f, 0f, roll);
                actor.transform.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(Time.time * 9f));
            }
            else
            {
                Vector3 ahead = PathPoint(Mathf.Min(1f, t + 0.01f)) - p;
                if (ahead.sqrMagnitude > 0.0001f)
                    actor.transform.rotation = Quaternion.LookRotation(ahead.normalized) * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 2f) * 4f);
            }
        }

        // ---------------------------------------------------------------- unlock

        void OnStarShot(ChristmasStar star)
        {
            if (actor == null || star.gameObject != actor) return;

            var rend = star.GetComponentInChildren<Renderer>();
            for (int i = 0; i < 14; i++)
            {
                var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(shard.GetComponent<Collider>());
                if (rend != null) shard.GetComponent<Renderer>().sharedMaterial = rend.sharedMaterial;
                shard.transform.position = star.transform.position;
                shard.transform.localScale = Vector3.one * 0.12f;
                shard.AddComponent<CoinShard>().Launch(Random.onUnitSphere * Random.Range(3f, 7f));
            }

            Destroy(actor);
            actor = null;
            nextPass = Time.time + 3.5f;     // Santa shows up shortly
            ChristmasEgg.Unlock();           // also starts the music (BackgroundMusic listens)
            ShowToast("★  CHRISTMAS UNLOCKED  ★\nSanta is flying around  ·  M mutes the music");
        }

        void ShowToast(string message)
        {
            var font = FindAnyObjectByType<TMP_Text>(FindObjectsInactive.Include);
            var canvasGo = new GameObject("ChristmasToast", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);

            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.transform.SetParent(canvasGo.transform, false);
            var rt = (RectTransform)textGo.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -150f);
            rt.sizeDelta = new Vector2(900f, 120f);
            toast = textGo.AddComponent<TextMeshProUGUI>();
            if (font != null) toast.font = font.font;
            toast.text = message;
            toast.fontSize = 28;
            toast.alignment = TextAlignmentOptions.Top;
            toast.color = new Color(1f, 0.85f, 0.4f, 1f);
            toast.raycastTarget = false;
            toastTimer = 5f;
        }
    }
}
