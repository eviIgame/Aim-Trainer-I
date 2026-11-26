using UnityEngine;
using UnityEngine.InputSystem;

namespace Tapshot
{
    /// <summary>
    /// First-person revolver animation: idle breathing, mouse-look sway, and on every shot a recoil kick,
    /// muzzle flash and a short tracer from the barrel to where the bullet landed.
    /// Put this on the rig object that holds the revolver and hand, parented to the camera.
    /// </summary>
    public class RevolverViewmodel : MonoBehaviour
    {
        [SerializeField] PlayerController player;
        [SerializeField] Transform muzzle;
        [SerializeField] GameObject flashObject;
        [SerializeField] Light flashLight;
        [SerializeField] LineRenderer tracer;

        [Header("Recoil")]
        [SerializeField] Vector3 kickPosition = new Vector3(0f, 0.012f, -0.07f);
        [SerializeField] float kickPitch = 10f;       // degrees, muzzle rises
        [SerializeField] float recoverTime = 0.09f;

        [Header("Idle / sway")]
        [SerializeField] float breathAmount = 0.0025f;
        [SerializeField] float swayAmount = 0.35f;    // degrees per mouse pixel
        [SerializeField] float swayMax = 4f;
        [SerializeField] float swaySmooth = 0.08f;

        [Header("Effects")]
        [SerializeField] float flashSeconds = 0.05f;
        [SerializeField] float tracerSeconds = 0.08f;
        [SerializeField] float tracerWidth = 0.05f;

        Vector3 restPosition;
        Quaternion restRotation;
        Vector3 kickOffset, kickVelocity;
        float pitchOffset, pitchVelocity;
        Vector2 sway, swayVelocity;
        float flashTimer, tracerTimer;

        public void Setup(PlayerController player, Transform muzzle, GameObject flashObject, Light flashLight, LineRenderer tracer)
        {
            this.player = player;
            this.muzzle = muzzle;
            this.flashObject = flashObject;
            this.flashLight = flashLight;
            this.tracer = tracer;
        }

        void Awake()
        {
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            if (player == null) player = GetComponentInParent<PlayerController>();
            if (player == null) player = FindFirstObjectByType<PlayerController>();
            SetFlash(false);
            if (tracer != null) tracer.enabled = false;
        }

        void OnEnable()
        {
            if (player == null) return;
            player.ShotFired += OnShotFired;
            player.DryFired += OnDryFired;
        }

        void OnDisable()
        {
            if (player == null) return;
            player.ShotFired -= OnShotFired;
            player.DryFired -= OnDryFired;
        }

        // Empty chamber: a small hammer-click twitch, no flash or tracer.
        void OnDryFired()
        {
            kickOffset += kickPosition * 0.2f;
            pitchOffset += kickPitch * 0.25f;
        }

        void OnShotFired(Vector3 origin, Vector3 point, bool hit)
        {
            kickOffset += kickPosition;
            pitchOffset += kickPitch;

            flashTimer = flashSeconds;
            SetFlash(true);
            if (flashObject != null)
            {
                flashObject.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                flashObject.transform.localScale = Vector3.one * Random.Range(0.8f, 1.2f);
            }

            if (tracer != null && muzzle != null)
            {
                tracer.positionCount = 2;
                tracer.SetPosition(0, muzzle.position);
                tracer.SetPosition(1, point);
                tracer.widthMultiplier = tracerWidth;
                tracer.enabled = true;
                tracerTimer = tracerSeconds;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;

            // Recoil recovers with a critically damped spring.
            kickOffset = Vector3.SmoothDamp(kickOffset, Vector3.zero, ref kickVelocity, recoverTime);
            pitchOffset = Mathf.SmoothDamp(pitchOffset, 0f, ref pitchVelocity, recoverTime);

            // Mouse-look sway: the gun lags slightly behind the camera.
            Vector2 look = Vector2.zero;
            if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
                look = Mouse.current.delta.ReadValue();
            Vector2 swayTarget = new Vector2(
                Mathf.Clamp(look.y * swayAmount, -swayMax, swayMax),     // pitch
                Mathf.Clamp(-look.x * swayAmount, -swayMax, swayMax));   // yaw
            sway = Vector2.SmoothDamp(sway, swayTarget, ref swayVelocity, swaySmooth);

            float breath = Mathf.Sin(Time.time * 1.6f) * breathAmount;

            transform.localPosition = restPosition + kickOffset + new Vector3(0f, breath, 0f);
            transform.localRotation = restRotation * Quaternion.Euler(-pitchOffset + sway.x, sway.y, 0f);

            if (flashTimer > 0f)
            {
                flashTimer -= dt;
                if (flashTimer <= 0f) SetFlash(false);
            }

            if (tracerTimer > 0f && tracer != null)
            {
                tracerTimer -= dt;
                tracer.widthMultiplier = tracerWidth * Mathf.Clamp01(tracerTimer / tracerSeconds);
                if (tracerTimer <= 0f) tracer.enabled = false;
            }
        }

        void SetFlash(bool on)
        {
            if (flashObject != null) flashObject.SetActive(on);
            if (flashLight != null) flashLight.enabled = on;
        }
    }
}
