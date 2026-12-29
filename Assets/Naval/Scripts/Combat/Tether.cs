using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Harpoon Gun: a rope from the harpooner's bow to where the harpoon struck. For <see cref="Life"/> seconds the
    /// struck ship is reeled in towards the harpooner. Every machine draws the rope; only the host pulls, since it
    /// runs the enemy ships. Snaps if either ship sinks or they drift too far apart.
    /// </summary>
    public class Tether : MonoBehaviour
    {
        public const float Life = 5f, Snap = 280f, Slack = 28f, Pull = 9f;

        Health from, to;
        Vector3 localHit;
        float born;
        LineRenderer rope;
        Rigidbody body;
        static readonly List<Tether> all = new();

        public static void Attach(Health from, Health to, Vector3 hitPoint)
        {
            if (from == null || to == null || from == to) return;
            // One rope per pair: a second harpoon just restarts the reel.
            foreach (var t in all)
                if (t && t.from == from && t.to == to) { t.born = Time.time; t.localHit = to.transform.InverseTransformPoint(hitPoint); return; }
            var go = new GameObject("Harpoon Rope");
            var r = go.AddComponent<Tether>();
            r.from = from; r.to = to; r.born = Time.time;
            r.localHit = to.transform.InverseTransformPoint(hitPoint);
            r.body = to.GetComponent<Rigidbody>();
            r.rope = go.AddComponent<LineRenderer>();
            r.rope.sharedMaterial = FX.TrailMaterial;
            r.rope.widthMultiplier = 0.18f;
            var c = new Color(0.42f, 0.3f, 0.17f);
            r.rope.startColor = r.rope.endColor = c;
            r.rope.positionCount = 12;
            r.rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            all.Add(r);
            Sfx.Play(Sfx.Kind.Wood, hitPoint, 0.8f);
        }

        void OnDestroy() => all.Remove(this);

        Vector3 Bow()
        {
            var b = from.GetComponent<ShipBuilder>();
            float half = b ? b.length * 0.5f : 10f;
            return from.transform.position + from.transform.forward * half + Vector3.up * 2.5f;
        }

        void LateUpdate()
        {
            if (from == null || to == null || from.IsDead || to.IsDead || Time.time - born > Life) { Destroy(gameObject); return; }
            Vector3 a = Bow(), b = to.transform.TransformPoint(localHit);
            float d = Vector3.Distance(a, b);
            if (d > Snap) { Destroy(gameObject); return; }
            // A rope that sags when slack and goes taut while it pulls.
            float sag = Mathf.Lerp(6f, 0.4f, Mathf.InverseLerp(Slack * 0.6f, Slack * 2f, d));
            for (int i = 0; i < rope.positionCount; i++)
            {
                float t = i / (rope.positionCount - 1f);
                rope.SetPosition(i, Vector3.Lerp(a, b, t) + Vector3.down * sag * 4f * t * (1f - t));
            }
        }

        void FixedUpdate()
        {
            if (!Net.IsAuthority || body == null || body.isKinematic || from == null || to == null) return;
            // Held on the line: its sails barely drive it, so the reel wins.
            if (to.TryGetComponent(out ShipController sc)) sc.Slow(0.25f, 0.2f);
            Vector3 dir = Ballistics.FlatVec(from.transform.position - to.transform.position);
            float d = dir.magnitude;
            if (d < Slack) return;
            // Pulls harder the further it's dragged, the same for any size of ship (an acceleration, not a force),
            // and brakes anything still running away from the line.
            Vector3 n = dir / d;
            float away = Mathf.Max(0f, -Vector3.Dot(body.linearVelocity, n));
            body.AddForce(n * (Pull * Mathf.Clamp01((d - Slack) / 40f + 0.5f) + away * 2.5f), ForceMode.Acceleration);
        }
    }
}
