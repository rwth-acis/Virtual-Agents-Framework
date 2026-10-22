using System;
using UnityEngine;
using System.Collections;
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
        
        private void Start()
        {
            if (startAutomatically)
            {
                StartCoroutine(keyboardStrokes());
            }
        }
        public void startPressed()
        {
            Debug.Log("startPressed");
            StartCoroutine(moveDownAndUp());
        }
        
        public void keyboardStart()
        {
            StartCoroutine(keyboardStrokes());
        }
        
        /// <summary>
        /// When method is called object moves down for a second and then up again. The movement is in an S-curve
        /// </summary>
        public IEnumerator moveDownAndUp()
        {
            if(!movingPart )
            {
                movingPart = transform;
            }
            // Wait for the specified time
            float elapsed = 0f;
            while (elapsed < waitBeforeClick)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            Vector3 startPos = movingPart.transform.localPosition;
            Vector3 newPos = startPos + (goingUp ? Vector3.up : Vector3.down) * 0.5f;
            float duration = 1f;
            float halfDuration = duration / 2f;
            
            // Move down with S-curve (first 0.5 seconds)
            elapsed = 0f;
            while (elapsed < halfDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / halfDuration);
                float eased = Mathf.SmoothStep(0f, 1f, t);
                movingPart.transform.localPosition = Vector3.Lerp(startPos, newPos, eased);
                yield return null;
            }
            
            // Move back up with S-curve (next 0.5 seconds)
            elapsed = 0f;
            while (elapsed < halfDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / halfDuration);
                float eased = Mathf.SmoothStep(0f, 1f, t);
                movingPart.transform.localPosition = Vector3.Lerp(newPos, startPos, eased);
               yield return null;
            }
            
            movingPart.transform.localPosition = startPos;
        }
        
        public IEnumerator keyboardStrokes()
        {
            if(!movingPart )
            {
                movingPart = transform;
            }
            // Wait for the specified time
            float elapsed = 0f;
            while (elapsed < waitBeforeClick)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            Vector3 startPos = movingPart.transform.localPosition;
            float strokeTimer = Random.Range(
                Mathf.Min(keyboardStrokeIntervalRange.x, keyboardStrokeIntervalRange.y),
                Mathf.Max(keyboardStrokeIntervalRange.x, keyboardStrokeIntervalRange.y));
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
                    strokeTimer = Random.Range(
                        Mathf.Min(keyboardStrokeIntervalRange.x, keyboardStrokeIntervalRange.y),
                        Mathf.Max(keyboardStrokeIntervalRange.x, keyboardStrokeIntervalRange.y));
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

                movingPart.transform.localPosition = startPos + new Vector3(x, y + strokeOffset, 0f);
                yield return null;
            }

            movingPart.transform.localPosition = startPos;
        }
    }
}
