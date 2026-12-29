using UnityEngine;

namespace Naval
{
    /// <summary>Fire from fire shot: damage over time. Hitting a burning target again re-lights it.</summary>
    public class Burning : MonoBehaviour
    {
        public float damagePerSecond = 4f;
        public float duration = 6f;

        Health health;
        Health source;
        readonly System.Collections.Generic.List<ParticleSystem> fires = new();
        ShipBuilder builder;
        const int MaxFires = 4;
        AudioSource crackle;
        float endTime;

        /// <summary>True while fire (or another damage over time) is dealing its tick: perks that answer
        /// a blow (dodge, ward, thorns, crits) ignore it.</summary>
        public static bool Ticking;
        float pending, nextTick;
        static bool fromNetwork;

        /// <summary>A ship caught fire on another machine.</summary>
        public static void IgniteFromNetwork(Health target, Health source)
        {
            fromNetwork = true;
            try { Ignite(target, source); } finally { fromNetwork = false; }
        }

        public static void Ignite(Health target, Health source)
        {
            if (target == null || target.IsDead) return;
            // Dived, leaping or making an entrance: the hit was blocked, so is its fire.
            if (!fromNetwork && (ShipAbility.Protected(target) || DramaticEntry.Protects(target))) return;   // the sender already checked
            // Every machine shows the fire; only the host's copy burns the hull.
            if (Net.Online && !fromNetwork) NetSession.SendIgnite(target, source);
            var b = target.GetComponent<Burning>();
            if (b == null) b = target.gameObject.AddComponent<Burning>();
            else b.AddFire();   // hit again while burning: the fire spreads to another spot
            b.source = source;
            b.endTime = Time.time + b.duration;
        }

        /// <summary>A new fire at a random spot on deck, anywhere from bow to stern.</summary>
        void AddFire()
        {
            if (fires.Count >= MaxFires) return;
            if (builder == null) builder = GetComponent<ShipBuilder>();
            // Somewhere on the open deck between the castles, sitting on the planks.
            float zn = Random.Range(-0.5f, 0.45f);
            float beam = builder ? builder.beam : 6f;
            float y = builder ? builder.DeckY(zn) - 0.15f : 1.5f;
            float z = builder ? builder.ZOf(zn) : zn * 10f;
            var at = new Vector3(Random.Range(-0.28f, 0.28f) * beam, y, z);
            var f = FX.CreateFire(transform, at, Random.Range(0.8f, 1.15f));
            if (f) fires.Add(f);
        }

        void Start()
        {
            health = GetComponent<Health>();
            builder = GetComponent<ShipBuilder>();
            // Two fires to start (three on a big ship), spread out over the deck rather than one bonfire.
            int start = builder && builder.length > 40f ? 3 : 2;
            for (int i = 0; i < start; i++) AddFire();
            if (endTime <= 0f) endTime = Time.time + duration;
            var clip = Sfx.LoopClip(Sfx.Loop.Fire);
            if (clip)
            {
                crackle = gameObject.AddComponent<AudioSource>();
                crackle.clip = clip;
                crackle.loop = true;
                crackle.spatialBlend = 1f;
                crackle.rolloffMode = AudioRolloffMode.Linear;
                crackle.minDistance = 10f;
                crackle.maxDistance = 160f;
                crackle.dopplerLevel = 0f;
                crackle.volume = 0.6f;
                crackle.time = Random.value * clip.length * 0.8f;
                crackle.Play();
            }
        }

        void Update()
        {
            if (health == null || health.IsDead || Time.time > endTime)
            {
                Destroy(this);
                return;
            }
            if (!Net.IsAuthority) return;
            // Burn in half-second ticks rather than a sliver every frame.
            pending += damagePerSecond * Time.deltaTime;
            if (Time.time < nextTick) return;
            nextTick = Time.time + 0.5f;
            float amount = pending; pending = 0f;
            Ticking = true;
            try { health.TakeDamage(amount, transform.position, source, "fire"); } finally { Ticking = false; }
        }

        void OnDestroy()
        {
            if (crackle) Destroy(crackle);
            foreach (var fire in fires)
            {
                if (!fire) continue;
                fire.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(fire.gameObject, 1.5f);
            }
        }
    }
}
