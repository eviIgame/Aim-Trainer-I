using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Tapshot
{
    /// <summary>
    /// First-person aim controller: mouse look (cursor locked) and left-click hitscan shooting
    /// from the camera centre, which is where the UI crosshair sits.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] Camera playerCamera;
        [SerializeField] float sensitivity = 0.08f;      // degrees per mouse pixel
        [SerializeField] float maxYaw = 50f;
        [SerializeField] float maxPitch = 35f;
        [SerializeField] float range = 100f;
        [SerializeField] LayerMask hitMask = ~0;

        [SerializeField] float fireInterval = 0.15f;     // seconds between shots
        [SerializeField] int maxAmmo = 0;                // 0 = unlimited
        [SerializeField] bool shootingEnabled = true;    // off for tools that handle the trigger themselves (water)
        [SerializeField] float startPitch = 0f;          // degrees, positive looks down

        float yaw, pitch, baseYaw, nextFireTime;
        int ammoLeft;

        public bool LimitedAmmo => maxAmmo > 0;
        public int Ammo => ammoLeft;
        public int MaxAmmo => maxAmmo;

        /// <summary>Fired when the ammo count changes. Arguments: bullets left, magazine size.</summary>
        public event Action<int, int> AmmoChanged;

        /// <summary>Fired when the trigger is pulled with no ammo left.</summary>
        public event Action DryFired;

        public void SetMaxAmmo(int count)
        {
            maxAmmo = Mathf.Max(0, count);
            ammoLeft = maxAmmo;
            AmmoChanged?.Invoke(ammoLeft, maxAmmo);
        }

        /// <summary>Fired on every shot. Arguments: whether it hit a target, and the target (or null for a balloon).</summary>
        public event Action<bool, TrackTarget> Shot;

        /// <summary>Fired on every shot with the ray origin and where the bullet landed (for tracers and effects).</summary>
        public event Action<Vector3, Vector3, bool> ShotFired;

        /// <summary>When false, look and shooting are ignored.</summary>
        public bool InputEnabled { get; set; } = true;

        public void Setup(Camera cam) => playerCamera = cam;

        /// <summary>Mouse look only: another component handles the trigger.</summary>
        public void SetLookOnly(float initialPitch)
        {
            shootingEnabled = false;
            startPitch = initialPitch;
        }

        /// <summary>Points the player at a heading and downward angle and recentres the look limits there.</summary>
        public void SetFacing(float yawDegrees, float pitchDegrees)
        {
            baseYaw = yawDegrees;
            yaw = 0f;
            pitch = pitchDegrees;
            transform.rotation = Quaternion.Euler(pitch, baseYaw, 0f);
        }

        /// <summary>Turns the player's facing (and look limits) by some degrees, e.g. when walking around something.</summary>
        public void RotateBase(float degrees)
        {
            baseYaw += degrees;
            transform.rotation = Quaternion.Euler(pitch, baseYaw + yaw, 0f);
        }

        void Awake()
        {
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
            // Look limits are relative to whichever way the player is facing when the scene starts.
            baseYaw = transform.eulerAngles.y;
            yaw = 0f;
            pitch = startPitch;
            ammoLeft = maxAmmo;
        }

        void OnEnable() => SetCursorLocked(true);

        void OnDisable() => SetCursorLocked(false);

        public static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null || !InputEnabled) return;

            // Re-lock if focus was lost and regained (the first click only re-locks).
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (mouse.leftButton.wasPressedThisFrame) SetCursorLocked(true);
                return;
            }

            Vector2 delta = mouse.delta.ReadValue() * sensitivity;
            yaw = Mathf.Clamp(yaw + delta.x, -maxYaw, maxYaw);
            pitch = Mathf.Clamp(pitch - delta.y, -maxPitch, maxPitch);
            transform.rotation = Quaternion.Euler(pitch, baseYaw + yaw, 0f);

            if (shootingEnabled && mouse.leftButton.wasPressedThisFrame && Time.time >= nextFireTime) Fire();
        }

        void Fire()
        {
            nextFireTime = Time.time + fireInterval;

            if (LimitedAmmo)
            {
                if (ammoLeft <= 0)
                {
                    DryFired?.Invoke();      // empty: click, no shot
                    return;
                }
                ammoLeft--;
                AmmoChanged?.Invoke(ammoLeft, maxAmmo);
            }

            Transform t = playerCamera != null ? playerCamera.transform : transform;
            Vector3 origin = t.position;
            Vector3 point = origin + t.forward * range;
            bool hitTarget = false;
            TrackTarget target = null;

            if (Physics.Raycast(origin, t.forward, out RaycastHit hit, range, hitMask, QueryTriggerInteraction.Ignore))
            {
                point = hit.point;
                if (hit.collider.TryGetComponent(out target))
                {
                    hitTarget = true;
                }
                else if (hit.collider.TryGetComponent(out ChristmasStar xmasStar))
                {
                    xmasStar.Hit();   // the easter egg: just a normal shot (no hit) as far as the score goes
                }
                else if (hit.collider.TryGetComponent(out CoinTarget coin))
                {
                    hitTarget = coin.Hit();   // only counts while the coin is in the air
                }
                else
                {
                    var balloon = hit.collider.GetComponentInParent<Balloon>();
                    if (balloon != null)
                    {
                        balloon.Pop();
                        hitTarget = true;
                    }
                }
            }

            ShotFired?.Invoke(origin, point, hitTarget);
            Shot?.Invoke(hitTarget, target);
        }
    }
}
