using UnityEngine;
using UnityEngine.Rendering;

namespace Naval
{
    /// <summary>
    /// The water a hull throws about: spray peeling off both sides of the bow, a burst when the bow
    /// plunges into a wave, a mist over the bow at speed, and a lacy foam wake that spreads in a V
    /// and rides the waves. Reads its own speed from how the ship moves, so it works the same on a
    /// player's ship, an enemy, or a ship mirrored from the host. Far ships switch it off.
    /// For the local captain it also plays the hiss of water along the hull.
    /// </summary>
    public class ShipWake : MonoBehaviour
    {
        const float FarDistance = 420f;

        ShipBuilder builder;
        Captain captain;
        ParticleSystem foamStern, foamBow, sprayPort, sprayStarboard, mist;
        AudioSource wash;
        float washLevel;
        ParticleSystem.Particle[] buffer;
        Vector3 lastPos;
        float speed, lastGap, nextPlunge;
        bool near = true;
        float rideAt;

        void Start()
        {
            builder = GetComponent<ShipBuilder>();
            captain = GetComponent<Captain>();
            rideAt = Random.value * 0.05f;   // ships take turns, not all on the same frame
            foamStern = Foam("Wake Foam", 360, new Vector2(6f, 9.5f), 1.6f, 3.2f, 28f);
            foamBow = Foam("Bow Foam", 200, new Vector2(2.5f, 4.5f), 2f, 4f, 62f);
            sprayPort = Spray("Bow Spray Port", 1f);
            sprayStarboard = Spray("Bow Spray Starboard", -1f);
            mist = Mist();
            buffer = new ParticleSystem.Particle[400];
            lastPos = transform.position;
            Fit();
        }

        float Length => builder ? builder.length : 30f;
        float Beam => builder ? builder.beam : 8f;

        /// <summary>Hulls grow during a run; keep every emitter at the right spot.</summary>
        void Fit()
        {
            float L = Length, B = Beam;
            foamStern.transform.localPosition = new Vector3(0f, 0f, -L * 0.46f);
            foamBow.transform.localPosition = new Vector3(0f, 0f, L * 0.38f);
            sprayPort.transform.localPosition = new Vector3(B * 0.22f, 0.2f, L * 0.44f);
            sprayStarboard.transform.localPosition = new Vector3(-B * 0.22f, 0.2f, L * 0.44f);
            mist.transform.localPosition = new Vector3(0f, 1.2f, L * 0.47f);
            var sh = foamStern.shape; sh.radius = B * 0.32f;
            var main = foamStern.main; main.startSize = new ParticleSystem.MinMaxCurve(B * 0.45f, B * 0.8f);
            var bm = foamBow.main; bm.startSize = new ParticleSystem.MinMaxCurve(B * 0.25f, B * 0.45f);
        }

        void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 p = transform.position;
            Vector3 fwd = Ballistics.Flat(transform.forward).normalized;
            float s = Vector3.Dot(Ballistics.FlatVec(p - lastPos), fwd) / dt;
            lastPos = p;
            if (Mathf.Abs(s) < 80f) speed = Mathf.Lerp(speed, s, 1f - Mathf.Exp(-dt * 4f));
            if (Time.frameCount % 30 == 0) Fit();

            near = (OceanWaves.ViewPoint - p).sqrMagnitude < FarDistance * FarDistance;
            float v = near ? Mathf.Max(0f, speed) : 0f;
            float beamK = Beam / 8f;

            Rate(foamStern, v > 0.8f ? (1.2f + v * 1.6f) * beamK : 0f);
            Rate(foamBow, v > 2f ? v * 0.9f * beamK : 0f);
            float spray = Mathf.Max(0f, v - 2.5f) * 7f * beamK;
            Rate(sprayPort, spray);
            Rate(sprayStarboard, spray);
            Rate(mist, Mathf.Max(0f, v - 5f) * 1.1f);

            // The bow driving down into a wave throws a sheet of water out both sides.
            if (near && v > 2f)
            {
                Vector3 bow = transform.TransformPoint(new Vector3(0f, 0f, Length * 0.45f));
                float gap = bow.y - OceanWaves.HeightAtVisual(bow);
                float fall = (lastGap - gap) / dt;
                lastGap = gap;
                if (fall > 1.2f && gap < 0.6f && Time.time >= nextPlunge)
                {
                    nextPlunge = Time.time + 0.7f;
                    int n = Mathf.RoundToInt(Mathf.Clamp(fall * 6f + v, 8f, 40f) * beamK);
                    sprayPort.Emit(n);
                    sprayStarboard.Emit(n);
                    mist.Emit(Mathf.Clamp(n / 6, 1, 6));
                    if (captain && captain.IsLocal && fall > 2.5f) Sfx.Play(Sfx.Kind.SoftSplash, bow, Mathf.Clamp01(0.3f + fall * 0.08f));
                }
            }

