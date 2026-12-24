using System;
using UnityEngine;

namespace Tapshot
{
    /// <summary>The small flying star. The player's shot calls <see cref="Hit"/>.</summary>
    public class ChristmasStar : MonoBehaviour
    {
        public static event Action<ChristmasStar> Shot;

        public void Hit() => Shot?.Invoke(this);
    }
}
