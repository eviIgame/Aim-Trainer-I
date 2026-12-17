using System;
using UnityEngine;

namespace Tapshot
{
    /// <summary>
    /// One coin that is tossed up from the table and falls back under real gravity (Physics.gravity).
    /// It can only be shot while it is in the air. A gold coin is good to hit; a black coin costs points.
    /// <see cref="FlickDrill"/> decides when and how each coin is launched.
    /// </summary>
    [DefaultExecutionOrder(-50)]   // move before the player shoots, so the collider matches what was drawn
    public class CoinTarget : MonoBehaviour
    {
        [SerializeField] Transform visual;                 // the spinning coin model
        [SerializeField] Transform launchPad;              // marks where this coin will be thrown from
        [SerializeField] PlayerController player;          // coin stops when the round is over
        [SerializeField] Material shardMaterial;
        [SerializeField] Material blackMaterial;
        [SerializeField] float surfaceY = 0f;              // top of the table: coins launch from it and land on it
        [SerializeField] float spinSpeed = 240f;           // degrees / second around the vertical axis
        [SerializeField] float tumbleSpeed = 90f;          // slow flip so the edge catches the light

        /// <summary>Raised when the player shoots a coin in the air: (coin, isBlack).</summary>
        public static event Action<CoinTarget, bool> Shot;
        /// <summary>Raised when the coin leaves play: shot, or landed on the table.</summary>
        public event Action<CoinTarget, bool> Finished;

        Vector3 velocity;
        bool inAir, black;
        float diameter = 1.1f;
        float tumble;
        SphereCollider hitCollider;
        Renderer[] renderers;
        Material[][] goldMaterials;

        public bool InAir => inAir;
        public bool IsBlack => black;
        public float ReadyAt { get; set; }                 // earliest time the next throw may start
        public Vector3 PadPosition => launchPad != null ? launchPad.position : transform.position;

        public void Setup(Transform visual, Transform launchPad, PlayerController player, Material shardMaterial, Material blackMaterial, float surfaceY)
        {
            this.visual = visual;
            this.launchPad = launchPad;
            this.player = player;
            this.shardMaterial = shardMaterial;
            this.blackMaterial = blackMaterial;
            this.surfaceY = surfaceY;
        }

        void Awake()
        {
            // Menu's target size picks the coin size (S, M, L).
            float[] sizes = { 0.7f, 1.1f, 1.7f };
            diameter = sizes[Mathf.Clamp((int)SessionSettings.TargetSize, 0, sizes.Length - 1)];
            transform.localScale = Vector3.one * diameter;

            hitCollider = GetComponent<SphereCollider>();
            if (hitCollider == null) hitCollider = gameObject.AddComponent<SphereCollider>();
            hitCollider.radius = 0.5f;

            renderers = visual.GetComponentsInChildren<Renderer>(true);
            goldMaterials = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++) goldMaterials[i] = renderers[i].sharedMaterials;

            SetCoinVisible(false);
            if (launchPad != null) launchPad.gameObject.SetActive(false);
        }

        /// <summary>Where on the table a coin of this size rests.</summary>
        public float RestHeight => surfaceY + diameter * 0.5f;

        /// <summary>Starts a throw from <paramref name="spot"/> (x, z on the table).</summary>
        /// <param name="apex">Height the coin rises above the table, metres. Lower = quicker flight (t = 2·sqrt(2h/g)).</param>
        /// <param name="landX">Where along the table it comes down.</param>
        public void Launch(Vector2 spot, float apex, float landX, float depthDrift, bool blackCoin)
        {
            float g = Mathf.Abs(Physics.gravity.y);
            float vy = Mathf.Sqrt(2f * g * apex);
            float flightTime = 2f * vy / g;                       // up and back to the launch height

            transform.position = new Vector3(spot.x, RestHeight, spot.y);
            velocity = new Vector3((landX - spot.x) / flightTime, vy, depthDrift);
            tumble = UnityEngine.Random.value * 360f;
            SetBlack(blackCoin);
            inAir = true;
            SetCoinVisible(true);
            if (launchPad != null) launchPad.gameObject.SetActive(false);
        }

        /// <summary>Shows where the next throw will start, so the player can get ready.</summary>
        public void ShowPad(Vector2 spot)
        {
            if (launchPad == null) return;
            launchPad.position = new Vector3(spot.x, surfaceY + 0.01f, spot.y);
            launchPad.gameObject.SetActive(true);
        }

        void SetBlack(bool on)
        {
            black = on;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!on) { renderers[i].sharedMaterials = goldMaterials[i]; continue; }
                var mats = new Material[goldMaterials[i].Length];
                for (int k = 0; k < mats.Length; k++) mats[k] = blackMaterial;
                renderers[i].sharedMaterials = mats;
            }
        }

        void Update()
        {
            if (!inAir) return;
            if (player != null && !player.InputEnabled) return;   // round over: freeze

            // Ballistic flight under the project's gravity.
            velocity += Physics.gravity * Time.deltaTime;
            transform.position += velocity * Time.deltaTime;
            tumble += tumbleSpeed * Time.deltaTime;
            visual.localRotation = Quaternion.Euler(Mathf.Sin(tumble * Mathf.Deg2Rad) * 35f, Time.time * spinSpeed, 0f);
            Physics.SyncTransforms();   // so a raycast this frame sees the new position

            if (transform.position.y <= RestHeight && velocity.y < 0f) Leave(false);
        }

        /// <summary>Called by the player's shot. Only counts while in the air. Returns true for a gold coin.</summary>
        public bool Hit()
        {
            if (!inAir) return false;
            bool wasBlack = black;
            SpawnShards();
            Shot?.Invoke(this, wasBlack);
            Leave(true);
            return !wasBlack;   // a black coin counts as a miss for accuracy
        }

        void Leave(bool shot)
        {
            inAir = false;
            SetCoinVisible(false);
            Finished?.Invoke(this, shot);
        }

        void SetCoinVisible(bool on)
        {
            if (visual != null) visual.gameObject.SetActive(on);
            if (hitCollider != null) hitCollider.enabled = on;
        }

        void SpawnShards()
        {
            if (shardMaterial == null) return;
            var mat = black ? blackMaterial : shardMaterial;
            for (int i = 0; i < 9; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(go.GetComponent<Collider>());
                go.GetComponent<Renderer>().sharedMaterial = mat;
                go.transform.position = transform.position;
                go.transform.localScale = Vector3.one * diameter * 0.14f;
                go.AddComponent<CoinShard>().Launch(velocity * 0.4f + UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(2f, 5f));
            }
        }
    }

    /// <summary>A tiny fragment that flies out of a shot coin, falls and shrinks away.</summary>
    public class CoinShard : MonoBehaviour
    {
        Vector3 velocity, spin, startScale;
        float age;
        const float Life = 0.6f;

        public void Launch(Vector3 v)
        {
            velocity = v;
            spin = UnityEngine.Random.onUnitSphere * 540f;
            startScale = transform.localScale;
        }

        void Update()
        {
            age += Time.deltaTime;
            velocity += Physics.gravity * Time.deltaTime;
            transform.position += velocity * Time.deltaTime;
            transform.Rotate(spin * Time.deltaTime);
            transform.localScale = startScale * Mathf.Clamp01(1f - age / Life);
            if (age >= Life) Destroy(gameObject);
        }
    }
}
