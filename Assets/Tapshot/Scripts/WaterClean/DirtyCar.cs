using UnityEngine;

namespace Tapshot
{
    /// <summary>One dirty vehicle (bicycle, motorbike, car, bus, plane): passes water to its panels and reports how clean it is.</summary>
    public class DirtyCar : MonoBehaviour
    {
        [SerializeField] string vehicleName = "Car";
        [SerializeField] float timeMultiplier = 1f;        // round length is RoundSeconds * this
        [SerializeField] float washRadius = 0.4f;          // jet size, metres
        [SerializeField] float washRate = 2.6f;
        [SerializeField] float sprayRange = 12f;
        [SerializeField] Vector3 orbitCenter = new Vector3(0f, 0.7f, 0f);
        [SerializeField] float eyeHeight = 2.05f;
        [SerializeField] Vector2 distanceRange = new Vector2(3.4f, 6.5f);
        [SerializeField] float walkSpeed = 3.2f;

        public string VehicleName => vehicleName;
        public float TimeMultiplier => timeMultiplier;
        public float WashRadius => washRadius;
        public float WashRate => washRate;
        public float SprayRange => sprayRange;
        public Vector3 OrbitCenter => orbitCenter;
        public float EyeHeight => eyeHeight;
        public Vector2 DistanceRange => distanceRange;
        public float WalkSpeed => walkSpeed;
        /// <summary>Downward look angle that frames the vehicle from the middle of its walking range.</summary>
        public float LookPitch => Mathf.Atan2(eyeHeight - orbitCenter.y, (distanceRange.x + distanceRange.y) * 0.5f) * Mathf.Rad2Deg;

        public void Configure(string name, float timeMultiplier, float washRadius, float washRate, float sprayRange,
            Vector3 orbitCenter, float eyeHeight, Vector2 distanceRange, float walkSpeed)
        {
            vehicleName = name;
            this.timeMultiplier = timeMultiplier;
            this.washRadius = washRadius;
            this.washRate = washRate;
            this.sprayRange = sprayRange;
            this.orbitCenter = orbitCenter;
            this.eyeHeight = eyeHeight;
            this.distanceRange = distanceRange;
            this.walkSpeed = walkSpeed;
        }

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
