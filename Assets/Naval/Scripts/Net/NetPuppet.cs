using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A ship this machine doesn't simulate: it follows the positions another machine reports, a
    /// moment behind so it can blend smoothly between them. Its rigidbody turns kinematic, so it
    /// still blocks other ships and stops cannonballs, but nothing here pushes it around.
    /// </summary>
    public class NetPuppet : MonoBehaviour
    {
        struct Sample { public double t; public Vector3 p; public Quaternion r; }

        [Tooltip("How far behind the newest report to show the ship (s). Covers network jitter.")]
        public float delay = 0.15f;
        /// <summary>Who reports this ship's position (for their clock).</summary>
        public ulong source;
        /// <summary>The reported velocity, for anything that wants to keep pace with the ship.</summary>
        public Vector3 Velocity { get; private set; }

        readonly List<Sample> samples = new();
        Rigidbody rb;

        public static NetPuppet Make(GameObject go, ulong source)
        {
            var p = go.GetComponent<NetPuppet>();
            if (p == null) p = go.AddComponent<NetPuppet>();
            p.source = source;
            var rb = go.GetComponent<Rigidbody>();
            if (rb)
            {
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }
            var buoy = go.GetComponent<ShipBuoyancy>();
            if (buoy) buoy.enabled = false;
            var ship = go.GetComponent<ShipController>();
            if (ship) ship.remote = true;
            return p;
        }

        void Awake() => rb = GetComponent<Rigidbody>();

        public void Push(double t, Vector3 pos, Quaternion rot)
        {
            if (samples.Count > 0 && t <= samples[samples.Count - 1].t) return;
            if (samples.Count > 0)
            {
                var last = samples[samples.Count - 1];
                float dt = (float)(t - last.t);
                if (dt > 1e-3f) Velocity = Vector3.Lerp(Velocity, (pos - last.p) / dt, 0.5f);
            }
            else
            {
                // First report: jump straight there.
                if (rb) { rb.position = pos; rb.rotation = rot; }
                transform.SetPositionAndRotation(pos, rot);
            }
            samples.Add(new Sample { t = t, p = pos, r = rot });
            if (samples.Count > 40) samples.RemoveAt(0);
        }

        void FixedUpdate()
        {
            if (samples.Count == 0) return;
            double now = NetSession.RemoteNow(source) - delay;
            Vector3 pos;
            Quaternion rot;
            int n = samples.Count;
            if (now <= samples[0].t)
            {
                pos = samples[0].p; rot = samples[0].r;
            }
            else if (now >= samples[n - 1].t)
            {
                // Ran out of reports: carry on a little way, then hold.
                float ahead = Mathf.Min((float)(now - samples[n - 1].t), 0.3f);
                pos = samples[n - 1].p + Velocity * ahead;
                rot = samples[n - 1].r;
            }
            else
            {
                int i = 1;
                while (i < n - 1 && samples[i].t < now) i++;
                var a = samples[i - 1];
                var b = samples[i];
                float f = (float)((now - a.t) / System.Math.Max(1e-4, b.t - a.t));
                pos = Vector3.LerpUnclamped(a.p, b.p, f);
                rot = Quaternion.Slerp(a.r, b.r, f);
                // Drop what's no longer needed.
                if (i > 2) samples.RemoveRange(0, i - 2);
            }

            if (rb && rb.isKinematic) { rb.MovePosition(pos); rb.MoveRotation(rot); }
            else transform.SetPositionAndRotation(pos, rot);
        }
    }
}
