using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The title screen's backdrop: a fully upgraded frigate (every gun, mortar, swivels, chase guns, barrel rack
    /// and ram) under full sail on open water, filmed by a slow dolly camera. The ship sails a very wide circle far
    /// out from the harbour (beyond the camera's far clip), so the world is empty: just the ship, the sea, the
    /// weather and the time of day, which run as normal because they all follow the camera.
    /// While it shows, the gameplay camera is switched off; leaving the title removes the ship and hands back.
    /// </summary>
    public class TitleShowcase : MonoBehaviour
    {
        [Tooltip("Centre of the showcase circle: far enough from the harbour that none of it is drawn.")]
        public Vector3 anchor = new(0f, 0f, 6000f);
        [Tooltip("Constant rudder: small, so the ship sails a circle of about 800 m and looks like it goes straight.")]
        public float steer = 0.05f;
        public float fov = 50f;
        [Tooltip("How far right of the screen's centre the ship sits (-1..1), so it shows clear of the menu band on the left.")]
        public float screenShift = 0.36f;

        /// <summary>One dolly key in the ship's frame (x starboard, y up from the waterline, z forward), in metres
        /// with z as a share of the hull's length. <see cref="hold"/> is the seconds taken to reach the next key.</summary>
        struct Key
        {
            public Vector3 pos, look;
            public float hold;
            public Key(Vector3 pos, Vector3 look, float hold) { this.pos = pos; this.look = look; this.hold = hold; }
        }

        // The loop: low over the wake, up over the taffrail, along the deck between the masts (below the sails,
        // which start 10 m above the deck), out past the bow, a crane up into a top-down view, then a wide swing
        // down the port quarter and round behind the stern to start again.
        static readonly Key[] Keys =
        {
            new(new Vector3(7f, 3.2f, -1.25f), new Vector3(0f, 6f, 0.2f), 7f),     // astern, low over the foam
            new(new Vector3(2.6f, 8.5f, -0.62f), new Vector3(0f, 7f, 0.3f), 6f),  // over the taffrail
            new(new Vector3(2.2f, 7f, -0.1f), new Vector3(0f, 7f, 0.6f), 6f),     // between main and mizzen
            new(new Vector3(3f, 7.5f, 0.32f), new Vector3(0f, 7f, 1.2f), 6f),     // past the foremast
            new(new Vector3(16f, 24f, 0.5f), new Vector3(0f, 4f, 0f), 7f),        // crane up off the bow
            new(new Vector3(0f, 85f, 0.05f), new Vector3(0f, 0f, 0f), 9f),        // top-down
            new(new Vector3(-12f, 60f, -0.6f), new Vector3(0f, 2f, -0.3f), 7f),   // drift aft, still high
            new(new Vector3(-28f, 10f, -1.4f), new Vector3(0f, 5f, 0f), 7f),      // wide on the port quarter
        };

        GameObject ship;
        ShipBuilder builder;
        ShipCamera gameCam;
        Camera cam;
        float startTime, savedFov;
        Vector3 frameFwd = Vector3.forward;
        float frameY;
        bool showing;

        void LateUpdate()
        {
            var run = RunDirector.Instance;
            bool want = RunHUD.OnTitle && run != null && run.Phase == RunPhase.Haven && !DebugPanel.IsOpen;
            if (want != showing)
            {
                if (want) Begin(); else End();
            }
            if (showing) Film();
        }

        void OnDisable() { if (showing) End(); }

        void Begin()
        {
            cam = Camera.main;
            if (cam == null) return;
            showing = true;
            gameCam = cam.GetComponent<ShipCamera>();
            if (gameCam) gameCam.enabled = false;
            savedFov = cam.fieldOfView;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Start on the circle, heading along it, a random way round so it isn't always the same light.
            float radius = SpeedFull() / Mathf.Max(0.001f, steer * HullSpec.Of(HullTier.Frigate).turnRate * Mathf.Deg2Rad);
            float a = Random.value * Mathf.PI * 2f;
            Vector3 pos = anchor + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Mathf.Min(radius, 900f);
            Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
            ship = BuildShip(pos, Quaternion.LookRotation(tangent));
            frameFwd = tangent;
            frameY = 0f;
            startTime = Time.time;
        }

        void End()
        {
            showing = false;
            if (ship) Destroy(ship);
            ship = null;
            if (cam) { cam.ResetProjectionMatrix(); cam.fieldOfView = savedFov; }
            if (gameCam) gameCam.enabled = true;
        }

        static float SpeedFull() => HullSpec.Of(HullTier.Frigate).fullSail;

        /// <summary>The player's frigate at its best: largest hull, every extra cannon and every fitting.</summary>
        GameObject BuildShip(Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("Title Showcase Ship");
            go.transform.SetPositionAndRotation(pos, rot);
            var spec = HullSpec.Of(HullTier.Frigate);
            var b = builder = go.AddComponent<ShipBuilder>();
            // Wear the player's own colours and carvings.
            var mine = Captain.Local ? Captain.Local.Builder : null;
            if (mine)
            {
                b.hullColor = mine.hullColor; b.trimColor = mine.trimColor; b.deckColor = mine.deckColor;
                b.sailColor = mine.sailColor; b.flagColor = mine.flagColor;
                b.figurehead = mine.figurehead; b.emblem = mine.emblem; b.emblemColor = mine.emblemColor;
                b.bowPow = mine.bowPow; b.sternTaper = mine.sternTaper; b.sheerMul = mine.sheerMul; b.bowKick = mine.bowKick;
                b.castleMul = mine.castleMul; b.forecastleMul = mine.forecastleMul; b.sailCut = mine.sailCut;
                b.mastRake = mine.mastRake; b.sailWidthMul = mine.sailWidthMul; b.sailHeightMul = mine.sailHeightMul;
                b.ornament = mine.ornament;
            }
            b.length = spec.length; b.beam = spec.beam; b.freeboard = spec.freeboard; b.draft = spec.draft;
            b.mastCount = spec.masts; b.mastHeight = spec.mastHeight;
            b.cannonsPerSide = spec.cannonsPerSide + spec.maxExtraCannons;
            b.chaseCannons = true; b.swivelGuns = true; b.mortar = true; b.barrels = true; b.ram = true;
            b.captain = false;
            b.EnsureBuilt();

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = spec.mass;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 1.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            go.AddComponent<ShipBuoyancy>();
            // Real sailing (it also adds the wake): full sail and a touch of rudder, nothing else drives it.
            var c = go.AddComponent<ShipController>();
            c.sailSpeeds = new[] { 0f, spec.halfSail, spec.fullSail };
            c.turnRate = spec.turnRate;
            c.sailLevel = c.MaxSailLevel;
            c.controlsEnabled = true;
            c.steerInput = steer;
            return go;
        }

        void Film()
        {
            if (ship == null || cam == null) return;
            float dt = Time.deltaTime;
            float L = builder ? builder.length : 40f;

            // A level frame that follows the ship's heading and height but not its roll and pitch, so the
            // camera glides instead of bobbing along with every wave. Flat height smoothed for the same reason.
            Vector3 fwd = Ballistics.Flat(ship.transform.forward);
            if (fwd.sqrMagnitude > 1e-4f) frameFwd = Vector3.Slerp(frameFwd, fwd.normalized, 1f - Mathf.Exp(-dt * 2f)).normalized;
            frameY = Mathf.Lerp(frameY, ship.transform.position.y, 1f - Mathf.Exp(-dt * 1.5f));
            Vector3 right = Vector3.Cross(Vector3.up, frameFwd);
            Vector3 origin = new Vector3(ship.transform.position.x, frameY, ship.transform.position.z);
            Vector3 World(Vector3 k) => origin + right * k.x + Vector3.up * k.y + frameFwd * (k.z * L);

            Sample(Time.time - startTime, out Vector3 kPos, out Vector3 kLook);
            Vector3 pos = World(kPos);
            Vector3 look = World(kLook);
            float water = OceanWaves.HeightAt(pos) + 1.5f;
            if (pos.y < water) pos.y = water;

            // Looking straight down, "up" on screen becomes the bow, so the top-down shot has the ship pointing up.
            Vector3 dir = (look - pos).normalized;
            float down = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.97f, -dir.y));
            Vector3 up = Vector3.Slerp(Vector3.up, frameFwd, down);
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, up));
            cam.fieldOfView = fov;
            // Lens shift: the point we look at lands right of centre, the frame itself doesn't move or turn,
            // so deck shots stay between the masts and the top-down shot stays straight down.
            cam.ResetProjectionMatrix();
            var proj = cam.projectionMatrix;
            proj.m02 = -screenShift;
            cam.projectionMatrix = proj;
        }

        /// <summary>
        /// The dolly at time t: a looping Catmull-Rom spline through the keys, timed by each key's hold
        /// (Barry-Goldman form, so uneven holds still give smooth speed through every key).
        /// </summary>
        static void Sample(float t, out Vector3 pos, out Vector3 look)
        {
            int n = Keys.Length;
            float loop = 0f;
            for (int i = 0; i < n; i++) loop += Keys[i].hold;
            t = Mathf.Repeat(t, loop);
            int seg = 0;
            float t1 = 0f;
            while (seg < n - 1 && t >= t1 + Keys[seg].hold) { t1 += Keys[seg].hold; seg++; }
            float t2 = t1 + Keys[seg].hold;
            float t0 = t1 - Keys[(seg - 1 + n) % n].hold;
            float t3 = t2 + Keys[(seg + 1) % n].hold;
            Key k0 = Keys[(seg - 1 + n) % n], k1 = Keys[seg], k2 = Keys[(seg + 1) % n], k3 = Keys[(seg + 2) % n];
            pos = BarryGoldman(k0.pos, k1.pos, k2.pos, k3.pos, t0, t1, t2, t3, t);
            look = BarryGoldman(k0.look, k1.look, k2.look, k3.look, t0, t1, t2, t3, t);
        }

        static Vector3 BarryGoldman(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t0, float t1, float t2, float t3, float t)
        {
            Vector3 a1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1;
            Vector3 a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2;
            Vector3 a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3;
            Vector3 b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2;
            Vector3 b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3;
            return (t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2;
        }
    }
}
