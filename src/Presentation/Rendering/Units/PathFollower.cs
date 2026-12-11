using System.Collections.Generic;
using System.Collections;
using UnityEngine;

namespace WarlordRhapsody.Presentation.Rendering
{
    public class CharacterPathFollower : MonoBehaviour
    {
        [SerializeField] private float lookAheadDistance = 0.1f;

        public IEnumerator FollowPath(List<Vector3> path, float speed)
        {
            if (path == null || path.Count == 0)
                yield break;

            // Fallback to direct linear move if there's only one waypoint
            if (path.Count == 1)
            {
                yield return AltMoveTo(path[0], speed);
                yield break;
            }

            // Pad the list with duplicate endpoints for Catmull-Rom spline calculations
            List<Vector3> paddedPath = new List<Vector3>(path);
            paddedPath.Insert(0, path[0]);
            paddedPath.Add(path[path.Count - 1]);

            // Traverse each segment between original waypoints smoothly
            for (int i = 1; i < paddedPath.Count - 2; i++)
            {
                Vector3 p0 = paddedPath[i - 1];
                Vector3 p1 = paddedPath[i];     // Start of current segment
                Vector3 p2 = paddedPath[i + 1]; // End of current segment
                Vector3 p3 = paddedPath[i + 2];

                float segmentLength = EstimateSegmentLength(p0, p1, p2, p3);
                float t = 0f;

                while (t < 1f)
                {
                    // Advance parameter 't' based on speed and arc-length estimation
                    float step = (speed * Time.deltaTime) / Mathf.Max(segmentLength, 0.001f);
                    t += step;
                    t = Mathf.Clamp01(t);

                    Vector3 currentPos = EvaluateCatmullRom(p0, p1, p2, p3, t);

                    // Look ahead on the curve to calculate a smooth tangent vector for rotation
                    float lookAheadT = Mathf.Min(t + lookAheadDistance, 1f);
                    Vector3 lookAheadPos = EvaluateCatmullRom(p0, p1, p2, p3, lookAheadT);
                    Vector3 direction = (lookAheadPos - currentPos);
                    direction.y = 0f; // Keep rotation level on the ground plane

                    if (direction != Vector3.zero)
                    {
                        Quaternion targetRotation = Quaternion.LookRotation(direction);
                        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, 15f * Time.deltaTime);
                    }

                    transform.position = currentPos;
                    yield return null;
                }
            }

            // Snap precisely to the final destination to avoid floating-point drift
            transform.position = path[path.Count - 1];
        }

        private Vector3 EvaluateCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;

            float x = 0.5f * ((2f * p1.x) + (-p0.x + p2.x) * t + (2f * p0.x - 5f * p1.x + 4f * p2.x - p3.x) * t2 + (-p0.x + 3f * p1.x - 3f * p2.x + p3.x) * t3);
            float y = 0.5f * ((2f * p1.y) + (-p0.y + p2.y) * t + (2f * p0.y - 5f * p1.y + 4f * p2.y - p3.y) * t2 + (-p0.y + 3f * p1.y - 3f * p2.y + p3.y) * t3);
            float z = 0.5f * ((2f * p1.z) + (-p0.z + p2.z) * t + (2f * p0.z - 5f * p1.z + 4f * p2.z - p3.z) * t2 + (-p0.z + 3f * p1.z - 3f * p2.z + p3.z) * t3);

            return new Vector3(x, y, z);
        }

        private float EstimateSegmentLength(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int subdivisions = 10)
        {
            float length = 0f;
            Vector3 previous = p1;
            for (int i = 1; i <= subdivisions; i++)
            {
                float t = (float)i / subdivisions;
                Vector3 current = EvaluateCatmullRom(p0, p1, p2, p3, t);
                length += Vector3.Distance(previous, current);
                previous = current;
            }
            return length;
        }

        private IEnumerator AltMoveTo(Vector3 target, float speed)
        {
            while (Vector3.Distance(transform.position, target) > 0.01f)
            {
                transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
                yield return null;
            }
            transform.position = target;
        }
    }
}
