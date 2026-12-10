using UnityEngine;

namespace Tapshot
{
    /// <summary>The whole dirty car: passes water to its panels and reports how clean it is.</summary>
    public class DirtyCar : MonoBehaviour
    {
        DirtPanel[] panels;
        float startDirt = -1f;
        bool rinsing;

        /// <summary>0 = as dirty as at the start, 1 = spotless.</summary>
        public float CleanFraction
        {
            get
            {
                if (startDirt <= 0f) return 0f;
                float left = 0f;
                foreach (var p in panels) left += p.DirtAmount;
                return Mathf.Clamp01(1f - left / startDirt);
            }
        }

        void Start()
        {
            // Panels measure themselves in Awake, so the total is read here.
            panels = GetComponentsInChildren<DirtPanel>();
            startDirt = 0f;
            foreach (var p in panels) startDirt += p.DirtAmount;
        }

        public void Wash(Vector3 point, Vector3 sprayDirection, float radius, float amount)
        {
            if (panels == null) return;
            foreach (var p in panels) p.Wash(point, sprayDirection, radius, amount);
        }

        /// <summary>Fades away whatever specks are left.</summary>
        public void FinalRinse() => rinsing = true;

        void Update()
        {
            if (!rinsing) return;
            foreach (var p in panels) p.Rinse(Time.deltaTime * 1.5f);
        }
    }
}
