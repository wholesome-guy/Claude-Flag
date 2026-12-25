using UnityEngine;

namespace Naval
{
    /// <summary>A pulsing red ring on the water where an enemy mortar shell will land, until it lands.</summary>
    public class ImpactMarker : MonoBehaviour
    {
        LineRenderer lr;
        Vector3 center;
        float radius, until, born;

        public static void Show(Vector3 point, float radius, float seconds)
        {
            var go = new GameObject("Incoming Shell");
            var m = go.AddComponent<ImpactMarker>();
            m.center = point; m.radius = radius; m.born = Time.time; m.until = Time.time + Mathf.Clamp(seconds, 0.5f, 15f);
            m.lr = go.AddComponent<LineRenderer>();
            m.lr.sharedMaterial = FX.LineMaterial;
            m.lr.loop = true;
            m.lr.positionCount = 32;
            m.lr.widthMultiplier = 0.9f;
            m.lr.numCapVertices = 2;
            m.lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m.lr.receiveShadows = false;
            m.Draw();
        }

        void Update()
        {
            if (Time.time >= until) { Destroy(gameObject); return; }
            Draw();
        }

        void Draw()
        {
            // Shrinks onto the impact as the shell falls, and pulses faster near the end.
            float k = Mathf.InverseLerp(born, until, Time.time);
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * Mathf.Lerp(6f, 22f, k));
            var c = new Color(1f, 0.25f, 0.15f, Mathf.Lerp(0.5f, 1f, k) * pulse);
            lr.startColor = lr.endColor = c;
            float r = radius * Mathf.Lerp(1.6f, 1f, k);
            for (int i = 0; i < lr.positionCount; i++)
            {
                float a = i / (float)lr.positionCount * Mathf.PI * 2f;
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                p.y = OceanWaves.HeightAt(p) + 0.4f;
                lr.SetPosition(i, p);
            }
        }
    }
}
