using UnityEngine;
using UnityEngine.InputSystem;

namespace Tapshot
{
    /// <summary>Hold the left mouse button to spray water where the crosshair points and wash the car.</summary>
    public class WaterSprayer : MonoBehaviour
    {
        [SerializeField] PlayerController player;
        [SerializeField] DirtyCar car;
        [SerializeField] Camera playerCamera;
        [SerializeField] Transform muzzle;
        [SerializeField] ParticleSystem stream, splash;
        [SerializeField] float range = 12f;
        [SerializeField] float washRadius = 0.4f;     // metres
        [SerializeField] float washRate = 2.6f;       // dirt removed per second at the edge of the jet
        [SerializeField] float streamSpeed = 18f;

        float splashDebt;

        /// <summary>Switches to a new vehicle: its own jet size, wash speed and reach.</summary>
        public void Apply(DirtyCar vehicle)
        {
            car = vehicle;
            washRadius = vehicle.WashRadius;
            washRate = vehicle.WashRate;
            range = vehicle.SprayRange;
        }

        public void Setup(PlayerController player, DirtyCar car, Camera cam, Transform muzzle,
            ParticleSystem stream, ParticleSystem splash)
        {
            this.player = player;
            this.car = car;
            playerCamera = cam;
            this.muzzle = muzzle;
            this.stream = stream;
            this.splash = splash;
        }

        void Update()
        {
            var mouse = Mouse.current;
            bool spraying = mouse != null && mouse.leftButton.isPressed && player.InputEnabled &&
                            Cursor.lockState == CursorLockMode.Locked;

            var emission = stream.emission;
            emission.enabled = spraying;
            if (!spraying) return;
            if (!stream.isPlaying) stream.Play();

            Transform eye = playerCamera.transform;
            bool hitSomething = Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, range);
            Vector3 point = hitSomething ? hit.point : eye.position + eye.forward * range;

            // Aim the nozzle at the point under the crosshair and let droplets live just long enough to reach it.
            Vector3 toPoint = point - muzzle.position;
            muzzle.rotation = Quaternion.LookRotation(toPoint);
            var main = stream.main;
            main.startSpeed = streamSpeed;
            main.startLifetime = toPoint.magnitude / streamSpeed;

            if (!hitSomething || hit.collider.GetComponentInParent<DirtyCar>() != car) return;

            car.Wash(hit.point, eye.forward, washRadius, washRate * Time.deltaTime);

            splashDebt += 90f * Time.deltaTime;
            int count = (int)splashDebt;
            if (count > 0)
            {
                splashDebt -= count;
                splash.transform.SetPositionAndRotation(hit.point + hit.normal * 0.03f, Quaternion.LookRotation(hit.normal));
                splash.Emit(count);
            }
        }
    }
}
