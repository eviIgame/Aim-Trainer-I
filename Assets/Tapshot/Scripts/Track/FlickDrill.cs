using TMPro;
using UnityEngine;

namespace Tapshot
{
    /// <summary>
    /// Round rules for the coin flick drill. The level goes up every few seconds and each level is harder:
    /// coins fly lower and faster, are thrown more often, come in twos and threes, and black coins appear.
    /// Shoot gold coins in the air for +1; shooting a black coin costs 3 points.
    /// Timer, results and the public leaderboard come from <see cref="TrackDrill"/>.
    /// </summary>
    public class FlickDrill : TrackDrill
    {
        [SerializeField] CoinTarget[] coins;
        [SerializeField] TMP_Text levelText;
        [SerializeField] float levelSeconds = 7f;
        [SerializeField] Vector2 xRange = new Vector2(-5.5f, 5.5f);
        [SerializeField] Vector2 zRange = new Vector2(7.5f, 11.5f);

        public const int GoldPoints = 1, BlackPenalty = 3;

        struct Level
        {
            public int coins;          // how many are in play at once
            public Vector2 apex;       // rise height range: lower = quicker flight
            public float sideways;     // max sideways travel during a flight, metres
            public float delay;        // pause before a coin is thrown again
            public float black;        // chance a throw is a black coin
            public string note;
        }

        // Flight time is 2·sqrt(2h/g): 4 m ≈ 1.8 s, 2.5 m ≈ 1.4 s, 1.5 m ≈ 1.1 s.
        static readonly Level[] Levels =
        {
            new Level { coins = 1, apex = new Vector2(3.6f, 4.2f), sideways = 2f, delay = 0.7f,  black = 0f,    note = "WARM UP" },
            new Level { coins = 1, apex = new Vector2(3.0f, 3.8f), sideways = 3f, delay = 0.55f, black = 0.2f,  note = "BLACK COINS: DON'T SHOOT" },
            new Level { coins = 2, apex = new Vector2(2.6f, 3.4f), sideways = 3f, delay = 0.5f,  black = 0.2f,  note = "TWO COINS" },
            new Level { coins = 2, apex = new Vector2(2.1f, 3.0f), sideways = 4f, delay = 0.35f, black = 0.25f, note = "FASTER" },
            new Level { coins = 3, apex = new Vector2(1.8f, 2.6f), sideways = 4.5f, delay = 0.3f, black = 0.25f, note = "THREE COINS" },
            new Level { coins = 3, apex = new Vector2(1.4f, 2.1f), sideways = 5.5f, delay = 0.2f, black = 0.3f,  note = "MAX SPEED" },
        };

        int points, level = 1, shownLevel;
        float elapsed, bannerTimer;
        string pendingBanner = "";

        public void Setup(CoinTarget[] coins, TMP_Text levelText)
        {
            this.coins = coins;
            this.levelText = levelText;
        }

        protected override void Awake()
        {
            base.Awake();
            foreach (var c in coins)
            {
                c.Finished += OnCoinFinished;
                c.ReadyAt = Time.time + 1f;                       // short beat before the first throw
            }
            CoinTarget.Shot += OnCoinShot;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            CoinTarget.Shot -= OnCoinShot;
            if (coins != null)
                foreach (var c in coins) if (c != null) c.Finished -= OnCoinFinished;
        }

        Level Current => Levels[Mathf.Min(level, Levels.Length) - 1];

        void OnCoinShot(CoinTarget coin, bool black) => points += black ? -BlackPenalty : GoldPoints;

        void OnCoinFinished(CoinTarget coin, bool shot)
        {
            coin.ReadyAt = Time.time + Current.delay + Random.Range(0f, 0.3f);
            PrepareSpot(coin);
        }

        // Pick the next launch spot (spread out from the other coins) and show the pad.
        readonly System.Collections.Generic.Dictionary<CoinTarget, Vector2> spots = new();

        void PrepareSpot(CoinTarget coin)
        {
            Vector2 best = Vector2.zero;
            float bestDist = -1f;
            for (int tries = 0; tries < 12; tries++)
            {
                var s = new Vector2(Random.Range(xRange.x, xRange.y), Random.Range(zRange.x, zRange.y));
                float d = 99f;
                foreach (var c in coins)
                {
                    if (c == coin) { if (spots.TryGetValue(c, out var old)) d = Mathf.Min(d, Mathf.Abs(old.x - s.x) * 0.6f); continue; }
                    Vector2 other = c.InAir ? new Vector2(c.transform.position.x, c.transform.position.z) : spots.TryGetValue(c, out var o) ? o : new Vector2(99, 99);
                    d = Mathf.Min(d, Mathf.Abs(other.x - s.x));
                }
                if (d > bestDist) { bestDist = d; best = s; }
            }
            spots[coin] = best;
            coin.ShowPad(best);
        }

        protected override void Tick()
        {
            elapsed += Time.deltaTime;
            int newLevel = 1 + Mathf.FloorToInt(elapsed / levelSeconds);
            if (newLevel != level)
            {
                level = newLevel;
                bannerTimer = 2.2f;
                pendingBanner = Current.note;
            }

            var cfg = Current;
            for (int i = 0; i < coins.Length && i < cfg.coins; i++)
            {
                var coin = coins[i];
                if (coin.InAir || Time.time < coin.ReadyAt) continue;
                if (!spots.ContainsKey(coin)) PrepareSpot(coin);
                Vector2 spot = spots[coin];
                bool black = level >= 2 && Random.value < cfg.black;
                float landX = Mathf.Clamp(spot.x + Random.Range(-cfg.sideways, cfg.sideways), xRange.x, xRange.y);
                coin.Launch(spot, Random.Range(cfg.apex.x, cfg.apex.y), landX, Random.Range(-1f, 1f), black);
            }

            if (bannerTimer > 0f) bannerTimer -= Time.deltaTime;
        }

        protected override void Refresh()
        {
            timeText.text = Mathf.CeilToInt(timeLeft).ToString();
            scoreText.text = $"<color=#9AA4B2>POINTS</color>  {points}";
            float acc = shots > 0 ? 100f * hits / shots : 0f;
            accuracyText.text = $"<color=#9AA4B2>ACC</color>  {acc:0}%";
            if (levelText != null)
            {
                string banner = bannerTimer > 0f ? $"\n<size=20><color=#FF7A1A>{pendingBanner}</color></size>" : "";
                levelText.text = $"<color=#9AA4B2>LEVEL</color>  {level}{banner}";
            }
        }

        int FinalPoints => Mathf.Max(0, points);

        protected override string Headline =>
            $"<color=#FF7A1A>{points}</color> points  ·  level {level}";

        protected override void GetScore(out int score, out int outOf, out float tieBreak)
        {
            score = FinalPoints;
            outOf = Mathf.Max(shots, FinalPoints);      // the table needs points <= shots
            tieBreak = shots > 0 ? 100f * hits / shots : 0f;
        }

        protected override string BoardLine(Leaderboard.Entry entry) => $"{entry.hits} pts  ·  {entry.accuracy:0}%";
    }
}
