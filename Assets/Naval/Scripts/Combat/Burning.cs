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
        ParticleSystem fire;
        AudioSource crackle;
        float endTime;

        public static void Ignite(Health target, Health source)
        {
            if (target == null || target.IsDead) return;
            var b = target.GetComponent<Burning>();
            if (b == null) b = target.gameObject.AddComponent<Burning>();
            b.source = source;
            b.endTime = Time.time + b.duration;
        }

        void Start()
        {
            health = GetComponent<Health>();
            var builder = GetComponent<ShipBuilder>();
            float y = builder ? builder.freeboard + 0.5f : 2f;
            fire = FX.CreateFire(transform, new Vector3(Random.Range(-1.5f, 1.5f), y, Random.Range(-4f, 4f)));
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
            health.TakeDamage(damagePerSecond * Time.deltaTime, transform.position, source);
        }

        void OnDestroy()
        {
            if (crackle) Destroy(crackle);
            if (fire)
            {
                fire.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(fire.gameObject, 1.5f);
            }
        }
    }
}
