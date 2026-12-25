using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A rare way to start a run (15% of voyages): the crew's ships drop out of the sky from 500 m, or
    /// burst up from 500 m under the sea. Scripted, not physics, so nobody bounces off the sea or gets
    /// stuck down there: the ship is carried along a curve and handed back to the physics at the
    /// surface with a big splash. Each player's machine runs it for their own ship.
    /// </summary>
    public class DramaticEntry : MonoBehaviour
    {
        public const float Height = 500f;
        const float FallTime = 5.5f, RiseTime = 5f;

        bool fromSky;
        float t;
        Vector3 flat;
        Quaternion endRot;
        Rigidbody rb;
        ShipController ship;
        float nextFx;

        /// <summary>True while any ship is still making its entrance.</summary>
        public static bool Active { get; private set; }

        public static void Begin(Captain c, bool sky)
        {
            var e = c.GetComponent<DramaticEntry>();
            if (e == null) e = c.gameObject.AddComponent<DramaticEntry>();
            e.Init(sky);
        }

        void Init(bool sky)
        {
            fromSky = sky;
            t = 0f;
            rb = GetComponent<Rigidbody>();
            ship = GetComponent<ShipController>();
            flat = new Vector3(transform.position.x, 0f, transform.position.z);
            endRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            if (rb) { rb.isKinematic = true; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            if (ship) ship.controlsEnabled = false;
            Active = true;
            enabled = true;
            Place(0f);
            RunLog.PostLocal(sky ? "Look out below!" : "Up from the deep!", new Color(0.55f, 0.85f, 1f));
        }

        void Update()
        {
            t += Time.deltaTime;
            float dur = fromSky ? FallTime : RiseTime;
            float k = Mathf.Clamp01(t / dur);
            Place(k);

            if (Time.time >= nextFx)
            {
                nextFx = Time.time + (fromSky ? 0.25f : 0.18f);
                float sea = OceanWaves.HeightAt(flat);
                // Wind-torn cloud on the way down; a column of bubbles boiling on the surface on the way up.
                if (fromSky) FX.SplashSilent(transform.position + Random.insideUnitSphere * 6f, 0.6f);
                else FX.SplashSilent(new Vector3(flat.x + Random.Range(-8f, 8f), sea, flat.z + Random.Range(-8f, 8f)), Mathf.Lerp(0.5f, 1.6f, k));
            }

            if (k >= 1f) Finish();
        }

        /// <summary>Along the curve: a fall that speeds up like gravity, or a rise that slows as it surfaces.</summary>
        void Place(float k)
        {
            float sea = OceanWaves.HeightAt(flat);
            float y = fromSky ? Mathf.Lerp(sea + Height, sea, k * k) : Mathf.Lerp(sea - Height, sea + 4f, 1f - (1f - k) * (1f - k));
            // A slow tumble that rights itself before the surface.
            float wob = (1f - k) * (1f - k);
            var rot = endRot * Quaternion.Euler(Mathf.Sin(t * 1.7f) * 18f * wob, 0f, Mathf.Sin(t * 1.1f) * 25f * wob);
            var p = new Vector3(flat.x, y, flat.z);
            if (rb) { rb.MovePosition(p); rb.MoveRotation(rot); }
            transform.SetPositionAndRotation(p, rot);
        }

        void Finish()
        {
            Vector3 p = new Vector3(flat.x, OceanWaves.HeightAt(flat), flat.z);
            FX.Splash(p, 3.2f);
            FX.Splash(p + transform.forward * 8f, 2.2f);
            FX.Splash(p - transform.forward * 8f, 2.2f);
            if (rb)
            {
                rb.isKinematic = false;
                rb.linearVelocity = fromSky ? Vector3.down * 4f : Vector3.up * 3f;
            }
            if (ship) ship.controlsEnabled = true;
            Active = false;
            enabled = false;
        }
    }
}
