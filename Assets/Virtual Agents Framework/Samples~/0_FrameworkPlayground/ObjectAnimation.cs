using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

namespace i5.VirtualAgents.Examples
{
    public class ObjectAnimation : MonoBehaviour
    {
        public bool startAutomatically = false;
        public float waitBeforeClick = 0.65f;
        public Transform movingPart = null;
        public bool goingUp = false;
        public float keyboardHoverDuration = 1.5f;
        public float keyboardFigure8Width = 0.015f;
        public float keyboardFigure8Height = 0.007f;
        public float keyboardFigure8Speed = 6f;
        public float keyboardStrokeDepth = 0.02f;
        public Vector2 keyboardStrokeIntervalRange = new Vector2(0.08f, 0.2f);
        public float keyboardStrokeDuration = 0.08f;

        private Vector3 restingLocalPosition;
        private Coroutine activeCoroutine;

        private void Awake()
        {
            if (!movingPart)
            {
                movingPart = transform;
            }
            restingLocalPosition = movingPart.localPosition;
        }

        private void Start()
        {
            if (startAutomatically)
            {
                KeyboardStart();
            }
        }

        public void StartPressed()
        {
            RestartAnimation(MoveDownAndUp());
        }

        public void KeyboardStart()
        {
            RestartAnimation(KeyboardStrokes());
        }

        private void RestartAnimation(IEnumerator routine)
        {
            if (activeCoroutine != null)
            {
                StopCoroutine(activeCoroutine);
                movingPart.localPosition = restingLocalPosition;
            }
            activeCoroutine = StartCoroutine(routine);
        }

        /// <summary>
        /// Moves the target part down (or up) and back to its resting position using an S-curve.
        /// </summary>
        public IEnumerator MoveDownAndUp()
        {
            float elapsed = 0f;
            while (elapsed < waitBeforeClick)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            Vector3 targetPos = restingLocalPosition + (goingUp ? Vector3.up : Vector3.down) * 0.5f;
            float duration = 1f;
            float halfDuration = duration / 2f;

            elapsed = 0f;
            while (elapsed < halfDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / halfDuration);
                float eased = Mathf.SmoothStep(0f, 1f, t);
                movingPart.localPosition = Vector3.Lerp(restingLocalPosition, targetPos, eased);
                yield return null;
            }

            elapsed = 0f;
            while (elapsed < halfDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / halfDuration);
                float eased = Mathf.SmoothStep(0f, 1f, t);
                movingPart.localPosition = Vector3.Lerp(targetPos, restingLocalPosition, eased);
                yield return null;
            }

            movingPart.localPosition = restingLocalPosition;
            activeCoroutine = null;
        }

        public IEnumerator KeyboardStrokes()
        {
            float elapsed = 0f;
            while (elapsed < waitBeforeClick)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            float minInterval = Mathf.Min(keyboardStrokeIntervalRange.x, keyboardStrokeIntervalRange.y);
            float maxInterval = Mathf.Max(keyboardStrokeIntervalRange.x, keyboardStrokeIntervalRange.y);
            float strokeTimer = Random.Range(minInterval, maxInterval);
            float strokeProgress = 1f;

            elapsed = 0f;
            while (elapsed < keyboardHoverDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed * keyboardFigure8Speed;
                float x = Mathf.Sin(t) * keyboardFigure8Width;
                float y = Mathf.Sin(2f * t) * keyboardFigure8Height;

                strokeTimer -= Time.deltaTime;
                if (strokeTimer <= 0f)
                {
                    strokeTimer = Random.Range(minInterval, maxInterval);
                    strokeProgress = 0f;
                }

                float strokeOffset = 0f;
                if (strokeProgress < 1f)
                {
                    strokeProgress += Time.deltaTime / Mathf.Max(0.01f, keyboardStrokeDuration);
                    float strokePhase = Mathf.Clamp01(strokeProgress);
                    float tapCurve = Mathf.Sin(strokePhase * Mathf.PI);
                    strokeOffset = -tapCurve * keyboardStrokeDepth;
                }

                movingPart.localPosition = restingLocalPosition + new Vector3(x, y + strokeOffset, 0f);
                yield return null;
            }

            movingPart.localPosition = restingLocalPosition;
            activeCoroutine = null;
        }
    }
}
