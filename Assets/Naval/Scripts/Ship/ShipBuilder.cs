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

        [Header("Rig")]
        [Range(1, 3)] public int mastCount = 3;
        public float mastHeight = 24f;
        [Tooltip("Height above the deck where the lowest sails end. Above the camera's eye line so the view ahead stays clear.")]
        public float sailClearance = 10f;

        [Header("Armament")]
        public int cannonsPerSide = 7;
        public bool chaseCannons = true;
        public bool swivelGuns = true;
        public bool mortar = true;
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

        public readonly List<Transform> LeftCannons = new();
        public readonly List<Transform> RightCannons = new();
        public readonly List<Transform> ChaseCannons = new();
        public readonly List<Transform> Swivels = new();
        public readonly List<Transform> Sails = new();
        public Transform Mortar { get; private set; }
        public Transform BowPoint { get; private set; }
        public Transform Captain { get; private set; }
        public Transform Wheel { get; private set; }
        public Quaternion WheelBaseRotation { get; private set; }
        public bool IsBuilt { get; private set; }

        /// <summary>Raised after <see cref="Rebuild"/> replaces the ship's model (hull upgrades).</summary>
        public event System.Action Rebuilt;

        Transform root;
        Material hullMat, trimMat, deckMat, ironMat, sailMat, ropeMat, darkMat, woodMat;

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
            foreach (var c in GetComponents<BoxCollider>()) Destroy(c);
            if (BowPoint) Destroy(BowPoint.gameObject);
            var ramCol = transform.Find("Ram Collider");
            if (ramCol) Destroy(ramCol.gameObject);
            LeftCannons.Clear(); RightCannons.Clear(); ChaseCannons.Clear(); Swivels.Clear(); Sails.Clear();
            Mortar = null; Captain = null; Wheel = null;
            IsBuilt = false;
            EnsureBuilt();
            Rebuilt?.Invoke();
        }

        // ---------- hull shape ----------

        public float HalfWidth(float zn)
        {
            float w = zn >= 0f ? 1f - Mathf.Pow(zn, 2.2f) : 1f - 0.4f * Mathf.Pow(-zn, 4f);
            return Mathf.Max(0.03f, w) * beam * 0.5f;
        }

        public float Sheer(float zn) => freeboard + 0.8f * zn * zn + (zn > 0f ? 0.5f * zn * zn * zn : 0f);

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
            float x = HalfWidth(zn) * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(th)), 0.55f);
            float y = Mathf.Lerp(Sheer(zn), Keel(zn), Mathf.Pow(Mathf.Clamp01(Mathf.Sin(th)), 1.6f));
            return new Vector2(x, y);
        }

        /// <summary>Half-width of the hull surface at height y for section zn.</summary>
        public float ProfileX(float zn, float y)
        {
            float top = Sheer(zn), keel = Keel(zn);
            float f = Mathf.Clamp01((top - y) / (top - keel));
            float th = Mathf.Asin(Mathf.Pow(f, 1f / 1.6f));
            return HalfWidth(zn) * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(th)), 0.55f);
        }

        // ---------- build ----------

        void Build()
        {
            hullMat = ShipMaterials.Lit(hullColor, 0.25f, true);
            trimMat = ShipMaterials.Lit(trimColor, 0.3f, true);
            deckMat = ShipMaterials.Lit(deckColor, 0.15f, true);
            woodMat = ShipMaterials.Lit(hullColor * 1.4f, 0.2f);
            ironMat = ShipMaterials.Lit(new Color(0.08f, 0.08f, 0.09f), 0.55f);
            darkMat = ShipMaterials.Lit(new Color(0.03f, 0.025f, 0.02f), 0.1f);
            sailMat = ShipMaterials.Lit(sailColor, 0.05f, true);
            ropeMat = ShipMaterials.Lit(new Color(0.12f, 0.09f, 0.06f), 0.1f);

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

            // One box collider for the whole hull: used by cannonballs, rams and ship-to-ship contact.
            var box = gameObject.AddComponent<BoxCollider>();
            // Reaches up past the castles so shots that clip the upper works still count.
            float top = freeboard + 3.5f;
            box.center = new Vector3(0f, (top - draft) * 0.5f, 0f);
            box.size = new Vector3(beam * 0.95f, top + draft, length * 0.95f);

            BowPoint = new GameObject("Bow Point").transform;
            BowPoint.SetParent(transform, false);
            BowPoint.localPosition = new Vector3(0f, 0.3f, length * 0.5f - 1.5f);
        }

        void BuildCastles()
        {
            // Stern castle
            float zA = ZOf(-1f) + 0.2f, zB = ZOf(-0.6f);
            float baseY = DeckY(-0.6f);
            float h = 2.3f + (DeckY(-1f) - baseY);
            float w = ProfileX(-0.8f, DeckY(-0.8f)) * 2f * 0.98f;
            float cz = (zA + zB) * 0.5f, len = zB - zA;
            float topY = baseY + h;
            Part(PrimitiveType.Cube, new Vector3(0f, baseY + h * 0.5f, cz), Vector3.zero, new Vector3(w, h, len), hullMat, "Stern Castle");
            Part(PrimitiveType.Cube, new Vector3(0f, topY + 0.03f, cz), Vector3.zero, new Vector3(w * 0.97f, 0.08f, len * 0.97f), deckMat, "Quarterdeck");
            Rail(new Vector3(-w * 0.5f, topY, zA), new Vector3(-w * 0.5f, topY, zB));
            Rail(new Vector3(w * 0.5f, topY, zA), new Vector3(w * 0.5f, topY, zB));
            Rail(new Vector3(-w * 0.5f, topY, zA), new Vector3(w * 0.5f, topY, zA));
            Part(PrimitiveType.Cube, new Vector3(0f, baseY + h * 0.55f, zB + 0.02f), Vector3.zero, new Vector3(w * 0.9f, 0.18f, 0.1f), trimMat, "Castle Trim");

            // Stern windows and lanterns
            var glow = ShipMaterials.Emissive(new Color(1f, 0.72f, 0.35f), 2.2f);
            for (int i = -2; i <= 2; i++)
                Part(PrimitiveType.Cube, new Vector3(i * w * 0.17f, topY - 1.0f, zA - 0.06f), Vector3.zero, new Vector3(w * 0.1f, 0.7f, 0.06f), glow, "Stern Window");
            foreach (float s in new[] { -1f, 1f })
                Part(PrimitiveType.Sphere, new Vector3(s * w * 0.4f, topY + 1.1f, zA - 0.3f), Vector3.zero, Vector3.one * 0.45f, glow, "Lantern");

            // Helm
            var wheelPos = new Vector3(0f, topY + 1.15f, zB - 1.2f);
            Part(PrimitiveType.Cube, new Vector3(0f, topY + 0.55f, zB - 1.05f), Vector3.zero, new Vector3(0.35f, 1.1f, 0.35f), woodMat, "Wheel Pedestal");
            var wheel = Part(PrimitiveType.Cylinder, wheelPos, new Vector3(90f, 0f, 0f), new Vector3(1.3f, 0.06f, 1.3f), woodMat, "Wheel");
            for (int i = 0; i < 4; i++)
            {
                var spoke = Part(PrimitiveType.Cube, Vector3.zero, Vector3.zero, new Vector3(1.9f, 0.08f, 0.08f), trimMat, "Spoke");
                spoke.transform.SetParent(wheel.transform, true);
                spoke.transform.localPosition = Vector3.zero;
                spoke.transform.localRotation = Quaternion.Euler(0f, i * 45f, 0f);
            }
            Wheel = wheel.transform;
            WheelBaseRotation = Wheel.localRotation;
            if (captain) BuildCaptain(new Vector3(0f, topY + 0.05f, zB - 2.05f));

            // Forecastle
            float fA = ZOf(0.5f), fB = ZOf(0.78f);
            float fBase = DeckY(0.5f);
            float fh = 1.3f + (DeckY(0.78f) - fBase);
            float fw = ProfileX(0.78f, DeckY(0.78f)) * 2f * 0.98f;
            float fTop = fBase + fh;
            Part(PrimitiveType.Cube, new Vector3(0f, fBase + fh * 0.5f, (fA + fB) * 0.5f), Vector3.zero, new Vector3(fw, fh, fB - fA), hullMat, "Forecastle");
            Part(PrimitiveType.Cube, new Vector3(0f, fTop + 0.03f, (fA + fB) * 0.5f), Vector3.zero, new Vector3(fw * 0.97f, 0.08f, (fB - fA) * 0.97f), deckMat, "Foredeck");
            Rail(new Vector3(-fw * 0.5f, fTop, fA), new Vector3(fw * 0.5f, fTop, fA));

            if (chaseCannons)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    var pos = new Vector3(s * fw * 0.22f, fTop + 0.4f, fB - 0.4f);
                    Part(PrimitiveType.Cylinder, pos, new Vector3(90f, 0f, 0f), new Vector3(0.48f, 0.95f, 0.48f), ironMat, "Chase Cannon");
                    Part(PrimitiveType.Cube, pos + new Vector3(0f, -0.3f, -0.3f), Vector3.zero, new Vector3(0.9f, 0.4f, 1.2f), woodMat, "Chase Carriage");
                    ChaseCannons.Add(Mount("Chase Muzzle", pos + Vector3.forward * 1.0f, Quaternion.identity));
                }
            }

            if (swivelGuns)
            {
                AddSwivel(new Vector3(-w * 0.48f, topY, zA + 0.5f), Quaternion.Euler(0f, -120f, 0f));
                AddSwivel(new Vector3(w * 0.48f, topY, zA + 0.5f), Quaternion.Euler(0f, 120f, 0f));
                AddSwivel(new Vector3(-fw * 0.48f, fTop, fA + 0.6f), Quaternion.Euler(0f, -60f, 0f));
                AddSwivel(new Vector3(fw * 0.48f, fTop, fA + 0.6f), Quaternion.Euler(0f, 60f, 0f));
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
            Part(PrimitiveType.Cylinder, new Vector3(0f, y, cz), new Vector3(90f, 0f, 0f), new Vector3(1.15f, logLen * 0.5f, 1.15f), logMat, "Ram Log");
            Part(PrimitiveType.Sphere, new Vector3(0f, y, tipZ), Vector3.zero, new Vector3(1.35f, 1.35f, 2.4f), ironMat, "Ram Head");
            for (int i = 0; i < 3; i++)
                Part(PrimitiveType.Cylinder, new Vector3(0f, y, tipZ - 1.6f - i * 1.5f), new Vector3(90f, 0f, 0f), new Vector3(1.28f, 0.12f, 1.28f), ironMat, "Ram Band");
            // Brace from the stem down to the log.
            Part(PrimitiveType.Cube, new Vector3(0f, (y + Sheer(1f)) * 0.5f - 0.3f, ZOf(0.97f) + 0.6f), new Vector3(-35f, 0f, 0f), new Vector3(0.5f, Sheer(1f) - y + 0.6f, 0.5f), logMat, "Ram Brace");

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

            var coat = ShipMaterials.Lit(coatColor, 0.25f);
            var dark = ShipMaterials.Lit(new Color(0.06f, 0.05f, 0.05f), 0.3f);
            var skin = ShipMaterials.Lit(new Color(0.78f, 0.58f, 0.44f), 0.3f);
            var shirt = ShipMaterials.Lit(new Color(0.85f, 0.82f, 0.75f), 0.1f);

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

        void AddSwivel(Vector3 railPos, Quaternion facing)
        {
            Part(PrimitiveType.Cylinder, railPos + Vector3.up * 0.4f, Vector3.zero, new Vector3(0.1f, 0.4f, 0.1f), ironMat, "Swivel Post");
            var gunPos = railPos + Vector3.up * 0.85f;
            var g = Part(PrimitiveType.Cylinder, gunPos, Vector3.zero, new Vector3(0.2f, 0.5f, 0.2f), ironMat, "Swivel Gun");
            g.transform.localRotation = facing * Quaternion.Euler(90f, 0f, 0f);
            Swivels.Add(Mount("Swivel Muzzle", gunPos + facing * Vector3.forward * 0.55f, facing));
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
                    Part(PrimitiveType.Cube, new Vector3(s * (x + 0.03f), y, z), Vector3.zero, new Vector3(0.12f, 0.62f, 0.75f), darkMat, "Gunport");
                    float yl = y - 1.25f;
                    Part(PrimitiveType.Cube, new Vector3(s * (ProfileX(zn, yl) + 0.03f), yl, z), Vector3.zero, new Vector3(0.1f, 0.55f, 0.65f), darkMat, "Lower Gunport");
                    Part(PrimitiveType.Cylinder, new Vector3(s * (x - 0.15f), y, z), new Vector3(0f, 0f, 90f), new Vector3(0.42f, 0.85f, 0.42f), ironMat, "Cannon");
                    Part(PrimitiveType.Cube, new Vector3(s * (x - 0.95f), y - 0.32f, z), Vector3.zero, new Vector3(1.1f, 0.35f, 0.8f), woodMat, "Carriage");
                    var muzzle = Mount("Cannon Muzzle", new Vector3(s * (x + 0.75f), y, z), Quaternion.LookRotation(Vector3.right * s));
                    (s > 0f ? RightCannons : LeftCannons).Add(muzzle);
                }
            }

            if (mortar)
            {
                float zn = -0.25f;
                var basePos = new Vector3(0f, DeckY(zn), ZOf(zn));
                Part(PrimitiveType.Cube, basePos + Vector3.up * 0.3f, Vector3.zero, new Vector3(1.8f, 0.6f, 1.8f), woodMat, "Mortar Bed");
                Part(PrimitiveType.Cylinder, basePos + new Vector3(0f, 1.05f, -0.2f), new Vector3(-20f, 0f, 0f), new Vector3(1.1f, 0.55f, 1.1f), ironMat, "Mortar");
                Mortar = Mount("Mortar Muzzle", basePos + new Vector3(0f, 1.7f, 0f), Quaternion.Euler(-70f, 0f, 0f));
            }
        }

        void BuildRig()
        {
            float[] mastZn = mastCount switch
            {
                1 => new[] { 0.05f },
                2 => new[] { 0.35f, -0.3f },
                _ => new[] { 0.42f, 0.02f, -0.48f },
            };
            float[] mastScale = mastCount switch
            {
                1 => new[] { 1f },
                2 => new[] { 0.92f, 1f },
                _ => new[] { 0.88f, 1f, 0.74f },
            };

            Vector3 foreTop = Vector3.zero;
            for (int m = 0; m < mastZn.Length; m++)
            {
                float zn = mastZn[m];
                float deck = DeckY(zn);
                float h = mastHeight * mastScale[m];
                float z = ZOf(zn);
                Part(PrimitiveType.Cylinder, new Vector3(0f, deck + h * 0.5f, z), Vector3.zero, new Vector3(0.6f, h * 0.5f, 0.6f), woodMat, "Mast");

                // Sails hang high, starting above the camera's eye line, so you can see where you're going.
                float bottomY = deck + Mathf.Min(sailClearance, h * 0.55f);
                float upY = deck + h * 0.94f;
                float lowY = (bottomY + upY) * 0.5f;
                float topsY = lowY + 0.3f;
                float lowW = beam * 1.75f * mastScale[m], upW = beam * 1.3f * mastScale[m];
                Part(PrimitiveType.Cylinder, new Vector3(0f, lowY, z + 0.35f), new Vector3(0f, 0f, 90f), new Vector3(0.3f, lowW * 0.5f, 0.3f), woodMat, "Yard");
                Part(PrimitiveType.Cylinder, new Vector3(0f, upY, z + 0.35f), new Vector3(0f, 0f, 90f), new Vector3(0.24f, upW * 0.5f, 0.24f), woodMat, "Yard");
                Part(PrimitiveType.Cylinder, new Vector3(0f, topsY, z), Vector3.zero, new Vector3(1.9f, 0.25f, 1.9f), woodMat, "Top");

                AddSail(new Vector3(0f, lowY - 0.15f, z + 0.5f), lowW * 0.92f, lowW * 1.0f, lowY - bottomY, 1.6f);
                AddSail(new Vector3(0f, upY - 0.15f, z + 0.5f), upW * 0.9f, lowW * 0.88f, upY - lowY - 0.6f, 1.1f);

                // Shrouds
                float sideW = ProfileX(zn, DeckY(zn)) + 0.1f;
                foreach (float s in new[] { -1f, 1f })
                    for (int k = -1; k <= 1; k++)
                        Rope(new Vector3(0f, topsY, z), new Vector3(s * sideW, Sheer(zn), z + k * 1.1f - 1.2f));
                Rope(new Vector3(0f, deck + h, z), new Vector3(0f, Sheer(-1f), ZOf(-0.98f)));

                if (m == 0) foreTop = new Vector3(0f, deck + h * 0.86f, z);
                if (m == Mathf.Min(1, mastZn.Length - 1))
                {
                    var flag = Part(PrimitiveType.Cube, new Vector3(0f, deck + h + 0.9f, z - 1.3f), Vector3.zero, new Vector3(0.04f, 1.4f, 2.6f), ShipMaterials.Lit(flagColor, 0.1f, true), "Flag");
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

        void AddSail(Vector3 topCenter, float wTop, float wBot, float height, float billow)
        {
            var pivot = new GameObject("Sail").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = topCenter;
            var mf = pivot.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = SailMesh(wTop, wBot, Mathf.Max(1f, height), billow);
            pivot.gameObject.AddComponent<MeshRenderer>().sharedMaterial = sailMat;
            Sails.Add(pivot);
        }

        static Mesh SailMesh(float wTop, float wBot, float h, float billow)
        {
            const int nx = 10, ny = 8;
            var v = new Vector3[(nx + 1) * (ny + 1)];
            for (int j = 0; j <= ny; j++)
            {
                float fv = j / (float)ny;
                float w = Mathf.Lerp(wTop, wBot, fv);
                for (int i = 0; i <= nx; i++)
                {
                    float fu = i / (float)nx;
                    float z = billow * Mathf.Sin(fu * Mathf.PI) * (0.35f + 0.65f * Mathf.Sin(fv * Mathf.PI));
                    v[j * (nx + 1) + i] = new Vector3((fu - 0.5f) * w, -fv * h, z);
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
            var m = new Mesh { name = "Sail" };
            m.vertices = v;
            m.triangles = t.ToArray();
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ---------- mesh helpers ----------

        Mesh Loft(int sections, int rows, float znMin, float znMax, System.Func<float, float, Vector2> profile)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? 1f : -1f;
                int b = v.Count;
                for (int s = 0; s <= sections; s++)
                {
                    float zn = Mathf.Lerp(znMin, znMax, s / (float)sections);
                    float z = ZOf(zn);
                    for (int r = 0; r <= rows; r++)
                    {
                        Vector2 p = profile(zn, r / (float)rows);
                        v.Add(new Vector3(p.x * sx, p.y, z));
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
            var m = new Mesh { name = "Loft" };
            m.SetVertices(v);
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
            var m = new Mesh { name = "Transom" };
            m.SetVertices(v);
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
            var m = new Mesh { name = "Deck" };
            m.SetVertices(v);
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
            Vector3 mid = (a + b) * 0.5f + Vector3.up * 0.45f;
            Vector3 d = b - a;
            var go = Part(PrimitiveType.Cube, mid, Vector3.zero, new Vector3(0.15f, 0.9f, d.magnitude), trimMat, "Rail");
            go.transform.localRotation = Quaternion.LookRotation(d.normalized);
        }

        void Rope(Vector3 a, Vector3 b)
        {
            var go = new GameObject("Rope");
            go.transform.SetParent(root, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = 2;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            lr.startWidth = lr.endWidth = 0.06f;
            lr.sharedMaterial = ropeMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Transform Mount(string name, Vector3 localPos, Quaternion localRot)
        {
            var t = new GameObject(name).transform;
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