            if (captain && captain.IsLocal) Wash(v);
        }

        void LateUpdate()
        {
            if (!near) return;
            // Re-seating foam on the waves was this script's whole cost (about 1 ms a frame in a 24-ship fight).
            // The sea moves a few centimetres in a 60th of a second, so close ships do it 60 times a second and
            // far ones 20, whatever the frame rate; the eye can't tell. Paused or frozen time: nothing moves.
            if (Time.time < rideAt) return;
            bool close = (OceanWaves.ViewPoint - transform.position).sqrMagnitude < 200f * 200f;
            rideAt = Time.time + (close ? 1f / 60f : 1f / 20f);
            Ride(foamStern);
            Ride(foamBow);
        }

        /// <summary>Keeps foam sitting on the moving sea instead of floating or sinking through it.</summary>
        void Ride(ParticleSystem ps)
        {
            int n = ps.GetParticles(buffer);
            if (n == 0) return;
            OceanWaves.RideParticles(buffer, n, 0.12f, transform.position);
            ps.SetParticles(buffer, n);
        }

        void Wash(float v)
        {
            if (wash == null)
            {
                var clip = Sfx.LoopClip(Sfx.Loop.Wash);
                if (clip == null) return;
                wash = gameObject.AddComponent<AudioSource>();
                wash.clip = clip;
                wash.loop = true;
                wash.spatialBlend = 0f;
                wash.volume = 0f;
                wash.time = Random.value * clip.length * 0.8f;
                wash.Play();
            }
            float target = Mathf.Clamp01((v - 1f) / 14f);
            washLevel = Mathf.MoveTowards(washLevel, target * 0.42f, Time.deltaTime * 0.5f);
            wash.volume = washLevel * AudioMix.AmbienceGain;   // ducks under a crewmate's voice
            wash.pitch = 0.9f + target * 0.25f;
        }

        static void Rate(ParticleSystem ps, float r)
        {
            var em = ps.emission;
            em.rateOverTime = r;
        }

        ParticleSystem Make(string name, out ParticleSystem.MainModule main)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        /// <summary>Lace foam laid on the sea, spreading out astern and fading.</summary>
        ParticleSystem Foam(string name, int max, Vector2 life, float speedMin, float speedMax, float spread)
        {
            var ps = Make(name, out var main);
            ps.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // emits astern
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.98f, 1f, 0.9f), new Color(0.85f, 0.93f, 0.97f, 0.75f));
            main.maxParticles = max;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = spread;
            shape.radius = 2f;
            shape.radiusThickness = 1f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.8f, 0.9f, 0.95f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.06f), new GradientAlphaKey(0.55f, 0.35f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.3f, 1.1f), new Keyframe(1f, 2.1f)));

            var rol = ps.rotationOverLifetime;
            rol.enabled = true;
            rol.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);

            // Foam slows as the water calms.
            var lv = ps.limitVelocityOverLifetime;
            lv.enabled = true;
            lv.drag = 0.6f;
            lv.multiplyDragByParticleSize = false;
            lv.multiplyDragByParticleVelocity = false;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.sharedMaterial = FX.FoamMaterial;
            r.sortingFudge = 10f;   // draw under spray and smoke
            ps.Play();
            return ps;
        }

        /// <summary>Droplets peeling off one side of the bow: thrown out, up and forward, then falling.</summary>
        ParticleSystem Spray(string name, float side)
        {
            var ps = Make(name, out var main);
            ps.transform.localRotation = Quaternion.Euler(-28f, side * 68f, 0f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.38f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.95f), new Color(0.82f, 0.92f, 0.97f, 0.8f));
            main.gravityModifier = 1.6f;
            main.maxParticles = 320;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 20f;
            shape.radius = 0.6f;

            var inherit = ps.inheritVelocity;
            inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Initial;
            inherit.curve = 0.75f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.07f;
            r.lengthScale = 1.6f;
            r.sharedMaterial = FX.SmokeMaterial;
            ps.Play();
            return ps;
        }

        /// <summary>A faint veil of spray hanging over the bow at speed.</summary>
        ParticleSystem Mist()
        {
            var ps = Make("Bow Mist", out var main);
            ps.transform.localRotation = Quaternion.Euler(-70f, 0f, 0f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.32f), new Color(0.88f, 0.94f, 0.98f, 0.22f));
            main.gravityModifier = 0.15f;
            main.maxParticles = 60;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 50f;
            shape.radius = 1.2f;
            var inherit = ps.inheritVelocity;
            inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Initial;
            inherit.curve = 0.5f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = FX.WindGradient(Color.white);
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.5f));
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FX.SprayMaterial;
            ps.Play();
            return ps;
        }
    }
}
