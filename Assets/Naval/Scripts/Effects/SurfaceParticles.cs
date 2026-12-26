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
            for (int i = 0; i < n; i++)
            {
                var p = buffer[i].position;
                p.y = OceanWaves.HeightAtVisualFast(p) + offset;
                buffer[i].position = p;
                var v = buffer[i].velocity; v.y = 0f; buffer[i].velocity = v;
            }
            if (n > 0) ps.SetParticles(buffer, n);
        }
    }
}
