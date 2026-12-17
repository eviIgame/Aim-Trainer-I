using TMPro;
using UnityEngine;

namespace Tapshot
{
    /// <summary>
    /// Round rules for the vehicle wash. The player cleans a series of vehicles, from a bicycle up to a plane.
    /// A vehicle is done when it is fully clean, or when time runs out with at least 75% clean (a pass).
    /// Either way the timer resets for the next, bigger vehicle. Under 75% when time runs out ends the round.
    /// Timer, results and leaderboard come from <see cref="TrackDrill"/>.
    /// Score = percent cleaned on each vehicle so far (up to 100 each); ties go to more time left.
    /// </summary>
    public class WaterCleanDrill : TrackDrill
    {
        [SerializeField] DirtyCar[] vehicles;
        [SerializeField] WaterSprayer sprayer;
        [SerializeField] WalkAroundCar walker;
        [SerializeField] TMP_Text vehicleText;
        [SerializeField] float winAt = 0.97f;        // fully clean: the last specks are rinsed off automatically
        [SerializeField] float passAt = 0.75f;       // clean at least this much by the time limit to go on
        [SerializeField] float swapDelay = 1.6f;     // pause on the finished vehicle before the next one rolls in

        int index, cleaned, banked;                  // banked = points from vehicles already finished
        bool allDone;
        float swapTimer, bannerTimer;
        string banner = "";

        public void Setup(DirtyCar[] vehicles, WaterSprayer sprayer, WalkAroundCar walker, TMP_Text vehicleText)
        {
            this.vehicles = vehicles;
            this.sprayer = sprayer;
            this.walker = walker;
            this.vehicleText = vehicleText;
        }

        DirtyCar Current => vehicles[index];
        bool Swapping => swapTimer > 0f;
        int LivePercent => Mathf.FloorToInt(Current.CleanFraction * 100f);
        int Percent => allDone || Swapping ? 100 : LivePercent;   // for display

        protected override void Awake()
        {
            base.Awake();
            Show(0);
        }

        void Show(int i)
        {
            index = i;
            for (int k = 0; k < vehicles.Length; k++) vehicles[k].gameObject.SetActive(k == i);
            sprayer.Apply(Current);
            walker.Apply(Current);
            timeLeft = SessionSettings.RoundSeconds * Current.TimeMultiplier;    // timer resets for each vehicle
            bannerTimer = 3f;
            banner = $"{(i == 0 ? "" : "NEW: ")}{Current.VehicleName.ToUpper()}  ·  CLEAN {Mathf.RoundToInt(passAt * 100)}% TO MOVE ON";
        }

        // The vehicle is finished with 'percent' cleaned: bank it and bring in the next one (or end).
        void Complete(int percent, string verdict)
        {
            Current.FinalRinse();
            cleaned++;
            banked += percent;
            if (index + 1 >= vehicles.Length)
            {
                allDone = true;
                QueueEnd(percent >= 100 ? "EVERYTHING IS SPOTLESS!" : "ALL VEHICLES DONE!");
                return;
            }
            swapTimer = swapDelay;
            bannerTimer = swapDelay + 3f;
            banner = $"{verdict}  NEXT: {vehicles[index + 1].VehicleName.ToUpper()}";
        }

        protected override void Tick()
        {
            if (allDone) { timeLeft += Time.deltaTime; return; }

            if (Swapping)
            {
                timeLeft += Time.deltaTime;          // the clock waits while the next vehicle is brought in
                swapTimer -= Time.deltaTime;
                if (swapTimer <= 0f) Show(index + 1);
                return;
            }

            float clean = Current.CleanFraction;
            if (clean >= winAt)
            {
                Complete(100, $"{Current.VehicleName.ToUpper()} CLEAN!");
            }
            else if (timeLeft <= Mathf.Max(Time.deltaTime * 1.5f, 0.25f) && clean >= passAt)
            {
                // Time is up but the vehicle is clean enough to move on.
                Complete(LivePercent, $"{Current.VehicleName.ToUpper()} PASSED AT {LivePercent}%!");
            }
        }

        protected override void Refresh()
        {
            timeText.text = Mathf.CeilToInt(timeLeft).ToString();
            string tint = !allDone && !Swapping && Current.CleanFraction >= passAt ? "#4ADE80" : "#FFFFFF";   // green once it would pass
            scoreText.text = $"<color=#9AA4B2>CLEAN</color>  <color={tint}>{Percent}%</color>";
            accuracyText.text = $"<color=#9AA4B2>DONE</color>  {cleaned}/{vehicles.Length}";
            if (vehicleText != null)
            {
                string note = bannerTimer > 0f && banner.Length > 0 ? $"\n<size=20><color=#FF7A1A>{banner}</color></size>" : "";
                vehicleText.text = $"<color=#9AA4B2>{index + 1}/{vehicles.Length}</color>  {Current.VehicleName.ToUpper()}{note}";
            }
            if (bannerTimer > 0f) bannerTimer -= Time.deltaTime;
        }

        int Score => banked + (allDone || Swapping ? 0 : LivePercent);

        protected override string Headline =>
            $"<color=#FF7A1A>{Score}</color> points  ·  {cleaned} of {vehicles.Length} vehicles" +
            (allDone ? "" : $"  ·  {Current.VehicleName} {LivePercent}%");

        protected override void GetScore(out int score, out int outOf, out float tieBreak)
        {
            score = Score;
            outOf = vehicles.Length * 100;
            tieBreak = 100f * Mathf.Clamp01(timeLeft / (SessionSettings.RoundSeconds * Current.TimeMultiplier));
        }

        protected override string BoardLine(Leaderboard.Entry entry) =>
            $"{entry.hits} pts  ·  {entry.accuracy:0}% time left";
    }
}
