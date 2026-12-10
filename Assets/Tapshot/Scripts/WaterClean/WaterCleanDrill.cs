using UnityEngine;

namespace Tapshot
{
    /// <summary>
    /// Round rules for the car wash: clean as much of the car as possible before time runs out.
    /// Timer, results screen and public leaderboard come from <see cref="TrackDrill"/>.
    /// Score = percent clean; ties go to whoever had more time left.
    /// </summary>
    public class WaterCleanDrill : TrackDrill
    {
        [SerializeField] DirtyCar car;
        [SerializeField] float winAt = 0.97f;    // the last specks are rinsed off automatically

        bool won;

        public void SetCar(DirtyCar car) => this.car = car;

        int Percent => won ? 100 : Mathf.FloorToInt(car.CleanFraction * 100f);

        protected override void Tick()
        {
            if (won || car.CleanFraction < winAt) return;
            won = true;
            car.FinalRinse();
            QueueEnd("SPARKLING CLEAN!");
        }

        protected override void Refresh()
        {
            timeText.text = Mathf.CeilToInt(timeLeft).ToString();
            scoreText.text = $"<color=#9AA4B2>CLEAN</color>  {Percent}%";
            accuracyText.text = "";
        }

        protected override string Headline =>
            $"<color=#FF7A1A>{Percent}%</color> clean  ·  {Mathf.CeilToInt(timeLeft)}s left";

        protected override void GetScore(out int score, out int outOf, out float tieBreak)
        {
            score = Percent;
            outOf = 100;
            tieBreak = 100f * Mathf.Clamp01(timeLeft / SessionSettings.RoundSeconds);
        }

        protected override string BoardLine(Leaderboard.Entry entry) =>
            $"{entry.hits}% clean  ·  {entry.accuracy:0}% time left";
    }
}
