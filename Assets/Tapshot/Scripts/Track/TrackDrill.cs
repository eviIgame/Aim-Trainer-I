using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Tapshot
{
    /// <summary>
    /// Runs one round of a shooting drill: counts down the round length, scores hits, tracks limited ammo
    /// (if the player has any) and shows a results screen. For the Track drill it also sizes the moving ball
    /// from the menu's target-size choice. The round ends on time up, when the ammo is spent,
    /// or when every balloon in the scene has been popped.
    /// Esc returns to the menu; click after the round restarts.
    /// </summary>
    public class TrackDrill : MonoBehaviour
    {
        [SerializeField] PlayerController player;
        [SerializeField] TrackTarget target;                 // optional (not used in the balloon wall)
        [SerializeField] Crosshair crosshair;
        [SerializeField] TMP_Text timeText, scoreText, accuracyText, resultText;
        [SerializeField] TMP_Text ammoText;                  // optional
        [SerializeField] Vector3 planeCenter = new Vector3(0f, 1.6f, 14f);
        [SerializeField] Vector2 halfExtents = new Vector2(6f, 3f);
        [SerializeField] float[] diameters = { 0.6f, 1.0f, 1.6f };   // S, M, L
        [SerializeField] float endDelay = 0.8f;              // pause after the last bullet / balloon before results

        int hits, shots;
        float timeLeft;
        float endTimer = -1f;
        string endReason;
        bool finished, loading;
        Balloon[] balloons;
        GameObject resultPanel;

        public void Setup(PlayerController player, TrackTarget target, Crosshair crosshair,
            TMP_Text time, TMP_Text score, TMP_Text accuracy, TMP_Text result, TMP_Text ammo = null)
        {
            this.player = player;
            this.target = target;
            this.crosshair = crosshair;
            timeText = time;
            scoreText = score;
            accuracyText = accuracy;
            resultText = result;
            ammoText = ammo;
        }

        void Awake()
        {
            timeLeft = SessionSettings.RoundSeconds;
            int size = Mathf.Clamp((int)SessionSettings.TargetSize, 0, diameters.Length - 1);
            if (target != null) target.Configure(planeCenter, halfExtents, diameters[size]);   // no moving ball in the balloon wall
            balloons = FindObjectsByType<Balloon>();
            // The results screen is a dark panel (parent of the text); hide the whole thing until the round ends.
            resultPanel = resultText.transform.parent != null && resultText.transform.parent.GetComponent<UnityEngine.UI.Graphic>() != null
                ? resultText.transform.parent.gameObject
                : resultText.gameObject;
            resultPanel.SetActive(false);
            player.Shot += OnShot;
            player.AmmoChanged += OnAmmoChanged;
        }

        void Start()
        {
            Refresh();
            OnAmmoChanged(player.Ammo, player.MaxAmmo);
        }

        void OnDestroy()
        {
            if (player == null) return;
            player.Shot -= OnShot;
            player.AmmoChanged -= OnAmmoChanged;
        }

        void OnAmmoChanged(int left, int max)
        {
            if (ammoText == null) return;
            ammoText.gameObject.SetActive(max > 0);
            ammoText.text = $"<color=#9AA4B2>AMMO</color>  {left}<color=#9AA4B2> / {max}</color>";
            ammoText.color = left <= Mathf.Max(5, max / 10) ? Palette.Accent : Palette.Text;
        }

        void OnShot(bool hit, TrackTarget t)
        {
            if (finished) return;
            shots++;
            if (hit)
            {
                hits++;
                if (t != null) t.OnHit();
                if (crosshair != null) crosshair.Flash();
            }
            Refresh();

            if (endTimer < 0f)
            {
                if (AllBalloonsPopped()) QueueEnd("ALL BALLOONS POPPED");
                else if (player.LimitedAmmo && player.Ammo <= 0) QueueEnd("OUT OF AMMO");
            }
        }

        bool AllBalloonsPopped()
        {
            if (balloons == null || balloons.Length == 0) return false;
            foreach (var b in balloons)
                if (b != null && !b.IsPopped) return false;
            return true;
        }

        void QueueEnd(string reason)
        {
            endTimer = endDelay;
            endReason = reason;
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                BackToMenu();
                return;
            }

            if (finished)
            {
                if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) Restart();
                return;
            }

            if (endTimer >= 0f)
            {
                endTimer -= Time.deltaTime;
                if (endTimer < 0f) Finish(endReason);
            }

            timeLeft -= Time.deltaTime;
            if (timeLeft <= 0f)
            {
                timeLeft = 0f;
                Finish("TIME'S UP");
            }
            Refresh();
        }

        void Refresh()
        {
            timeText.text = Mathf.CeilToInt(timeLeft).ToString();
            scoreText.text = $"<color=#9AA4B2>HITS</color>  {hits}";
            float acc = shots > 0 ? 100f * hits / shots : 0f;
            accuracyText.text = $"<color=#9AA4B2>ACC</color>  {acc:0}%";
        }

        void Finish(string reason)
        {
            if (finished) return;
            finished = true;
            if (target != null) target.Moving = false;
            player.InputEnabled = false;
            PlayerController.SetCursorLocked(false);
            float acc = shots > 0 ? 100f * hits / shots : 0f;
            resultText.text =
                $"{reason}\n<size=48><color=#FF7A1A>{hits}</color> hits  ·  {acc:0}% accuracy</size>\n" +
                "<size=18><color=#9AA4B2>Click to play again  ·  Esc for menu</color></size>";
            resultPanel.SetActive(true);
            resultText.gameObject.SetActive(true);
        }

        void Restart()
        {
            if (loading) return;
            loading = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void BackToMenu()
        {
            if (loading) return;
            loading = true;
            SceneManager.LoadScene(SessionSettings.MenuScene);
        }
    }
}
