// ORIGIN - fixed benchmark camera for the finale: a corner of the start room, slowly swaying,
// so every configuration of the "final_cubes" experiment sees the same view.
using UnityEngine;

namespace Origin.Profiling
{
    public class FinaleCamera : MonoBehaviour
    {
        public Transform Room;
        float t0;

        void Start() => t0 = Time.time;

        void LateUpdate()
        {
            if (Room == null) return;
            float a = (225f + 20f * Mathf.Sin((Time.time - t0) * 0.35f)) * Mathf.Deg2Rad;
            var local = new Vector3(Mathf.Cos(a) * 3.3f, 2.9f, Mathf.Sin(a) * 3.3f);
            transform.position = Room.TransformPoint(local);
            transform.LookAt(Room.TransformPoint(new Vector3(0f, 0.8f, 0f)));
        }
    }
}
