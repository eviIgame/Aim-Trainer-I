using System.Collections;
using System.Text;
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
        [SerializeField] protected PlayerController player;
        [SerializeField] TrackTarget target;                 // optional (not used in the balloon wall)
        [SerializeField] Crosshair crosshair;
        [SerializeField] protected TMP_Text timeText, scoreText, accuracyText, resultText;
        [SerializeField] TMP_Text ammoText;                  // optional
        [SerializeField] Vector3 planeCenter = new Vector3(0f, 1.6f, 14f);
        [SerializeField] Vector2 halfExtents = new Vector2(6f, 3f);
        [SerializeField] float[] diameters = { 0.6f, 1.0f, 1.6f };   // S, M, L
        [SerializeField] float endDelay = 0.8f;              // pause after the last bullet / balloon before results

        protected int hits, shots;
        protected float timeLeft;
        float endTimer = -1f;
        string endReason;
        bool finished, loading;
        Balloon[] balloons;
        GameObject resultPanel;

        const string NamePref = "Tapshot.PlayerName";
        const float restartDelay = 1f;

        DrillType drillType;
        float finishedAt;
        string finishReason;
        string typedName = "";
        string submitStatus;
        string boardText = "Loading...";
        bool enteringName;
        bool typingArmed;   // set once every key held during the round has been let go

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

        protected virtual void Awake()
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

        protected virtual void OnDestroy()
        {
            StopNameEntry();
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

        protected void QueueEnd(string reason)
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
                var keyboard = Keyboard.current;
                if (enteringName && !typingArmed && keyboard != null && !keyboard.anyKey.isPressed) typingArmed = true;
                if (enteringName && typingArmed && keyboard != null &&
                    (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                    SubmitScore();

                // Short pause so a player who is still clicking doesn't skip the results.
                if (Time.unscaledTime - finishedAt > restartDelay &&
                    Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) Restart();
                return;
            }

            if (endTimer >= 0f)
            {
                endTimer -= Time.deltaTime;
                if (endTimer < 0f) Finish(endReason);
            }

            Tick();
            timeLeft -= Time.deltaTime;
            if (timeLeft <= 0f)
            {
                timeLeft = 0f;
                Finish("TIME'S UP");
            }
            Refresh();
        }

        protected virtual void Refresh()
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
            finishedAt = Time.unscaledTime;
            finishReason = reason;
            if (target != null) target.Moving = false;
            player.InputEnabled = false;
            PlayerController.SetCursorLocked(false);

            drillType = DrillOfActiveScene();
            resultPanel.SetActive(true);
            resultText.gameObject.SetActive(true);

            if (Leaderboard.Configured)
            {
                // Posting is opt-in: the score only goes public when the player presses Enter.
                if (Keyboard.current != null)
                {
                    typedName = PlayerPrefs.GetString(NamePref, "");
                    enteringName = true;
                    Keyboard.current.onTextInput += OnTextInput;
                }
                StartCoroutine(LoadLeaderboard());
            }
            ShowResults();
        }

        // ---------------------------------------------------------------- public leaderboard

        DrillType DrillOfActiveScene()
        {
            string scene = SceneManager.GetActiveScene().name;
            foreach (DrillType d in System.Enum.GetValues(typeof(DrillType)))
                if (SessionSettings.SceneFor(d) == scene) return d;
            return SessionSettings.DrillType;
        }

        void OnTextInput(char c)
        {
            if (!enteringName || !typingArmed) return;   // ignore walking keys still held from the round
            if (c == '\b')
            {
                if (typedName.Length > 0) typedName = typedName.Substring(0, typedName.Length - 1);
            }
            else if (Leaderboard.IsNameChar(c) && typedName.Length < Leaderboard.MaxNameLength)
            {
                typedName += c;
            }
            ShowResults();
        }

        void StopNameEntry()
        {
            if (!enteringName) return;
            enteringName = false;
            if (Keyboard.current != null) Keyboard.current.onTextInput -= OnTextInput;
        }

        void SubmitScore()
        {
            string playerName = typedName.Trim();
            if (playerName.Length == 0) return;
            StopNameEntry();
            PlayerPrefs.SetString(NamePref, playerName);
            submitStatus = "Posting score...";
            ShowResults();

            GetScore(out int score, out int outOf, out float tieBreak);
            StartCoroutine(Leaderboard.Submit(playerName, drillType, score, outOf, tieBreak,
                SessionSettings.RoundSeconds, SessionSettings.TargetSize, error =>
                {
                    submitStatus = error == null ? "Score posted!" : "Couldn't post score (" + error + ")";
                    ShowResults();
                    if (error == null) StartCoroutine(LoadLeaderboard());
                }));
        }

        IEnumerator LoadLeaderboard()
        {
            yield return Leaderboard.FetchTop(drillType, SessionSettings.RoundSeconds, 5, (entries, error) =>
            {
                if (error != null)
                {
                    boardText = "Leaderboard unavailable (" + error + ")";
                }
                else if (entries.Length == 0)
                {
                    boardText = "No scores yet. Be the first!";
                }
                else
                {
                    var sb = new StringBuilder();
                    for (int i = 0; i < entries.Length; i++)
                    {
                        // Names come from other players: never let them act as rich text.
                        string safe = (entries[i].player_name ?? "").Replace("<", "").Replace(">", "");
                        sb.Append($"{i + 1}.  <noparse>{safe}</noparse>  —  {entries[i].hits} hits  ·  {entries[i].accuracy:0}%\n");
                    }
                    boardText = sb.ToString().TrimEnd();
                }
                ShowResults();
            });
        }

        // ---------------------------------------------------------------- overridable by other drills

        /// <summary>Called every frame while the round is running.</summary>
        protected virtual void Tick() { }

        /// <summary>The big line on the results screen.</summary>
        protected virtual string Headline =>
            $"<color=#FF7A1A>{hits}</color> hits  ·  {(shots > 0 ? 100f * hits / shots : 0f):0}% accuracy";

        /// <summary>What gets posted: leaderboard ranks by score, then tie break.</summary>
        protected virtual void GetScore(out int score, out int outOf, out float tieBreak)
        {
            score = hits;
            outOf = shots;
            tieBreak = shots > 0 ? 100f * hits / shots : 0f;
        }

        protected virtual string BoardLine(Leaderboard.Entry entry) => $"{entry.hits} hits  ·  {entry.accuracy:0}%";

        // ---------------------------------------------------------------- results

        void ShowResults()
        {
            var sb = new StringBuilder();
            sb.Append($"{finishReason}\n<size=48>{Headline}</size>\n");

            if (Leaderboard.Configured)
            {
                sb.Append($"<size=18><color=#9AA4B2>TOP 5  ·  {SessionSettings.DisplayName(drillType).ToUpperInvariant()}  ·  {SessionSettings.RoundSeconds}s</color>\n");
                sb.Append(boardText).Append("</size>\n");
                if (enteringName)
                    sb.Append($"<size=20>Your name: <color=#FF7A1A>{typedName}_</color>   <color=#9AA4B2>Enter to post publicly</color></size>\n");
                else if (!string.IsNullOrEmpty(submitStatus))
                    sb.Append($"<size=20>{submitStatus}</size>\n");
            }

            sb.Append("<size=18><color=#9AA4B2>Click to play again  ·  Esc for menu</color></size>");
            resultText.text = sb.ToString();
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
