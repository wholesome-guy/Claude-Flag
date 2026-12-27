using UnityEngine;

namespace Naval
{
    /// <summary>A boss that plays its big moves (spouts, breaches, tentacle strikes) on every machine.</summary>
    public interface IBossEvents
    {
        void OnBossEvent(byte kind, Health target, Vector3 pos);
    }

    /// <summary>Helpers shared by the sea-monster bosses (the giant whale and the kraken).</summary>
    public static class BossEvents
    {
        /// <summary>Host: play a boss move here and on every crewmate's machine.</summary>
        public static void Send(IBossEvents boss, Health self, byte kind, Health target, Vector3 pos)
        {
            if (!Net.IsAuthority) return;
            boss.OnBossEvent(kind, target, pos);
            if (Net.Online) NetSession.HostBossEvent(self, kind, target, pos);
        }

        /// <summary>A part made from a primitive, without its collider.</summary>
        public static Transform Part(Transform parent, PrimitiveType type, Material mat, Vector3 pos, Vector3 scale, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go.transform;
        }

        public static Transform Ball(Transform parent, Material mat, Vector3 pos, Vector3 scale, Vector3 euler = default)
            => Part(parent, PrimitiveType.Sphere, mat, pos, scale, euler);

        public static Transform Empty(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        /// <summary>Each machine shoves its own ship away from a point (its ship is simulated there).</summary>
        public static void ShoveLocal(Vector3 from, float range, float speed, float up = 3f)
        {
            var me = Captain.Local;
            if (me == null || me.IsSunk) return;
            float d = Ballistics.HullDistance(me, from);
            if (d > range) return;
            var rb = me.GetComponent<Rigidbody>();
            if (rb == null) return;
            float k = 1f - 0.5f * Mathf.Clamp01(d / range);
            Vector3 away = Ballistics.FlatVec(me.transform.position - from);   // FlatVec: Flat never returns zero
            if (away.sqrMagnitude < 0.01f) away = me.transform.right;
            rb.AddForce(away.normalized * speed * k + Vector3.up * up, ForceMode.VelocityChange);
        }

        /// <summary>Host: hurt every pirate whose hull is within range of a point, more the closer.
        /// <paramref name="telegraphed"/>: a big hit the player was warned of (capped at 60% of hull, not 35%).</summary>
        public static void HurtNear(Vector3 at, float range, float damage, Health source, float minShare = 0.35f, bool telegraphed = false)
        {
            if (!Net.IsAuthority) return;
            Health.TelegraphedHit = telegraphed;
            try { HurtNearInner(at, range, damage, source, minShare); } finally { Health.TelegraphedHit = false; }
        }

        static void HurtNearInner(Vector3 at, float range, float damage, Health source, float minShare)
        {
            foreach (var c in Captain.All)
            {
                if (c == null || c.IsSunk || c.Escaped) continue;
                float d = Ballistics.HullDistance(c, at);
                if (d > range) continue;
                c.Health.TakeDamage(damage * Mathf.Lerp(minShare, 1f, 1f - d / range), c.transform.position + Vector3.up * 2f, source);
            }
            // Monsters (team 2) don't spare the navies either (playtest 10).
            if (source == null || source.team != 2) return;
            navyScratch.Clear();
            foreach (var h in Health.All) if (h != null && !h.IsDead && h.team == 1) navyScratch.Add(h);
            foreach (var h in navyScratch)
            {
                float d = Ballistics.HullDistance(h, at);
                if (d > range) continue;
                h.TakeDamage(damage * Mathf.Lerp(minShare, 1f, 1f - d / range), h.transform.position + Vector3.up * 2f, source);
            }
        }

        static readonly System.Collections.Generic.List<Health> navyScratch = new();

        /// <summary>The living navy ship (team 1) nearest a point, within range (null if none).</summary>
        public static Health NearestNavy(Vector3 from, float range)
        {
            Health best = null;
            float bd = range;
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead || h.team != 1) continue;
                float d = Ballistics.FlatDistance(h.transform.position, from);
                if (d < bd) { bd = d; best = h; }
            }
            return best;
        }

        /// <summary>The living pirate nearest a point, within range (null if none).</summary>
        public static Captain NearestPirate(Vector3 from, float range)
        {
            Captain best = null;
            float bd = range;
            foreach (var c in Captain.All)
            {
                if (c == null || c.IsSunk || c.Escaped) continue;
                float d = Ballistics.FlatDistance(c.transform.position, from);
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }
    }
}
