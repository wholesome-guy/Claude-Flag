using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Smoke Pots: a thick cloud on the water for <see cref="Life"/> seconds. Enemy ships won't fire through it, or out
    /// of it, at anyone on the other side (see <see cref="Blocks"/>). Every machine keeps its own copy from the barrel
    /// shot, so the host's enemy AI and every player's view agree well enough.
    /// </summary>
    public class SmokeCloud : MonoBehaviour
    {
        public const float Radius = 26f, Life = 14f;

        static readonly List<SmokeCloud> all = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all.Clear();

        int team;
        float born, nextPuff;

        public static void Spawn(Vector3 at, int team)
        {
            var go = new GameObject("Smoke Cloud");
            go.transform.position = new Vector3(at.x, OceanWaves.SeaLevel, at.z);
            var c = go.AddComponent<SmokeCloud>();
            c.team = team;
            c.born = Time.time;
            all.Add(c);
            Sfx.Play(Sfx.Kind.Mortar, at, 0.3f);
        }

        void OnDestroy() => all.Remove(this);

        void Update()
        {
            float age = Time.time - born;
            if (age > Life) { Destroy(gameObject); return; }
            if (Time.time < nextPuff || age > Life - 3f) return;   // the last puffs fade out on their own
            nextPuff = Time.time + 0.8f;
            // Builds up over the first second, then holds.
            float r = Radius * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(age));
            // Two layers: one on the water, one higher, so it stands as a wall rather than lying as fog.
            FX.SmokePuff(transform.position + Vector3.up * 5f, r);
            FX.SmokePuff(transform.position + Vector3.up * (12f + r * 0.3f), r * 0.85f);
        }

        /// <summary>Is there smoke of another team between <paramref name="shooter"/> and <paramref name="target"/>?
        /// A ship of <paramref name="shooterTeam"/> can't see through it to aim.</summary>
        public static bool Blocks(Vector3 shooter, Vector3 target, int shooterTeam)
        {
            if (all.Count == 0) return false;
            Vector2 a = new(shooter.x, shooter.z), b = new(target.x, target.z), ab = b - a;
            float len2 = Mathf.Max(ab.sqrMagnitude, 0.01f);
            foreach (var c in all)
            {
                if (c == null || c.team == shooterTeam) continue;
                if (Time.time - c.born > Life - 1.5f) continue;   // thinning out: no longer hides anything
                Vector2 p = new(c.transform.position.x, c.transform.position.z);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                if ((a + ab * t - p).sqrMagnitude < Radius * Radius) return true;
            }
            return false;
        }
    }
}
