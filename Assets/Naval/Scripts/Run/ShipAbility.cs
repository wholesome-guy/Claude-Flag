using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>
    /// The ability cards (Kite Rig, Diving Bell): once a voyage, press E. (F stays the swivel gun.)
    /// a quick tap uses the ability. Each machine runs its own ship's ability with real physics, and
    /// the height travels with the ship's position, so the host can tell a ship is under water (and
    /// can't be hit) without any new message.
    /// </summary>
    public class ShipAbility : MonoBehaviour
    {
        const float FlyHeight = 20f, FlyTime = 4f, DiveDepth = 26f, DiveTime = 5f;

        enum State { Ready, Flying, Falling, Diving, Rising }

        Captain captain;
        Rigidbody rb;
        ShipBuoyancy buoy;
        State state;
        float started;

        /// <summary>Ships under the sea (diving) can't be hurt; neither can a ship high in the air.</summary>
        public static bool Protected(Health h)
        {
            if (h == null) return false;
            // Measured from the sea under it, not from zero: a hull in a deep storm or rogue-wave trough
            // isn't diving, and shouldn't turn immune.
            float y = h.transform.position.y - OceanWaves.HeightAt(h.transform.position);
            return y < -5f || (y > 12f && h.GetComponent<ShipAbility>() != null);
        }

        bool Has => captain && (captain.loadout.fly || captain.loadout.dive);
        bool Busy => state != State.Ready;
        public string Name => captain == null ? "" : captain.loadout.fly ? "LEAP" : "DIVE";

        void Awake()
        {
            captain = GetComponent<Captain>();
            rb = GetComponent<Rigidbody>();
            buoy = GetComponent<ShipBuoyancy>();
        }

        void Update()
        {
            if (captain == null || !captain.IsLocal) return;
            var rd = RunDirector.Instance;
            if (!Has || captain.IsSunk || DramaticEntry.Active) return;

            var kb = Keyboard.current;
            if (kb == null || GameUI.Blocking) return;
            if (kb.eKey.wasPressedThisFrame) Use();
        }

        void Use()
        {
            if (Busy) return;
            if (rd == null || rd.Phase == RunPhase.Haven) return;
            started = Time.time;
            if (buoy) buoy.enabled = false;
            // One use, then the card is spent: it can turn up again as an upgrade card.
            bool fly = captain.loadout.fly;
            if (fly) captain.loadout.fly = false; else captain.loadout.dive = false;
            RunLog.PostLocal((fly ? "Kite Rig" : "Diving Bell") + " used up: pick the card again to use it again", new Color(0.8f, 0.8f, 0.7f));
            if (fly)
            {
                state = State.Flying;
                Sfx.Play(Sfx.Kind.FlyLaunch, transform.position, 1f);
                FX.Splash(transform.position, 2.5f);
                RunLog.PostLocal("Up she goes!", new Color(0.55f, 0.85f, 1f));
            }
            else
            {
                state = State.Diving;
                Sfx.Play(Sfx.Kind.DiveSubmerge, transform.position, 1f);
                FX.Splash(transform.position, 2f);
                RunLog.PostLocal("Dive! Dive!", new Color(0.55f, 0.85f, 1f));
            }
        }

        RunDirector rd => RunDirector.Instance;

        void FixedUpdate()
        {
            if (rb == null || state == State.Ready) return;
            // Sunk mid-leap: no landing from a wreck, but buoyancy back on so the hull sinks like any other.
            if (captain.IsSunk) { state = State.Ready; if (buoy) buoy.enabled = true; return; }
            float t = Time.time - started;
            float sea = OceanWaves.HeightAt(rb.position);
            float y = rb.position.y;
            Vector3 v = rb.linearVelocity;
            switch (state)
            {
                case State.Flying:
                    // Climb, hang, then let go.
                    float lift = sea + FlyHeight * Mathf.Clamp01(t / 0.9f);
                    v.y = Mathf.Clamp((lift - y) * 4f, -6f, 30f);
                    rb.linearVelocity = v;
                    rb.angularVelocity *= 0.9f;
                    if (Time.frameCount % 6 == 0) FX.SplashSilent(new Vector3(rb.position.x, sea, rb.position.z) + Random.insideUnitSphere * 6f, 0.8f);
                    if (t > FlyTime) state = State.Falling;
                    break;
                case State.Falling:
                    if (y < sea + 1.5f || t > FlyTime + 5f) Land(v.y);
                    break;
                case State.Diving:
                    float depth = sea - DiveDepth * Mathf.Clamp01(t / 1.2f);
                    v.y = Mathf.Clamp((depth - y) * 3f, -25f, 10f);
                    rb.linearVelocity = v;
                    rb.angularVelocity *= 0.9f;
                    if (Time.frameCount % 5 == 0) FX.SplashSilent(new Vector3(rb.position.x, sea, rb.position.z) + Random.insideUnitSphere * 8f, 0.6f);
                    if (t > DiveTime) { state = State.Rising; if (buoy) buoy.enabled = true; }
                    break;
                case State.Rising:
                    // Its own buoyancy brings it up; help it a little so it breaks the surface with a burst.
                    if (y < sea - 4f && v.y < 14f) rb.AddForce(Vector3.up * 30f, ForceMode.Acceleration);
                    if (y > sea - 1f || t > DiveTime + 6f)
                    {
                        var at = new Vector3(rb.position.x, sea, rb.position.z);
                        FX.Splash(at, 2.5f);
                        FX.Splash(at + transform.forward * 9f, 1.8f);
                        Sfx.Play(Sfx.Kind.HeavySplash, at, 0.7f);
                        state = State.Ready;
                    }
                    break;
            }
        }

        const float LandReach = 32f;

        void Land(float vy)
        {
            state = State.Ready;
            if (buoy) buoy.enabled = true;
            var at = new Vector3(rb.position.x, OceanWaves.HeightAt(rb.position), rb.position.z);
            FX.Splash(at, 3.5f);
            FX.Splash(at + transform.forward * 10f, 2.5f);
            FX.Splash(at - transform.forward * 10f, 2.5f);
            Sfx.Play(Sfx.Kind.HeavySplash, at, 1f);
            Sfx.Play(Sfx.Kind.DeepImpact, at, 0.7f);
            ShipCamera.Shake(at, 0.5f);
            // The crash throws a ring of water: every ship close by is battered and shoved away.
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead || h == captain.Health || h.team == captain.Health.team) continue;
                Vector3 d = h.transform.position - at; d.y = 0f;
                if (d.magnitude > 120f) continue;
                // Measured to their hull, and fading to nothing at the edge of the ring of water
                // (it used to hit for 80 or more anything within 55 m of our centre).
                float dist = Ballistics.HullDistance(h, at);
                if (dist > LandReach) continue;
                float k = 1f - dist / LandReach;
                h.TakeDamage(300f * k, h.transform.position, captain.Health);
                var orb = h.GetComponent<Rigidbody>();
                Vector3 dv = (d.sqrMagnitude > 0.01f ? d.normalized : transform.right) * (10f + 14f * k) + Vector3.up * 2f;
                if (orb && !orb.isKinematic && Net.IsAuthority) orb.AddForce(dv, ForceMode.VelocityChange);
                else if (Net.Online && !Net.IsAuthority) NetSession.ClientShove(h, dv);   // the host owns enemy ships
            }
        }

        void OnGUI()
        {
            if (captain == null || !captain.IsLocal || !Has) return;
            var rdd = rd;
            if (rdd == null || rdd.Phase == RunPhase.Haven) return;
            float s = UIKit.Scale;
            if (state != State.Ready) return;
            UIKit.Pill(Screen.width * 0.5f - 46f * s, Screen.height - 34f * s, "E  ABILITY", new Color(0.12f, 0.2f, 0.28f, 0.85f), UIKit.Cream, 12);
        }
    }
}
