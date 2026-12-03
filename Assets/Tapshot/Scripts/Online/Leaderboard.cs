using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Tapshot
{
    /// <summary>
    /// Public leaderboard backed by the Supabase REST API. One table holds all drills;
    /// rankings are separate per drill and round length.
    /// </summary>
    public static class Leaderboard
    {
        const string Table = "tapshot_scores";
        const int TimeoutSeconds = 10;
        public const int MaxNameLength = 16;

        [Serializable]
        public class Entry
        {
            public string player_name;
            public int hits;
            public float accuracy;
        }

        [Serializable]
        class NewScore
        {
            public string player_name;
            public string drill;
            public int hits;
            public int shots;
            public float accuracy;
            public int round_seconds;
            public string target_size;
        }

        [Serializable]
        class EntryList { public Entry[] items; }

        public static bool Configured => !string.IsNullOrEmpty(SupabaseConfig.Url);

        static string Endpoint => SupabaseConfig.Url.TrimEnd('/') + "/rest/v1/" + Table;

        /// <summary>Characters allowed in a public name (keeps rich text tags and control characters out).</summary>
        public static bool IsNameChar(char c) => c < 128 && (char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '-' || c == '.');

        /// <summary>Posts a score. <paramref name="done"/> receives null on success, otherwise an error message.</summary>
        public static IEnumerator Submit(string playerName, DrillType drill, int hits, int shots,
            int roundSeconds, TargetSize size, Action<string> done)
        {
            var body = JsonUtility.ToJson(new NewScore
            {
                player_name = playerName,
                drill = drill.ToString(),
                hits = hits,
                shots = shots,
                accuracy = shots > 0 ? 100f * hits / shots : 0f,
                round_seconds = roundSeconds,
                target_size = size.ToString(),
            });

            using var request = new UnityWebRequest(Endpoint, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
            };
            request.SetRequestHeader("apikey", SupabaseConfig.PublishableKey);
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Prefer", "return=minimal");
            yield return request.SendWebRequest();

            done(ErrorOf(request));
        }

        /// <summary>Fetches the best scores for a drill and round length.</summary>
        public static IEnumerator FetchTop(DrillType drill, int roundSeconds, int limit, Action<Entry[], string> done)
        {
            string url = Endpoint +
                         "?select=player_name,hits,accuracy" +
                         "&drill=eq." + drill +
                         "&round_seconds=eq." + roundSeconds +
                         "&order=hits.desc,accuracy.desc,created_at.asc" +
                         "&limit=" + limit;

            using var request = UnityWebRequest.Get(url);
            request.timeout = TimeoutSeconds;
            request.SetRequestHeader("apikey", SupabaseConfig.PublishableKey);
            yield return request.SendWebRequest();

            string error = ErrorOf(request);
            if (error != null)
            {
                done(null, error);
                yield break;
            }

            // JsonUtility can't read a top-level array, so wrap it.
            var list = JsonUtility.FromJson<EntryList>("{\"items\":" + request.downloadHandler.text + "}");
            done(list.items ?? Array.Empty<Entry>(), null);
        }

        static string ErrorOf(UnityWebRequest request)
        {
            if (request.result == UnityWebRequest.Result.Success) return null;
            Debug.LogWarning($"Leaderboard request failed ({request.responseCode}): {request.error}\n{request.downloadHandler?.text}");
            return request.responseCode > 0 ? "server error " + request.responseCode : "no connection";
        }
    }
}
