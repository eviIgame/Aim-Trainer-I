using UnityEngine;
using UnityEngine.InputSystem;

namespace Tapshot
{
    /// <summary>A/D (or arrows) walk around the car, W/S step closer or back. The view turns with you.</summary>
    [RequireComponent(typeof(PlayerController))]
    public class WalkAroundCar : MonoBehaviour
    {
        [SerializeField] Vector3 center = Vector3.zero;
        [SerializeField] float walkSpeed = 3.2f;                       // metres per second
        [SerializeField] Vector2 distanceRange = new Vector2(3.4f, 6.5f);

        PlayerController player;
        float angle, distance, height;

        void Awake()
        {
            player = GetComponent<PlayerController>();
            Vector3 offset = transform.position - center;
            height = offset.y;
            offset.y = 0f;
            distance = offset.magnitude;
            angle = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
        }


        /// <summary>Moves to the start spot for a vehicle and uses its walking range and speed.</summary>
        public void Apply(DirtyCar vehicle)
        {
            center = vehicle.OrbitCenter;
            distanceRange = vehicle.DistanceRange;
            walkSpeed = vehicle.WalkSpeed;
            height = vehicle.EyeHeight;
            distance = (distanceRange.x + distanceRange.y) * 0.5f;
            angle = 180f;                                    // start on the -z side, looking toward +z
            transform.position = center + new Vector3(0f, 0f, -distance);
            transform.position = new Vector3(transform.position.x, height, transform.position.z);
            if (player == null) player = GetComponent<PlayerController>();
            player.SetFacing(0f, vehicle.LookPitch);
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k == null || !player.InputEnabled) return;

            float side = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
            float forward = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1f : 0f) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1f : 0f);
            if (side == 0f && forward == 0f) return;

            distance = Mathf.Clamp(distance - forward * walkSpeed * Time.deltaTime, distanceRange.x, distanceRange.y);
            // Moving right while facing the centre means the angle around it goes down.
            float turn = -side * walkSpeed / distance * Mathf.Rad2Deg * Time.deltaTime;
            angle += turn;

            float rad = angle * Mathf.Deg2Rad;
            transform.position = center + new Vector3(Mathf.Sin(rad) * distance, height, Mathf.Cos(rad) * distance);
            player.RotateBase(turn);
        }
    }
}
