using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A rare way to start a run (15% of voyages): the crew's ships drop out of the sky from 500 m, or
    /// come up from 500 m under the sea. It is all real physics, as in the bug that inspired it: the ship
    /// falls under gravity with the helm still live, plunges deep into the sea and bobs back up on its own
    /// buoyancy, masts first; or it is released far below and floats up, sails breaking the surface before
    /// the hull. The only help is that the ship can't be hurt until it has settled on the surface.
    /// Each player's machine runs it for their own ship.
    /// </summary>
    public class DramaticEntry : MonoBehaviour
    {
        public const float Height = 500f;
        const float MaxTime = 60f, DeepAssistBelow = 35f, DeepRiseSpeed = 52f;

        bool fromSky;
        float started, surfacedAt = -1f, nextFx;
        bool wasBelow;
        Rigidbody rb;

        /// <summary>True while the local ship is still making its entrance.</summary>
        public static bool Active { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active = false; remoteGuardUntil = 0f; }

        // Host: crewmates' ships make their entrance on their own machines, so the host has no component for
        // them. Until then their hulls are safe while they are still far above or below the sea.
        static float remoteGuardUntil;
        public static void GuardRemoteCrew() => remoteGuardUntil = Time.time + MaxTime;

        /// <summary>Is this ship mid-entrance (and so can't be hurt)?</summary>
        public static bool Protects(Health h)
        {
            if (h == null) return false;
            if (h.TryGetComponent(out DramaticEntry e) && e.enabled) return true;
            if (Time.time >= remoteGuardUntil || h.team != 0) return false;
            if (!h.TryGetComponent(out Captain c) || c.IsLocal) return false;
            float y = h.transform.position.y;
            return Mathf.Abs(y - OceanWaves.HeightAt(h.transform.position)) > 6f;
        }

        public static void Begin(Captain c, bool sky)
        {
            var e = c.GetComponent<DramaticEntry>();
            if (e == null) e = c.gameObject.AddComponent<DramaticEntry>();
            e.Init(sky);
        }

        void Init(bool sky)
        {
            fromSky = sky;
            started = Time.time;
            surfacedAt = -1f;
            rb = GetComponent<Rigidbody>();
            Vector3 flat = new Vector3(transform.position.x, 0f, transform.position.z);
            float sea = OceanWaves.HeightAt(flat);
            var p = new Vector3(flat.x, sea + (sky ? Height : -Height), flat.z);
            var rot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            transform.SetPositionAndRotation(p, rot);
            if (rb)
            {
                rb.isKinematic = false;
                rb.position = p;
                rb.rotation = rot;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            var ship = GetComponent<ShipController>();
            if (ship) ship.controlsEnabled = true;   // the helm stays live the whole way
            wasBelow = !sky;
            Active = true;
            enabled = true;
            RunLog.PostLocal(sky ? "Look out below!" : "Up from the deep!", new Color(0.55f, 0.85f, 1f));
        }

        void FixedUpdate()
        {
            // From deep down the natural rise (about 11 m/s) would take most of a minute: help it up to
            // ~52 m/s while it's far below (about 15 s from 500 m), and let its own buoyancy do the last 35 m and the breach.
            if (rb == null || fromSky) return;
            float sea = OceanWaves.HeightAt(rb.position);
            float vy = rb.linearVelocity.y;
            if (rb.position.y < sea - DeepAssistBelow && vy < DeepRiseSpeed)
                rb.AddForce(Vector3.up * (DeepRiseSpeed - vy) * 3f, ForceMode.Acceleration);
        }

        void Update()
        {
            float sea = OceanWaves.HeightAt(transform.position);
            float y = transform.position.y;
            bool below = y < sea - 1f;
            float vy = rb ? rb.linearVelocity.y : 0f;

            // Crossing the surface: a crash on the way in, a burst of foam on the way out.
            if (below != wasBelow)
            {
                Vector3 at = new Vector3(transform.position.x, sea, transform.position.z);
                float hard = Mathf.Clamp(Mathf.Abs(vy) / 20f, 0.8f, 3.5f);
                FX.Splash(at, hard);
                FX.Splash(at + transform.forward * 8f, hard * 0.7f);
                FX.Splash(at - transform.forward * 8f, hard * 0.7f);
                // A whole ship falling hundreds of metres into the sea: a deep, heavy crash, not a pebble's plop.
                if (below && Mathf.Abs(vy) > 25f) { Sfx.Play(Sfx.Kind.HeavySplash, at, 1f); Sfx.Play(Sfx.Kind.DeepImpact, at, 0.9f); ShipCamera.Shake(at, 0.6f); }
                if (!below && surfacedAt < 0f && !fromSky) surfacedAt = Time.time;
                if (!below && fromSky && wasBelow && surfacedAt < 0f) surfacedAt = Time.time;   // bobbed back up after the plunge
                wasBelow = below;
            }

            if (Time.time >= nextFx)
            {
                nextFx = Time.time + 0.2f;
                // Bubbles boiling up over the ship while it's under; spray torn off it while it falls.
                if (below)
                    FX.SplashSilent(new Vector3(transform.position.x + Random.Range(-8f, 8f), sea, transform.position.z + Random.Range(-8f, 8f)),
                        Mathf.Lerp(1.6f, 0.4f, Mathf.Clamp01((sea - y) / Height)));
                else if (y > sea + 30f)
                    FX.SplashSilent(transform.position + Random.insideUnitSphere * 7f, 0.5f);
            }

            // Done once it has been back on the surface a few seconds (or it has taken far too long).
            bool settled = surfacedAt > 0f && Time.time - surfacedAt > 4f && Mathf.Abs(y - sea) < 6f;
            if (settled || Time.time - started > MaxTime) Finish();
        }

        void Finish()
        {
            Active = false;
            enabled = false;
        }

        // Restarted or quit mid-entrance: never leave the flag set (it blocks the ability card for good).
        void OnDisable() => Active = false;
    }
}
