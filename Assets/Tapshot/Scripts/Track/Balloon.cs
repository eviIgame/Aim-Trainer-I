using UnityEngine;

namespace Tapshot
{
    /// <summary>
    /// A balloon that pops when shot (puffs up, then vanishes). By default it stays gone;
    /// tick "Respawn" to make it re-inflate after a delay. Needs a collider so the player's raycast can hit it.
    /// </summary>
    public class Balloon : MonoBehaviour
    {
        [SerializeField] bool respawn = false;
        [SerializeField] float respawnSeconds = 2.5f;
        [SerializeField] float popPuffTime = 0.07f;
        [SerializeField] float puffScale = 1.3f;
        [SerializeField] float inflateTime = 0.3f;

        Renderer[] renderers;
        Collider[] colliders;
        Vector3 baseScale;
        bool popped;
        float timer;

        public bool IsPopped => popped;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            colliders = GetComponentsInChildren<Collider>(true);
            baseScale = transform.localScale;
        }

        public void Pop()
        {
            if (popped) return;
            popped = true;
            timer = 0f;
            foreach (var c in colliders) c.enabled = false;
        }

        void Update()
        {
            if (!popped) return;
            timer += Time.deltaTime;

            if (timer < popPuffTime)
            {
                transform.localScale = baseScale * Mathf.Lerp(1f, puffScale, timer / popPuffTime);
                return;
            }

            if (!respawn)
            {
                // Gone for good.
                SetVisible(false);
                enabled = false;
                return;
            }

            if (timer < respawnSeconds)
            {
                SetVisible(false);
                return;
            }

            float t = (timer - respawnSeconds) / inflateTime;
            if (t >= 1f)
            {
                transform.localScale = baseScale;
                foreach (var c in colliders) c.enabled = true;
                popped = false;
                return;
            }
            SetVisible(true);
            transform.localScale = baseScale * Mathf.SmoothStep(0f, 1f, t);
        }

        void SetVisible(bool visible)
        {
            foreach (var r in renderers) r.enabled = visible;
        }
    }
}
