using System.Collections;
using UnityEngine;

namespace MeowAndDough
{
    /// <summary>
    /// Small reusable "game feel" coroutines (shake, pop). Use like:
    ///     StartCoroutine(Juice.Shake(transform, 0.2f, 0.08f));
    /// </summary>
    public static class Juice
    {
        /// <summary>Quick horizontal wobble that fades out. Good for "can't do that" feedback.</summary>
        public static IEnumerator Shake(Transform t, float duration, float amplitude)
        {
            Vector3 origin = t.localPosition;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float fade = 1f - Mathf.Clamp01(elapsed / duration);
                t.localPosition = origin + new Vector3(Mathf.Sin(elapsed * 60f) * amplitude * fade, 0f, 0f);
                yield return null;
            }
            t.localPosition = origin;
        }

        /// <summary>Scales up and back down. Good for "success" / "ready" feedback.</summary>
        public static IEnumerator Pop(Transform t, float scaleMultiplier = 1.2f, float duration = 0.15f)
        {
            Vector3 baseScale = t.localScale;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float k = Mathf.Sin(Mathf.Clamp01(elapsed / duration) * Mathf.PI);
                t.localScale = baseScale * (1f + (scaleMultiplier - 1f) * k);
                yield return null;
            }
            t.localScale = baseScale;
        }
    }
}
