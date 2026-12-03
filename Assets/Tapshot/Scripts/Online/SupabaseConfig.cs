namespace Tapshot
{
    /// <summary>
    /// Connection settings for the public leaderboard. The publishable key is designed to ship inside a client;
    /// what it may do is limited by the row level security policies in supabase/leaderboard.sql.
    /// Never put a secret / service_role key here.
    /// </summary>
    public static class SupabaseConfig
    {
        /// <summary>Project URL, e.g. "https://abcdefgh.supabase.co" (Supabase dashboard, Project Settings, API).</summary>
        public const string Url = "https://dhfcsnftinqtsxcilmif.supabase.co";

        public const string PublishableKey = "sb_publishable_0ijaXlASijzIUrCL4qPJcg_Q7WUXhQD";
    }
}
