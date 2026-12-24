using System;
using UnityEngine;

namespace Tapshot
{
    /// <summary>
    /// The Christmas easter egg: shoot the little star that crosses the sky and it unlocks Santa's sleigh and the
    /// Jingle Bells music. Until then nothing of it is loaded: no song, no Santa, no audio context.
    /// </summary>
    public static class ChristmasEgg
    {
        const string Pref = "Tapshot.ChristmasUnlocked";

        public static bool Unlocked => PlayerPrefs.GetInt(Pref, 0) == 1;
        public static event Action JustUnlocked;

        public static void Unlock()
        {
            if (Unlocked) return;
            PlayerPrefs.SetInt(Pref, 1);
            PlayerPrefs.Save();
            JustUnlocked?.Invoke();
        }
    }
}
