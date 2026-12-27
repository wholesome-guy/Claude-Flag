using UnityEngine;

namespace Naval
{
    /// <summary>Keeps a particle system's particles sitting on the moving sea (foam, floating wreckage).</summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class SurfaceParticles : MonoBehaviour
    {
        public float offset = 0.12f;
        ParticleSystem ps;
        ParticleSystem.Particle[] buffer;

        void Awake() => ps = GetComponent<ParticleSystem>();

        void LateUpdate()
        {
            int max = ps.main.maxParticles;
            if (buffer == null || buffer.Length < max) buffer = new ParticleSystem.Particle[max];
            int n = ps.GetParticles(buffer);
            if (n == 0) return;
            // Foam patches and wreckage spread a few metres from where they were made: one fade set will do.
            OceanWaves.RideParticles(buffer, n, offset, buffer[0].position);
            ps.SetParticles(buffer, n);
        }
    }
}
