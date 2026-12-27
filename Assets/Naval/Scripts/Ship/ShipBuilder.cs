using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Generates an original sailing warship at runtime: lofted hull, castles, three masts with
    /// furlable sails, broadside cannons, bow chase guns, swivel guns and a deck mortar.
    /// Waterline is local y = 0, bow points along +Z.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class ShipBuilder : MonoBehaviour
    {
        [Header("Hull")]
        public float length = 34f;
        public float beam = 9f;
        public float freeboard = 2.4f;
        public float draft = 2.4f;

        [Header("Shape (see ShipDesign)")]
        [Tooltip("Bow fullness: high is round and blunt, low is a sharp cutwater.")]
        public float bowPow = 2.9f;
        [Tooltip("How much the stern narrows.")]
        public float sternTaper = 0.35f;
        public float sheerMul = 1f, bowKick = 1f;
        [Tooltip("Stern castle and forecastle height multipliers.")]
        public float castleMul = 1f, forecastleMul = 1f;
        public SailCut sailCut = SailCut.Square;
        [Tooltip("Masts lean back by this many degrees (negative leans forward).")]
        public float mastRake;
        public float sailWidthMul = 1f, sailHeightMul = 1f;
        [Tooltip("Animal carvings (ShipOrnaments). Empty for none.")]
        public string ornament = "";
        [Tooltip("Keep the ram's collider but don't draw the log (the carvings make their own ram).")]
        public bool hideRamLog;

        [Header("Rig")]
        [Range(1, 4)] public int mastCount = 3;
        public float mastHeight = 24f;
        [Tooltip("Height above the deck where the lowest sails end. Above the camera's eye line so the view ahead stays clear.")]
        public float sailClearance = 10f;

        [Header("Armament")]
        public int cannonsPerSide = 7;
        public bool chaseCannons = true;
        public bool swivelGuns = true;
        public bool mortar = true;
        [Tooltip("A rack of barrels on the stern, dropped over the transom (look astern + LMB).")]
        public bool barrels = false;
        [Tooltip("Heavy iron-capped log at the bow waterline. Damages ships you hit bow-first.")]
        public bool ram = false;

        [Header("Crew")]
        [Tooltip("Adds a captain at the helm (the camera follows them).")]
        public bool captain = false;
        public Color coatColor = new Color(0.12f, 0.16f, 0.32f);

        [Header("Colours")]
        public Color hullColor = new Color(0.20f, 0.12f, 0.07f);
        public Color trimColor = new Color(0.62f, 0.46f, 0.20f);
        public Color deckColor = new Color(0.50f, 0.37f, 0.24f);
        public Color sailColor = new Color(0.93f, 0.89f, 0.80f);
        public Color flagColor = new Color(0.65f, 0.08f, 0.06f);

        [Header("Carvings")]
        [Tooltip("ShipKit figurehead (Serpent, Eagle, Lion, Scroll). Empty for none; ram ships never have one.")]
        public string figurehead = "Serpent";
        [Tooltip("ShipKit emblem painted on the main sail (Skull, Eagle, Lion, Rhino, Coin). Empty for none.")]
        public string emblem = "Skull";
        public Color emblemColor = new Color(0.1f, 0.08f, 0.08f);

        public readonly List<Transform> LeftCannons = new();
        public readonly List<Transform> RightCannons = new();
        public readonly List<Transform> ChaseCannons = new();
        public readonly List<Transform> Swivels = new();
        public readonly List<Transform> Sails = new();
        /// <summary>
        /// Emblem layers on the sails, each with its distance off the cloth in metres. The sails are scaled
        /// on z as they swell, so <see cref="ShipController"/> divides these by the billow to keep the gap
        /// the same; a gap that shrank with the sail made emblems flicker away at range.
        /// </summary>
        public readonly List<(Transform t, float lift)> EmblemLayers = new();
        public Transform Mortar { get; private set; }
        /// <summary>Where barrels go over the stern (null without a barrel rack).</summary>
        public Transform BarrelDrop { get; private set; }
        public Transform BowPoint { get; private set; }
        public Transform Captain { get; private set; }
        public Transform Wheel { get; private set; }
        public Quaternion WheelBaseRotation { get; private set; }
        public bool IsBuilt { get; private set; }
        /// <summary>The merged hull and fittings (null if nothing merged). Disabled = the hull is hidden.</summary>
        public Renderer HullRenderer { get; private set; }

        /// <summary>One mast as built: where it stands, how it leans, and where a snapped topmast breaks off.</summary>
        public struct MastInfo
        {
            /// <summary>Foot of the mast on the deck (model space; the model root sits on the ship's origin).</summary>
            public Vector3 basePos;
            /// <summary>The rake: the mast's axis is lean * up.</summary>
            public Quaternion lean;
            public float height;
            /// <summary>Distance up the axis from the foot to just above the fighting top (the lower sail stays below it).</summary>
            public float breakAt;
            /// <summary>Half the widest yard, so a box around the mast takes the upper yard with it.</summary>
            public float yardHalf;
            /// <summary>Half the box's length fore and aft (longer for a lateen yard, kept clear of the next mast).</summary>
            public float zHalf;
        }
        /// <summary>The masts, fore to aft (read by <see cref="ShipDamageVisuals"/>).</summary>
        public readonly List<MastInfo> Masts = new();
        /// <summary>Stern castle side rails: z from A to B, at height y, x = +-halfW. Forecastle front rail at foreZ.</summary>
        public float SternRailZA { get; private set; }
        public float SternRailZB { get; private set; }
        public float SternRailY { get; private set; }
        public float SternRailHalfW { get; private set; }
        public float ForeRailZ { get; private set; }
        public float ForeRailY { get; private set; }
        public float ForeRailHalfW { get; private set; }

        /// <summary>Raised after <see cref="Rebuild"/> replaces the ship's model (hull upgrades).</summary>
        public event System.Action Rebuilt;

        Transform root;
        const float UV = 1f / 2.5f;   // texture UVs: one tile per 2.5 m, the same as the realistic kit
        Material hullMat, trimMat, deckMat, ironMat, sailMat, ropeMat, darkMat, woodMat, glowMat;
        Material coatMat, skinMat, shirtMat;

        void Start() => EnsureBuilt();

        public void EnsureBuilt()
        {
            if (IsBuilt) return;
            IsBuilt = true;
            Build();
        }

        /// <summary>Throw away the generated model and build it again from the current settings.</summary>
        public void Rebuild()
        {
            if (root) Destroy(root.gameObject);
            if (TryGetComponent(out MeshOwner owned)) owned.FreeAll();   // the old model's meshes go with it
            foreach (var c in GetComponents<BoxCollider>()) Destroy(c);
            if (BowPoint) Destroy(BowPoint.gameObject);
            var ramCol = transform.Find("Ram Collider");
            if (ramCol) Destroy(ramCol.gameObject);
            foreach (var m in mounts) if (m) Destroy(m.gameObject);
            mounts.Clear();
            LeftCannons.Clear(); RightCannons.Clear(); ChaseCannons.Clear(); Swivels.Clear(); Sails.Clear(); EmblemLayers.Clear(); Masts.Clear();
            Mortar = null; Captain = null; Wheel = null; BarrelDrop = null;
            IsBuilt = false;
            EnsureBuilt();
            Rebuilt?.Invoke();
        }

        // ---------- hull shape ----------

        public float HalfWidth(float zn)
        {
            // A full, round bow for a chunky cartoon hull.
            float w = zn >= 0f ? 1f - Mathf.Pow(zn, bowPow) : 1f - sternTaper * Mathf.Pow(-zn, 4f);
            return Mathf.Max(0.03f, w) * beam * 0.5f;
        }

        public float Sheer(float zn) => freeboard + 0.8f * sheerMul * zn * zn + (zn > 0f ? 0.5f * bowKick * zn * zn * zn : 0f);

        /// <summary>Toon hulls flare out to the rail (no tumblehome).</summary>
        float Tumble(float sinTh) => 1f;

        float Keel(float zn)
        {
            float k = -draft;
            if (zn > 0f) k *= 1f - 0.7f * Mathf.Pow(zn, 3f);
            else k *= 1f - 0.25f * zn * zn;
            return k;
        }

        public float DeckY(float zn) => Sheer(zn) - 0.75f;
        public float ZOf(float zn) => zn * length * 0.5f;

        Vector2 HullPoint(float zn, float t)
        {
            float th = t * Mathf.PI * 0.5f;
            // Clamp: cos(pi/2) comes out as a tiny negative, and Pow of a negative is NaN.
            float x = HalfWidth(zn) * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(th)), 0.55f) * Tumble(Mathf.Clamp01(Mathf.Sin(th)));
            float y = Mathf.Lerp(Sheer(zn), Keel(zn), Mathf.Pow(Mathf.Clamp01(Mathf.Sin(th)), 1.6f));
            return new Vector2(x, y);
        }

        /// <summary>Half-width of the hull surface at height y for section zn.</summary>
        public float ProfileX(float zn, float y)
        {
            float top = Sheer(zn), keel = Keel(zn);
            float f = Mathf.Clamp01((top - y) / (top - keel));
            float th = Mathf.Asin(Mathf.Pow(f, 1f / 1.6f));
            return HalfWidth(zn) * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(th)), 0.55f) * Tumble(Mathf.Clamp01(Mathf.Sin(th)));
        }

        // ---------- build ----------


        // Meshes made while building are owned by the ship and freed with it (static: SailMesh is static).
        static MeshOwner building;
        static Mesh Own(Mesh m) => building ? building.Add(m) : m;

        void Build()
        {
            building = MeshOwner.Of(gameObject);
            try { BuildModel(); }
            finally { building = null; Ballistics.ForgetHull(gameObject); }
        }

        void BuildModel()
        {
            {
                hullMat = ShipMaterials.Lit(hullColor, 0.25f, true);
                trimMat = ShipMaterials.Lit(trimColor, 0.3f, true);
                deckMat = ShipMaterials.Lit(deckColor, 0.15f, true);
                woodMat = ShipMaterials.Lit(hullColor * 1.4f, 0.2f);
                ironMat = ShipMaterials.Lit(new Color(0.08f, 0.08f, 0.09f), 0.55f);
                sailMat = ShipMaterials.Lit(sailColor, 0.05f, true);
                ropeMat = ShipMaterials.Lit(new Color(0.12f, 0.09f, 0.06f), 0.1f);
            }
            darkMat = ShipMaterials.Lit(new Color(0.03f, 0.025f, 0.02f), 0.1f);
            glowMat = ShipMaterials.Emissive(new Color(1f, 0.72f, 0.35f), 2.2f);
            coatMat = ShipMaterials.Lit(coatColor, 0.25f);
            skinMat = ShipMaterials.Lit(new Color(0.78f, 0.58f, 0.44f), 0.3f);
            shirtMat = ShipMaterials.Lit(new Color(0.85f, 0.82f, 0.75f), 0.1f);

            root = new GameObject("Visual").transform;
            root.SetParent(transform, false);

            AddMesh("Hull", Loft(32, 14, -1f, 1f, HullPoint), hullMat);
            AddMesh("Transom", TransomMesh(), hullMat);
            AddMesh("Deck", DeckMesh(), deckMat);
            AddMesh("Wale", Loft(32, 1, -0.99f, 0.96f, (zn, t) =>
            {
                float y = Mathf.Lerp(Sheer(zn) - 0.02f, Sheer(zn) - 0.22f, t);
                return new Vector2(ProfileX(zn, y) + 0.05f, y);
            }), trimMat);
            AddMesh("Lower Wale", Loft(32, 1, -0.98f, 0.9f, (zn, t) =>
            {
                float y = Mathf.Lerp(Sheer(zn) - 2.1f, Sheer(zn) - 2.35f, t);
                return new Vector2(ProfileX(zn, y) + 0.04f, y);
            }), trimMat);

            BuildCastles();
            BuildGuns();
            BuildRig();
            if (ram) BuildRam();
            else if (!string.IsNullOrEmpty(figurehead))
            {
                float fs = 1.7f * Mathf.Clamp(length / 34f, 0.75f, 1.4f);
                Kit("Figurehead" + figurehead,new Vector3(0f, Sheer(1f) - 1.55f * fs, ZOf(1f) - 0.45f * fs), Quaternion.identity, Vector3.one * fs, "Figurehead");
            }

            // One box collider for the whole hull: used by cannonballs, rams and ship-to-ship contact.
            var box = gameObject.AddComponent<BoxCollider>();
            // Reaches up past the castles so shots that clip the upper works still count.
            float top = freeboard + 3.5f;
            box.center = new Vector3(0f, (top - draft) * 0.5f, 0f);
            box.size = new Vector3(beam * 0.95f, top + draft, length * 0.95f);

            BowPoint = new GameObject("Bow Point").transform;
            BowPoint.SetParent(transform, false);
            BowPoint.localPosition = new Vector3(0f, 0.3f, length * 0.5f - 1.5f);

            // Draw calls: the 150+ static parts become one renderer per shadow mode, a submesh per material.
            // Moving parts stay apart; so does the figurehead, which the eagle's carving replaces.
            var moving = new HashSet<Transform>(Sails);
            if (Wheel) moving.Add(Wheel);
            if (Captain) moving.Add(Captain);
            var head = root.Find("Figurehead");
            if (head) moving.Add(head);
            MeshMerge.Merge(root, moving, building);
            var merged = root.Find("Merged");
            HullRenderer = merged ? merged.GetComponent<Renderer>() : null;

            if (!string.IsNullOrEmpty(ornament)) ShipOrnaments.Build(this, root, ornament);

            // Battle damage stages (holes, torn sails, a snapped topmast) follow the hull's health.
            if (Application.isPlaying) ShipDamageVisuals.Attach(this, root);
        }

        /// <summary>A material in this ship's colours for a kit slot (hull, trim, deck, wood, iron, dark, glow, sail, rope).</summary>
        public Material Mat(string slot) => Slot(slot);

        /// <summary>Moves the mortar's muzzle (the scorpion fires it from its tail).</summary>
        public void MoveMortar(Vector3 localPos, Quaternion localRot)
        {
            if (Mortar == null) Mortar = Mount("Mortar Muzzle", localPos, localRot);
            else { Mortar.localPosition = localPos; Mortar.localRotation = localRot; }
        }

        void BuildCastles()
        {
            // Stern castle
            float zA = ZOf(-1f) + 0.2f, zB = ZOf(-0.6f);
            float baseY = DeckY(-0.6f);
            float h = 2.3f * castleMul + (DeckY(-1f) - baseY);
            float w = ProfileX(-0.8f, DeckY(-0.8f)) * 2f * 0.98f;
            float cz = (zA + zB) * 0.5f, len = zB - zA;
            float topY = baseY + h;
            float castleTop = topY;
            bool kitCastle = Kit("SternCastle", new Vector3(0f, baseY + h * 0.5f, cz), Quaternion.identity, new Vector3(w, h, len), "Stern Castle") != null;
            if (!kitCastle)
                Part(PrimitiveType.Cube, new Vector3(0f, baseY + h * 0.5f, cz), Vector3.zero, new Vector3(w, h, len), hullMat, "Stern Castle");
            Part(PrimitiveType.Cube, new Vector3(0f, topY + 0.03f, cz), Vector3.zero, new Vector3(w * 0.9f, 0.08f, len * 0.97f), deckMat, "Quarterdeck");
            float rw = kitCastle ? w * 0.92f : w; // the modelled castle leans in toward the top
            Rail(new Vector3(-rw * 0.5f, topY, zA), new Vector3(-rw * 0.5f, topY, zB));
            Rail(new Vector3(rw * 0.5f, topY, zA), new Vector3(rw * 0.5f, topY, zB));
            Rail(new Vector3(-rw * 0.5f, topY, zA), new Vector3(rw * 0.5f, topY, zA));
            SternRailZA = zA; SternRailZB = zB; SternRailY = topY; SternRailHalfW = rw * 0.5f;

            if (!kitCastle)
            {
                Part(PrimitiveType.Cube, new Vector3(0f, baseY + h * 0.55f, zB + 0.02f), Vector3.zero, new Vector3(w * 0.9f, 0.18f, 0.1f), trimMat, "Castle Trim");
                for (int i = -2; i <= 2; i++)
                    Part(PrimitiveType.Cube, new Vector3(i * w * 0.17f, topY - 1.0f, zA - 0.06f), Vector3.zero, new Vector3(w * 0.1f, 0.7f, 0.06f), glowMat, "Stern Window");
            }
            foreach (float s in new[] { -1f, 1f })
                if (!Kit("Lantern", new Vector3(s * rw * 0.42f, castleTop, zA + 0.25f), Quaternion.identity, Vector3.one, "Lantern"))
                    Part(PrimitiveType.Sphere, new Vector3(s * w * 0.4f, topY + 1.1f, zA - 0.3f), Vector3.zero, Vector3.one * 0.45f, glowMat, "Lantern");

            // Helm
            var wheelPos = new Vector3(0f, topY + 1.15f, zB - 1.2f);
            Part(PrimitiveType.Cube, new Vector3(0f, topY + 0.55f, zB - 1.05f), Vector3.zero, new Vector3(0.35f, 1.1f, 0.35f), woodMat, "Wheel Pedestal");
            var wheel = Kit("Wheel", wheelPos, Quaternion.Euler(90f, 0f, 0f), Vector3.one, "Wheel");
            if (wheel == null)
            {
                wheel = Part(PrimitiveType.Cylinder, wheelPos, new Vector3(90f, 0f, 0f), new Vector3(1.3f, 0.06f, 1.3f), woodMat, "Wheel");
                for (int i = 0; i < 4; i++)
                {
                    var spoke = Part(PrimitiveType.Cube, Vector3.zero, Vector3.zero, new Vector3(1.9f, 0.08f, 0.08f), trimMat, "Spoke");
                    spoke.transform.SetParent(wheel.transform, true);
                    spoke.transform.localPosition = Vector3.zero;
                    spoke.transform.localRotation = Quaternion.Euler(0f, i * 45f, 0f);
                }
            }
            Wheel = wheel.transform;
            WheelBaseRotation = Wheel.localRotation;
            if (captain) BuildCaptain(new Vector3(0f, topY + 0.05f, zB - 2.05f));

            // Forecastle
            float fA = ZOf(0.5f), fB = ZOf(0.78f);
            float fBase = DeckY(0.5f);
            float fh = 1.3f * forecastleMul + (DeckY(0.78f) - fBase);
            float fw = ProfileX(0.78f, DeckY(0.78f)) * 2f * 0.98f;
            float fTop = fBase + fh;
            var fCenter = new Vector3(0f, fBase + fh * 0.5f, (fA + fB) * 0.5f);
            if (!Kit("Forecastle", fCenter, Quaternion.identity, new Vector3(fw, fh, fB - fA), "Forecastle"))
                Part(PrimitiveType.Cube, fCenter, Vector3.zero, new Vector3(fw, fh, fB - fA), hullMat, "Forecastle");
            Part(PrimitiveType.Cube, new Vector3(0f, fTop + 0.03f, (fA + fB) * 0.5f), Vector3.zero, new Vector3(fw * 0.92f, 0.08f, (fB - fA) * 0.97f), deckMat, "Foredeck");
            Rail(new Vector3(-fw * 0.47f, fTop, fA), new Vector3(fw * 0.47f, fTop, fA));
            ForeRailZ = fA; ForeRailY = fTop; ForeRailHalfW = fw * 0.47f;

            if (chaseCannons)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    var pos = new Vector3(s * fw * 0.22f, fTop + 0.4f, fB - 0.4f);
                    // The modelled cannon's muzzle sits 1.36 ahead of its origin; its carriage rests 0.55 below the bore.
                    if (!Kit("Cannon", pos + new Vector3(0f, 0.15f, -0.4f), Quaternion.identity, Vector3.one, "Chase Cannon"))
                    {
                        Part(PrimitiveType.Cylinder, pos, new Vector3(90f, 0f, 0f), new Vector3(0.48f, 0.95f, 0.48f), ironMat, "Chase Cannon");
                        Part(PrimitiveType.Cube, pos + new Vector3(0f, -0.3f, -0.3f), Vector3.zero, new Vector3(0.9f, 0.4f, 1.2f), woodMat, "Chase Carriage");
                    }
                    ChaseCannons.Add(Mount("Chase Muzzle", pos + Vector3.forward * 1.0f, Quaternion.identity));
                }
            }

            if (swivelGuns)
            {
                // Just inside the rails, firing over them; clear of the stern lanterns and the fore rail.
                float sx = rw * 0.5f - 0.25f, sz = zA + Mathf.Min(1.3f, len * 0.35f);
                float fx = fw * 0.46f - 0.25f, fz = fA + 0.95f;
                AddSwivel(new Vector3(-sx, topY + 0.06f, sz), Quaternion.Euler(0f, -120f, 0f));
                AddSwivel(new Vector3(sx, topY + 0.06f, sz), Quaternion.Euler(0f, 120f, 0f));
                AddSwivel(new Vector3(-fx, fTop + 0.06f, fz), Quaternion.Euler(0f, -60f, 0f));
                AddSwivel(new Vector3(fx, fTop + 0.06f, fz), Quaternion.Euler(0f, 60f, 0f));
            }
        }

        void BuildRam()
        {
            // A massive log along the keel line, sticking out ahead of the bow at the waterline.
            float logLen = 7.5f;
            float tipZ = ZOf(1f) + 4.6f;
            float cz = tipZ - logLen * 0.5f;
            float y = 0.25f;
            var logMat = ShipMaterials.Lit(new Color(0.28f, 0.19f, 0.11f), 0.15f);
            if (!hideRamLog)
            {
            Part(PrimitiveType.Cylinder, new Vector3(0f, y, cz), new Vector3(90f, 0f, 0f), new Vector3(1.15f, logLen * 0.5f, 1.15f), logMat, "Ram Log");
            if (!Kit("RamHead", new Vector3(0f, y, tipZ - 0.2f), Quaternion.identity, Vector3.one, "Ram Head"))
                Part(PrimitiveType.Sphere, new Vector3(0f, y, tipZ), Vector3.zero, new Vector3(1.35f, 1.35f, 2.4f), ironMat, "Ram Head");
            for (int i = 0; i < 3; i++)
                Part(PrimitiveType.Cylinder, new Vector3(0f, y, tipZ - 1.6f - i * 1.5f), new Vector3(90f, 0f, 0f), new Vector3(1.28f, 0.12f, 1.28f), ironMat, "Ram Band");
            // Brace from the stem down to the log.
            Part(PrimitiveType.Cube, new Vector3(0f, (y + Sheer(1f)) * 0.5f - 0.3f, ZOf(0.97f) + 0.6f), new Vector3(-35f, 0f, 0f), new Vector3(0.5f, Sheer(1f) - y + 0.6f, 0.5f), logMat, "Ram Brace");
            }

            var colGo = new GameObject("Ram Collider");
            colGo.transform.SetParent(transform, false);
            colGo.transform.localPosition = new Vector3(0f, y, cz + 0.6f);
            var cap = colGo.AddComponent<CapsuleCollider>();
            cap.direction = 2;
            cap.radius = 0.7f;
            cap.height = logLen + 1.2f;
        }

        void BuildCaptain(Vector3 feet)
        {
            var c = new GameObject("Captain").transform;
            c.SetParent(root, false);
            c.localPosition = feet;
            Captain = c;
            // The low-poly pirate, its outfit picked from the ship's colours so every machine shows
            // the same captain on the same ship.
            if (BuildPirate(c, AssetLibrary.I ? AssetLibrary.I.toonCaptains : null)) return;
            var coat = coatMat;
            var dark = ShipMaterials.Lit(new Color(0.06f, 0.05f, 0.05f), 0.3f);
            var skin = skinMat;
            var shirt = shirtMat;

            GameObject P(PrimitiveType t, Vector3 p, Vector3 e, Vector3 s, Material m, string n)
            {
                var go = Part(t, Vector3.zero, Vector3.zero, s, m, n);
                go.transform.SetParent(c, false);
                go.transform.localPosition = p;
                go.transform.localRotation = Quaternion.Euler(e);
                return go;
            }

            P(PrimitiveType.Cube, new Vector3(-0.13f, 0.45f, 0f), Vector3.zero, new Vector3(0.18f, 0.9f, 0.2f), dark, "Leg");
            P(PrimitiveType.Cube, new Vector3(0.13f, 0.45f, 0f), Vector3.zero, new Vector3(0.18f, 0.9f, 0.2f), dark, "Leg");
            P(PrimitiveType.Capsule, new Vector3(0f, 1.2f, 0f), Vector3.zero, new Vector3(0.55f, 0.42f, 0.38f), coat, "Coat");
            P(PrimitiveType.Cube, new Vector3(0f, 0.95f, -0.05f), Vector3.zero, new Vector3(0.5f, 0.45f, 0.34f), coat, "Coat Tails");
            P(PrimitiveType.Cube, new Vector3(0f, 1.3f, 0.17f), Vector3.zero, new Vector3(0.2f, 0.4f, 0.05f), shirt, "Shirt");
            P(PrimitiveType.Sphere, new Vector3(0f, 1.72f, 0f), Vector3.zero, Vector3.one * 0.3f, skin, "Head");
            P(PrimitiveType.Cylinder, new Vector3(0f, 1.84f, 0f), Vector3.zero, new Vector3(0.62f, 0.015f, 0.5f), dark, "Hat Brim");
            P(PrimitiveType.Cylinder, new Vector3(0f, 1.93f, 0f), Vector3.zero, new Vector3(0.3f, 0.09f, 0.3f), dark, "Hat");
            // Arms reaching for the wheel.
            P(PrimitiveType.Cube, new Vector3(-0.3f, 1.28f, 0.28f), new Vector3(-60f, 0f, 0f), new Vector3(0.13f, 0.62f, 0.13f), coat, "Arm");
            P(PrimitiveType.Cube, new Vector3(0.3f, 1.28f, 0.28f), new Vector3(-60f, 0f, 0f), new Vector3(0.13f, 0.62f, 0.13f), coat, "Arm");
        }

        bool BuildPirate(Transform c, GameObject[] options)
        {
            if (options == null || options.Length == 0) return false;
            int h = 17;
            foreach (char ch in emblem ?? "") h = h * 31 + ch;
            h = h * 31 + Mathf.RoundToInt(flagColor.r * 255f) * 7 + Mathf.RoundToInt(flagColor.g * 255f) * 13 + Mathf.RoundToInt(flagColor.b * 255f) * 19;
            GameObject prefab = null;
            for (int i = 0; i < options.Length && prefab == null; i++)
                prefab = options[(int)((uint)(h + i) % (uint)options.Length)];
            if (prefab == null) return false;

            var go = Instantiate(prefab, c, false);
            go.name = "Pirate";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var rig = c.gameObject.AddComponent<CaptainRig>();
            // A humanoid avatar maps the bones; the rig poses them itself, so the Animator goes.
            var animator = go.GetComponentInChildren<Animator>(true);
            bool ok = rig.SetupSkeleton(go.transform, Wheel, WheelBaseRotation, animator);
            foreach (var a in go.GetComponentsInChildren<Animator>(true)) DestroyImmediate(a);
            if (ok) return true;
            DestroyImmediate(rig);
            DestroyImmediate(go);
            return false;
        }

        void AddSwivel(Vector3 deckPos, Quaternion facing)
        {
            // The modelled gun's origin is its pivot, 1.2 above its foot; the muzzle is 0.86 ahead.
            var gunPos = deckPos + Vector3.up * 1.2f;
            if (!Kit("SwivelGun", gunPos, facing, Vector3.one, "Swivel Gun"))
            {
                Part(PrimitiveType.Cylinder, deckPos + Vector3.up * 0.6f, Vector3.zero, new Vector3(0.1f, 0.6f, 0.1f), ironMat, "Swivel Post");
                var g = Part(PrimitiveType.Cylinder, gunPos, Vector3.zero, new Vector3(0.2f, 0.5f, 0.2f), ironMat, "Swivel Gun");
                g.transform.localRotation = facing * Quaternion.Euler(90f, 0f, 0f);
            }
            Swivels.Add(Mount("Swivel Muzzle", gunPos + facing * Vector3.forward * 0.9f, facing));
        }

        void BuildGuns()
        {
            int n = Mathf.Max(0, cannonsPerSide);
            for (int i = 0; i < n; i++)
            {
                float zn = n == 1 ? 0f : Mathf.Lerp(-0.5f, 0.42f, i / (n - 1f));
                float z = ZOf(zn);
                float y = DeckY(zn) + 0.55f;
                float x = ProfileX(zn, y);
                foreach (float s in new[] { 1f, -1f })
                {
                    var outward = Quaternion.LookRotation(Vector3.right * s);
                    float yl = y - 1.25f;
                    if (Kit("Gunport", new Vector3(s * (x + 0.02f), y, z), outward, Vector3.one, "Gunport"))
                        Kit("Gunport", new Vector3(s * (ProfileX(zn, yl) + 0.02f), yl, z), outward, Vector3.one * 0.85f, "Lower Gunport");
                    else
                    {
                        Part(PrimitiveType.Cube, new Vector3(s * (x + 0.03f), y, z), Vector3.zero, new Vector3(0.12f, 0.62f, 0.75f), darkMat, "Gunport");
                        Part(PrimitiveType.Cube, new Vector3(s * (ProfileX(zn, yl) + 0.03f), yl, z), Vector3.zero, new Vector3(0.1f, 0.55f, 0.65f), darkMat, "Lower Gunport");
                    }
                    // Muzzle pokes 0.7 out of the port, like the old barrel; the carriage sits on the deck.
                    if (!Kit("Cannon", new Vector3(s * (x - 0.66f), DeckY(zn) + 0.55f, z), outward, Vector3.one * 0.95f, "Cannon"))
                    {
                        Part(PrimitiveType.Cylinder, new Vector3(s * (x - 0.15f), y, z), new Vector3(0f, 0f, 90f), new Vector3(0.42f, 0.85f, 0.42f), ironMat, "Cannon");
                        Part(PrimitiveType.Cube, new Vector3(s * (x - 0.95f), y - 0.32f, z), Vector3.zero, new Vector3(1.1f, 0.35f, 0.8f), woodMat, "Carriage");
                    }
                    var muzzle = Mount("Cannon Muzzle", new Vector3(s * (x + 0.75f), y, z), Quaternion.LookRotation(Vector3.right * s));
                    (s > 0f ? RightCannons : LeftCannons).Add(muzzle);
                }
            }

            if (mortar)
            {
                // Mid-deck on the centreline, halfway between two masts (or between the single mast and the stern
                // castle) so it never clips one. Sized to the ship, and to the walkway between the broadside guns.
                float zn = mastCount switch { 1 => -0.27f, 2 => 0.025f, 3 => -0.23f, _ => 0f };
                float s = Mathf.Clamp(Mathf.Min(beam / 8f, (ProfileX(zn, DeckY(zn)) - 1.9f) / 0.83f), 0.7f, 1.3f);
                var basePos = new Vector3(0f, DeckY(zn), ZOf(zn));
                if (!Kit("Mortar", basePos, Quaternion.identity, Vector3.one * s, "Mortar"))
                {
                    Part(PrimitiveType.Cube, basePos + Vector3.up * 0.2f * s, Vector3.zero, new Vector3(1.5f, 0.4f, 1.6f) * s, woodMat, "Mortar Bed");
                    Part(PrimitiveType.Cylinder, basePos + new Vector3(0f, 1f, 0.1f) * s, new Vector3(24f, 0f, 0f), new Vector3(0.9f, 0.6f, 0.9f) * s, ironMat, "Mortar");
                }
                Mortar = Mount("Mortar Muzzle", basePos + new Vector3(0f, 1.7f, 0.38f) * s, Quaternion.Euler(-66f, 0f, 0f));
            }

            if (barrels)
            {
                // A row of kegs standing on the quarterdeck (its height differs by nation), by the transom.
                float y = SternRailY + 0.07f;
                float z = SternRailZA + 0.75f;
                float gap = Mathf.Min(0.8f, Mathf.Max(0.72f, SternRailHalfW * 0.45f));
                var kinds = new[] { Projectile.Kind.BarrelFire, Projectile.Kind.BarrelFrag, Projectile.Kind.BarrelOil };
                for (int i = 0; i < 3; i++)
                {
                    var keg = BarrelModel.Create(kinds[i], 1f, "Keg", plain: true).transform;
                    keg.SetParent(root, false);
                    keg.localPosition = new Vector3((i - 1) * gap, y + 0.5f, z);
                    keg.localRotation = Quaternion.Euler(0f, i * 40f, 0f);
                }
                BarrelDrop = Mount("Barrel Drop", new Vector3(0f, DeckY(-1f) + 1f, ZOf(-1f) - 1.2f), Quaternion.Euler(0f, 180f, 0f));
            }
        }

        void BuildRig()
        {
            float[] mastZn = mastCount switch
            {
                1 => new[] { 0.05f },
                2 => new[] { 0.35f, -0.3f },
                3 => new[] { 0.42f, 0.02f, -0.48f },
                _ => new[] { 0.5f, 0.17f, -0.17f, -0.52f },
            };
            float[] mastScale = mastCount switch
            {
                1 => new[] { 1f },
                2 => new[] { 0.92f, 1f },
                3 => new[] { 0.88f, 1f, 0.74f },
                _ => new[] { 0.82f, 1f, 0.94f, 0.7f },
            };
            // Triangle sails (lateen, fin) stand fore and aft and fill the whole mast; the rest hang across in two tiers.
            bool foreAft = sailCut == SailCut.Lateen || sailCut == SailCut.Fin;
            bool oneSail = foreAft || sailCut == SailCut.Junk || sailCut == SailCut.Wing;
            var lean = Quaternion.Euler(-mastRake, 0f, 0f);

            Vector3 foreTop = Vector3.zero;
            for (int m = 0; m < mastZn.Length; m++)
            {
                float zn = mastZn[m];
                float deck = DeckY(zn);
                float h = mastHeight * mastScale[m];
                float z = ZOf(zn);
                var baseP = new Vector3(0f, deck, z);
                Vector3 L(Vector3 p) => baseP + lean * (p - baseP);
                Quaternion LR(Quaternion q) => lean * q;

                if (!Kit("Mast", L(new Vector3(0f, deck + h * 0.5f, z)), lean, new Vector3(0.7f, h * 0.5f, 0.7f), "Mast"))
                    Part(PrimitiveType.Cylinder, L(new Vector3(0f, deck + h * 0.5f, z)), lean.eulerAngles, new Vector3(0.6f, h * 0.5f, 0.6f), woodMat, "Mast");

                // Sails hang high, starting above the camera's eye line, so you can see where you're going.
                float bottomY = deck + Mathf.Min(sailClearance, h * 0.55f) * Mathf.Lerp(1f, 0.85f, sailHeightMul - 1f);
                float upY = deck + h * 0.94f;
                float lowY = (bottomY + upY) * 0.5f;
                float topsY = lowY + 0.3f;
                float lowW = beam * 1.75f * mastScale[m] * sailWidthMul, upW = beam * 1.3f * mastScale[m] * sailWidthMul;
                Masts.Add(new MastInfo
                {
                    basePos = baseP, lean = lean, height = h,
                    // Two-tier rigs break above the top (the course stays); single sails lose their upper part.
                    breakAt = oneSail ? h * 0.6f : Mathf.Min(h * 0.85f, topsY - deck + 0.9f),
                    yardHalf = Mathf.Max(lowW, upW) * 0.5f,
                    zHalf = Mathf.Min(foreAft ? Mathf.Max(2.3f, Mathf.Min(length * 0.42f, lowW * 0.95f) * 0.6f) : 2.3f, NearestMastGap(mastZn, m) * 0.8f),
                });

                if (oneSail)
                {
                    float sh = (upY - bottomY) * Mathf.Min(1.1f, sailHeightMul);
                    float topY = bottomY + sh;
                    Transform sail;
                    if (foreAft)
                    {
                        // Along the ship: the sail's width runs fore and aft, it swells to one side.
                        float span = Mathf.Min(length * 0.42f, lowW * 0.95f) * (mastCount >= 3 ? 0.8f : 1f);
                        float roll = sailCut == SailCut.Lateen ? (m % 2 == 0 ? 16f : 12f) : 0f;
                        var rot = LR(Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, roll));
                        var top = L(new Vector3(0f, topY, z - (sailCut == SailCut.Lateen ? span * 0.15f : 0f)));
                        if (sailCut == SailCut.Lateen)
                            Part(PrimitiveType.Cylinder, top + Vector3.up * 0.1f, (rot * Quaternion.Euler(0f, 0f, 90f)).eulerAngles, new Vector3(0.22f, span * 0.55f, 0.22f), woodMat, "Lateen Yard");
                        sail = AddSail(top, span, span, sh, 1.3f, rot, sailCut);
                        AddEmblem(sail, span, span, sh, 1.3f, sailCut == SailCut.Fin ? 0.72f : 0.32f, 0.62f);
                    }
                    else
                    {
                        float w = Mathf.Lerp(upW, lowW, 0.6f);
                        if (!Kit("Yard", L(new Vector3(0f, topY, z + 0.35f)), lean, new Vector3(w * 0.5f, 0.3f, 0.3f), "Yard"))
                            Part(PrimitiveType.Cylinder, L(new Vector3(0f, topY, z + 0.35f)), LR(Quaternion.Euler(0f, 0f, 90f)).eulerAngles, new Vector3(0.28f, w * 0.5f, 0.28f), woodMat, "Yard");
                        sail = AddSail(L(new Vector3(0f, topY - 0.15f, z + 0.5f)), w * (sailCut == SailCut.Junk ? 0.7f : 0.95f), lowW, sh, 1.5f, lean, sailCut);
                        AddEmblem(sail, w * 0.8f, lowW, sh, 1.5f, 0.5f, 1f);
                    }
                }
                else
                {
                    if (Kit("Yard", L(new Vector3(0f, lowY, z + 0.35f)), lean, new Vector3(lowW * 0.5f, 0.34f, 0.34f), "Yard"))
                    {
                        Kit("Yard", L(new Vector3(0f, upY, z + 0.35f)), lean, new Vector3(upW * 0.5f, 0.28f, 0.28f), "Yard");
                        Kit("CrowsNest", L(new Vector3(0f, topsY, z)), lean, Vector3.one * Mathf.Clamp(beam / 9f, 0.8f, 1.3f), "Top");
                    }
                    else
                    {
                        Part(PrimitiveType.Cylinder, L(new Vector3(0f, lowY, z + 0.35f)), LR(Quaternion.Euler(0f, 0f, 90f)).eulerAngles, new Vector3(0.3f, lowW * 0.5f, 0.3f), woodMat, "Yard");
                        Part(PrimitiveType.Cylinder, L(new Vector3(0f, upY, z + 0.35f)), LR(Quaternion.Euler(0f, 0f, 90f)).eulerAngles, new Vector3(0.24f, upW * 0.5f, 0.24f), woodMat, "Yard");
                        Part(PrimitiveType.Cylinder, L(new Vector3(0f, topsY, z)), lean.eulerAngles, new Vector3(1.9f, 0.25f, 1.9f), woodMat, "Top");
                    }

                    // Every course (lowest sail) carries the navy emblem, so it reads from any angle.
                    var course = AddSail(L(new Vector3(0f, lowY - 0.15f, z + 0.5f)), lowW * 0.92f, lowW * 1.0f, lowY - bottomY, 1.6f, lean, sailCut);
                    AddEmblem(course, lowW * 0.92f, lowW * 1.0f, Mathf.Max(1f, lowY - bottomY), 1.6f, 0.5f, 1f);
                    AddSail(L(new Vector3(0f, upY - 0.15f, z + 0.5f)), upW * 0.9f, lowW * 0.88f, upY - lowY - 0.6f, 1.1f, lean, sailCut);
                }

                // Shrouds
                float sideW = ProfileX(zn, DeckY(zn)) + 0.1f;
                foreach (float s in new[] { -1f, 1f })
                    for (int k = -1; k <= 1; k++)
                        Rope(L(new Vector3(0f, topsY, z)), new Vector3(s * sideW, Sheer(zn), z + k * 1.1f - 1.2f));
                Rope(L(new Vector3(0f, deck + h, z)), new Vector3(0f, Sheer(-1f), ZOf(-0.98f)));

                if (m == 0) foreTop = L(new Vector3(0f, deck + h * 0.86f, z));
                if (m == Mathf.Min(1, mastZn.Length - 1))
                {
                    var flag = Part(PrimitiveType.Cube, L(new Vector3(0f, deck + h + 0.9f, z - 1.3f)), lean.eulerAngles, new Vector3(0.04f, 1.4f, 2.6f), ShipMaterials.Lit(flagColor, 0.1f, true), "Flag");
                    flag.AddComponent<FlagWave>();
                }
            }

            // Bowsprit and forestay (no jib: it blocked the view ahead)
            var bowBase = new Vector3(0f, Sheer(1f) - 0.3f, ZOf(0.97f));
            var dir = Quaternion.Euler(-20f, 0f, 0f) * Vector3.forward;
            float spritLen = length * 0.3f;
            Part(PrimitiveType.Cylinder, bowBase + dir * spritLen * 0.5f, Quaternion.FromToRotation(Vector3.up, dir).eulerAngles, new Vector3(0.35f, spritLen * 0.5f, 0.35f), woodMat, "Bowsprit");
            Vector3 tip = bowBase + dir * spritLen;
            Rope(tip, foreTop);
        }

        /// <summary>Distance along the deck to the nearest other mast (a whole hull length for a single mast).</summary>
        float NearestMastGap(float[] mastZn, int m)
        {
            float best = length;
            for (int i = 0; i < mastZn.Length; i++)
                if (i != m) best = Mathf.Min(best, Mathf.Abs(ZOf(mastZn[i]) - ZOf(mastZn[m])));
            return best;
        }

        Transform AddSail(Vector3 topCenter, float wTop, float wBot, float height, float billow)
            => AddSail(topCenter, wTop, wBot, height, billow, Quaternion.identity, SailCut.Square);

        Transform AddSail(Vector3 topCenter, float wTop, float wBot, float height, float billow, Quaternion rot, SailCut cut)
        {
            var pivot = new GameObject("Sail").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = topCenter;
            pivot.localRotation = rot;
            height = Mathf.Max(1f, height);
            var mf = pivot.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = SailMesh(wTop, wBot, height, billow, cut);
            pivot.gameObject.AddComponent<MeshRenderer>().sharedMaterial = sailMat;
            Sails.Add(pivot);
            SailDetails(pivot, wTop, wBot, height, billow, cut);
            return pivot;
        }

        /// <summary>Battens on junk sails and ribs on wing sails, parented to the sail so they furl with it.</summary>
        void SailDetails(Transform sail, float wTop, float wBot, float h, float billow, SailCut cut)
        {
            if (cut == SailCut.Junk)
            {
                for (int i = 1; i <= 4; i++)
                {
                    float fv = i / 5f, w = SailWidth(wTop, wBot, fv, cut);
                    var b = Part(PrimitiveType.Cylinder, Vector3.zero, Vector3.zero, new Vector3(0.14f, w * 0.5f, 0.14f), darkMat, "Batten");
                    b.transform.SetParent(sail, false);
                    b.transform.localPosition = new Vector3(0f, -fv * h, SailBulge(0f, -fv * h, wTop, wBot, h, billow) * 0.7f + 0.05f);
                    b.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
            }
            else if (cut == SailCut.Wing)
            {
                // Finger bones from the top centre down to the points between the scallops.
                for (int i = 0; i <= 4; i++)
                {
                    float fu = i / 4f;
                    float w = SailWidth(wTop, wBot, 1f, cut);
                    var end = new Vector3((fu - 0.5f) * w, -h, 0f);
                    var start = new Vector3((fu - 0.5f) * wTop * 0.3f, 0f, 0f);
                    var mid = (start + end) * 0.5f;
                    mid.z = SailBulge(mid.x, mid.y, wTop, wBot, h, billow) + 0.06f;
                    var d = end - start;
                    var rib = Part(PrimitiveType.Cylinder, Vector3.zero, Vector3.zero, new Vector3(0.18f, d.magnitude * 0.5f, 0.18f), darkMat, "Wing Bone");
                    rib.transform.SetParent(sail, false);
                    rib.transform.localPosition = mid;
                    rib.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d);
                }
            }
        }

        static float SailWidth(float wTop, float wBot, float fv, SailCut cut) => cut switch
        {
            SailCut.Lateen => Mathf.Lerp(wTop, wTop * 0.06f, Mathf.Pow(fv, 0.85f)),
            SailCut.Fin => Mathf.Lerp(wBot * 0.05f, wBot, Mathf.Pow(fv, 0.75f)),
            SailCut.Junk => Mathf.Lerp(wTop, wBot, Mathf.Sqrt(fv)),
            _ => Mathf.Lerp(wTop, wBot, fv),
        };

        /// <summary>How far forward the unscaled sail surface bulges at a point (matches <see cref="SailMesh"/>).</summary>
        static float SailBulge(float x, float y, float wTop, float wBot, float h, float billow)
        {
            float fv = Mathf.Clamp01(-y / h);
            float fu = Mathf.Clamp01(x / Mathf.Lerp(wTop, wBot, fv) + 0.5f);
            return billow * Mathf.Sin(fu * Mathf.PI) * (0.35f + 0.65f * Mathf.Sin(fv * Mathf.PI));
        }

        /// <summary>
        /// Paints the navy emblem on a sail: the flat kit shape is bent over the billow on both faces
        /// and parented to the sail, so it furls and swells with it.
        /// </summary>
        void AddEmblem(Transform sail, float wTop, float wBot, float h, float billow) => AddEmblem(sail, wTop, wBot, h, billow, 0.5f, 1f);

        /// <summary><paramref name="yFrac"/>: how far down the sail the emblem's centre sits; <paramref name="sizeMul"/> scales it.</summary>
        void AddEmblem(Transform sail, float wTop, float wBot, float h, float billow, float yFrac, float sizeMul)
        {
            if (string.IsNullOrEmpty(emblem)) return;
            Mesh src;
            string[] slots;
            if (ShipKit.TryGet("Emblem" + emblem, out var p) && p.Mesh.isReadable) { src = p.Mesh; slots = p.Slots; }
            else if (!ProcEmblems.TryGet(emblem, out src, out slots)) return;
            var sv = src.vertices;
            float size = Mathf.Min(wBot * 0.55f, h * 0.95f) * sizeMul;
            var emblemMat = ShipMaterials.Lit(emblemColor, 0.05f, true);
            for (int s = 0; s < src.subMeshCount && s < slots.Length; s++)
            {
                string slot = slots[s];
                // Each layer stands a little further off the cloth so they never fight for the same pixels.
                float lift = slot == "sail" ? 0.1f : slot == "emblem2" ? 0.14f : 0.06f;
                var tris = src.GetTriangles(s);
                foreach (float side in new[] { 1f, -1f })
                {
                    var verts = new List<Vector3>();
                    var map = new Dictionary<int, int>();
                    var list = new List<int>(tris.Length);
                    for (int i = 0; i < tris.Length; i += 3)
                        for (int k = 0; k < 3; k++)
                        {
                            // The back face is wound the other way so it faces out of the back of the sail.
                            int t = tris[i + (side > 0f ? k : 2 - k)];
                            if (!map.TryGetValue(t, out int ni))
                            {
                                float x = sv[t].x * size, y = -h * yFrac + sv[t].y * size;
                                ni = verts.Count;
                                verts.Add(new Vector3(x, y, SailBulge(x, y, wTop, wBot, h, billow)));
                                map[t] = ni;
                            }
                            list.Add(ni);
                        }
                    var mesh = Own(new Mesh { name = "Emblem " + emblem });
                    mesh.SetVertices(verts);
                    mesh.SetTriangles(list, 0);
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                    var go = new GameObject("Emblem");
                    go.transform.SetParent(sail, false);
                    go.transform.localPosition = new Vector3(0f, 0f, side * lift);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = slot == "sail" ? sailMat : emblemMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    EmblemLayers.Add((go.transform, side * lift));
                }
            }
        }

        static Mesh SailMesh(float wTop, float wBot, float h, float billow) => SailMesh(wTop, wBot, h, billow, SailCut.Square);

        static Mesh SailMesh(float wTop, float wBot, float h, float billow, SailCut cut)
        {
            const int nx = 12, ny = 10;
            var v = new Vector3[(nx + 1) * (ny + 1)];
            var uv = new Vector2[v.Length];
            for (int j = 0; j <= ny; j++)
            {
                float fv = j / (float)ny;
                float w = SailWidth(wTop, wBot, fv, cut);
                // Triangles lean: a lateen's point trails aft, a fin's tip sweeps back.
                float xoff = cut == SailCut.Lateen ? Mathf.Lerp(0f, -wTop * 0.42f, fv)
                    : cut == SailCut.Fin ? Mathf.Lerp(-wBot * 0.38f, 0f, fv) : 0f;
                for (int i = 0; i <= nx; i++)
                {
                    float fu = i / (float)nx;
                    float y = -fv * h;
                    switch (cut)
                    {
                        case SailCut.Wing:
                            // Scalloped lower edge between the finger bones.
                            y = -fv * h * (1f - 0.24f * Mathf.Abs(Mathf.Sin(fu * Mathf.PI * 4f)) * fv * fv * fv);
                            break;
                        case SailCut.Feather:
                            // Arched head and a rounded foot.
                            y += 0.12f * h * Mathf.Sin(fu * Mathf.PI) * (1f - fv);
                            y *= 1f - 0.16f * (1f - Mathf.Sin(fu * Mathf.PI)) * fv * fv;
                            break;
                        case SailCut.Junk:
                            y += 0.08f * h * Mathf.Sin(fu * Mathf.PI) * (1f - fv);
                            break;
                        case SailCut.Tattered:
                        {
                            // Torn foot: a fixed ragged pattern (no randomness, so every machine matches).
                            float rag = 0.5f + 0.5f * Mathf.Sin(fu * 37.3f + 1.7f) * Mathf.Sin(fu * 13.1f);
                            y *= 1f - 0.28f * rag * fv * fv * fv * fv;
                            break;
                        }
                    }
                    float z = billow * Mathf.Sin(fu * Mathf.PI) * (0.35f + 0.65f * Mathf.Sin(fv * Mathf.PI));
                    v[j * (nx + 1) + i] = new Vector3((fu - 0.5f) * w + xoff, y, z);
                    uv[j * (nx + 1) + i] = new Vector2(fu, 1f - fv);
                }
            }
            var t = new List<int>();
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, b = a + nx + 1;
                    t.Add(a); t.Add(a + 1); t.Add(b + 1);
                    t.Add(a); t.Add(b + 1); t.Add(b);
                }
            var m = Own(new Mesh { name = "Sail " + cut });
            m.vertices = v;
            m.uv = uv;
            m.triangles = t.ToArray();
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ---------- mesh helpers ----------

        Mesh Loft(int sections, int rows, float znMin, float znMax, System.Func<float, float, Vector2> profile)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? 1f : -1f;
                int b = v.Count;
                for (int s = 0; s <= sections; s++)
                {
                    float zn = Mathf.Lerp(znMin, znMax, s / (float)sections);
                    float z = ZOf(zn);
                    float arc = 0f;
                    Vector2 prev = profile(zn, 0f);
                    for (int r = 0; r <= rows; r++)
                    {
                        Vector2 p = profile(zn, r / (float)rows);
                        arc += (p - prev).magnitude;
                        prev = p;
                        v.Add(new Vector3(p.x * sx, p.y, z));
                        uv.Add(new Vector2(z * UV, (Sheer(zn) - arc) * UV));
                    }
                }
                for (int s = 0; s < sections; s++)
                    for (int r = 0; r < rows; r++)
                    {
                        int a = b + s * (rows + 1) + r, bb = a + rows + 1, c = a + 1, d = bb + 1;
                        if (side == 0) { t.Add(a); t.Add(bb); t.Add(d); t.Add(a); t.Add(d); t.Add(c); }
                        else { t.Add(a); t.Add(d); t.Add(bb); t.Add(a); t.Add(c); t.Add(d); }
                    }
            }
            var m = Own(new Mesh { name = "Loft" });
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        Mesh TransomMesh()
        {
            const int rows = 14;
            var v = new List<Vector3>();
            var t = new List<int>();
            float z = ZOf(-1f);
            v.Add(new Vector3(0f, (Sheer(-1f) + Keel(-1f)) * 0.5f, z));
            for (int r = 0; r <= rows; r++) { var p = HullPoint(-1f, r / (float)rows); v.Add(new Vector3(p.x, p.y, z)); }
            for (int r = 0; r <= rows; r++) { var p = HullPoint(-1f, r / (float)rows); v.Add(new Vector3(-p.x, p.y, z)); }
            int right = 1, left = rows + 2;
            for (int r = 0; r < rows; r++)
            {
                t.Add(0); t.Add(right + r); t.Add(right + r + 1);
                t.Add(0); t.Add(left + r + 1); t.Add(left + r);
            }
            t.Add(0); t.Add(left); t.Add(right);
            var m = Own(new Mesh { name = "Transom" });
            m.SetVertices(v);
            var tuv = new List<Vector2>(v.Count);
            foreach (var p in v) tuv.Add(new Vector2(p.x * UV, p.y * UV));
            m.SetUVs(0, tuv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            return m;
        }

        Mesh DeckMesh()
        {
            const int sections = 32;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int s = 0; s <= sections; s++)
            {
                float zn = Mathf.Lerp(-0.99f, 0.97f, s / (float)sections);
                float y = DeckY(zn);
                float w = ProfileX(zn, y) * 0.99f;
                v.Add(new Vector3(-w, y, ZOf(zn)));
                v.Add(new Vector3(w, y, ZOf(zn)));
            }
            for (int s = 0; s < sections; s++)
            {
                int l0 = s * 2, r0 = l0 + 1, l1 = l0 + 2, r1 = l0 + 3;
                t.Add(l0); t.Add(l1); t.Add(r1);
                t.Add(l0); t.Add(r1); t.Add(r0);
            }
            var m = Own(new Mesh { name = "Deck" });
            m.SetVertices(v);
            var duv = new List<Vector2>(v.Count);
            foreach (var p in v) duv.Add(new Vector2(p.z * UV, p.x * UV));   // planks run fore and aft
            m.SetUVs(0, duv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            return m;
        }

        void AddMesh(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        GameObject Part(PrimitiveType type, Vector3 localPos, Vector3 euler, Vector3 scale, Material mat, string name)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
            go.transform.SetParent(root, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        void Rail(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            if (ShipKit.TryGet("Baluster", out _))
            {
                // Turned posts under a cap rail.
                int posts = Mathf.Max(2, Mathf.RoundToInt(d.magnitude / 0.9f) + 1);
                for (int i = 0; i < posts; i++)
                    Kit("Baluster", Vector3.Lerp(a, b, i / (posts - 1f)), Quaternion.identity, Vector3.one, "Baluster");
                var cap = Part(PrimitiveType.Cube, (a + b) * 0.5f + Vector3.up * 0.88f, Vector3.zero, new Vector3(0.16f, 0.1f, d.magnitude + 0.1f), trimMat, "Rail");
                cap.transform.localRotation = Quaternion.LookRotation(d.normalized);
                return;
            }
            Vector3 mid = (a + b) * 0.5f + Vector3.up * 0.45f;
            var go = Part(PrimitiveType.Cube, mid, Vector3.zero, new Vector3(0.15f, 0.9f, d.magnitude), trimMat, "Rail");
            go.transform.localRotation = Quaternion.LookRotation(d.normalized);
        }

        /// <summary>Places a modelled part from <see cref="ShipKit"/>, painted in this ship's colours. Null if the kit lacks it.</summary>
        GameObject Kit(string piece, Vector3 localPos, Quaternion localRot, Vector3 scale, string name, Transform parent = null)
            => ShipKit.Spawn(piece, parent != null ? parent : root, localPos, localRot, scale, Slot, name);

        Material Slot(string slot) => slot switch
        {
            "trim" => trimMat,
            "deck" => deckMat,
            "wood" => woodMat,
            "iron" => ironMat,
            "dark" => darkMat,
            "glow" => glowMat,
            "coat" => coatMat,
            "skin" => skinMat,
            "shirt" => shirtMat,
            "rope" => ropeMat,
            "sail" => sailMat,
            _ => hullMat,
        };

        void Rope(Vector3 a, Vector3 b)
        {
            // A thin box rather than a LineRenderer: it merges with the rest of the rigging into one draw call.
            Vector3 d = b - a;
            if (d.sqrMagnitude < 1e-4f) return;
            var go = Part(PrimitiveType.Cube, (a + b) * 0.5f, Vector3.zero, new Vector3(0.06f, 0.06f, d.magnitude), ropeMat, "Rope");
            go.transform.localRotation = Quaternion.LookRotation(d);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Gun muzzles and drop points hang off the ship itself, not the model root: Rebuild clears them.
        readonly List<Transform> mounts = new();

        Transform Mount(string name, Vector3 localPos, Quaternion localRot)
        {
            var t = new GameObject(name).transform;
            mounts.Add(t);
            t.SetParent(transform, false);
            t.localPosition = localPos;
            t.localRotation = localRot;
            return t;
        }
    }

    /// <summary>Tiny flutter for the masthead flag.</summary>
    public class FlagWave : MonoBehaviour
    {
        Quaternion baseRot;
        float seed;
        void Start() { baseRot = transform.localRotation; seed = Random.value * 10f; }
        void Update()
        {
            float t = Time.time * 3f + seed;
            transform.localRotation = baseRot * Quaternion.Euler(0f, Mathf.Sin(t) * 12f + Mathf.Sin(t * 2.3f) * 5f, 0f);
        }
    }
}
