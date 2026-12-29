using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Battle damage you can see. A ship's look steps through four stages as its hull is lost, and back again
    /// when it is repaired:
    ///   1 (25% lost): shot holes punched through the planking, splinters sticking out, scorched hull, a holed sail or two.
    ///   2 (50% lost): more holes, sails torn, stern rail broken, thin smoke, sooty timber, the start of a lean.
    ///   3 (75% lost): the fore topmast snaps (upper yard, top sail and stays gone, a broken spar on deck), holes in
    ///                 the deck, sails in tatters, thick smoke, a clear lean, low in the water, planks adrift astern.
    ///   4 (90% lost): a second topmast gone, sails shredded to strips, charred hull, black smoke, fires on deck, a
    ///                 heavy lean with the deck near the water.
    /// Driven only by <see cref="Health.Normalized"/>, which every machine has (clients are told it by the host),
    /// so co-op players all see the same stage. The holes are placed from a seed made of the hull's own
    /// measurements, so they land in the same places on every machine too.
    ///
    /// Cost: one float compare per ship per frame. Everything is built the first time a stage is reached:
    /// one small overlay mesh per stage, one copy of each merged hull mesh (its triangles and a few vertices
    /// are rewritten at stages 2 to 4), and a holed copy of each sail. Nothing is allocated per frame. The darkened
    /// timber materials are shared by every ship.
    /// The lean and the settling move only the look: guns, colliders and steering hang off the ship itself.
    /// The meshes are owned by the ship (<see cref="MeshOwner"/>), so they go with it or with a hull rebuild.
    /// </summary>
    public class ShipDamageVisuals : MonoBehaviour
    {
        /// <summary>Health fraction at or below which each stage starts (index = stage).</summary>
        static readonly float[] Threshold = { 1.01f, 0.75f, 0.5f, 0.25f, 0.1f };
        /// <summary>Repairs must climb this far past a line before the ship looks better (no flicker while regenerating).</summary>
        const float Hysteresis = 0.03f;
        /// <summary>Shot holes per stage (cumulative) and deck scorch marks per stage.</summary>
        static readonly int[] HoleCount = { 0, 5, 9, 14, 20 };
        static readonly int[] DeckScorchCount = { 0, 2, 3, 5, 7 };

        ShipBuilder builder;
        Health health;
        MeshOwner owner;
        Transform root;
        bool disabled, smokeAllowed = true;
        int stage, shownStage = -1;

        // ---- overlay (holes, scorch, splinters, broken spar) ----
        GameObject overlay;
        MeshFilter overlayFilter;
        readonly Mesh[] overlayMeshes = new Mesh[5];

        // ---- merged hull meshes (rails break, topmasts snap) ----
        class MergedPart
        {
            public MeshFilter filter;
            public Mesh original, variant;
            public Vector3[] verts, work;
            public int[][] tris;
            public bool[] above, drop;
        }
        readonly List<MergedPart> merged = new();
        static readonly List<int> triBuf = new();

        // ---- sails ----
        class SailPart
        {
            public MeshFilter filter;
            public GameObject go;
            public Vector3 pivot;
            public Mesh original;
            public readonly Mesh[] torn = new Mesh[4];
            public Transform[] emblem;      // painted layers, taken down once the cloth behind them is in strips
            public Vector3[] emblemScale;
        }
        readonly List<SailPart> sails = new();
        readonly List<GameObject> hiddenByMast = new();   // sails and the flag a snapped topmast took down

        // ---- darkened timber ----
        class Painted
        {
            public MeshRenderer r;
            public Material[] clean;
            public readonly Material[][] dark = new Material[5][];
        }
        readonly List<Painted> painted = new();
        /// <summary>How much of its colour the timber keeps at each stage.</summary>
        static readonly float[] Shade = { 1f, 0.94f, 0.84f, 0.7f, 0.54f };
        static readonly Dictionary<(Material, int), Material> darkCache = new();
        int shadeShown;

        // ---- lean, settling, smoke, fire, wreckage ----
        Quaternion listTarget = Quaternion.identity;
        float sinkTarget;
        ParticleSystem smoke, wreckage;
        readonly List<ParticleSystem> fires = new();
        bool effectsStopped;

        int seed;
        float k;   // ship size factor (1 = the player's 34 m hull)

        /// <summary>Called by <see cref="ShipBuilder"/> at the end of every build (and rebuild).</summary>
        public static void Attach(ShipBuilder b, Transform modelRoot)
        {
            if (!b.TryGetComponent(out ShipDamageVisuals d)) d = b.gameObject.AddComponent<ShipDamageVisuals>();
            d.ModelBuilt(b, modelRoot);
        }

        static Material scorchMat, holeMat, splinterMat, emberMat;

        void ModelBuilt(ShipBuilder b, Transform modelRoot)
        {
            builder = b;
            root = modelRoot;
            owner = MeshOwner.Of(gameObject);
            // A rebuild already freed our meshes (MeshOwner.FreeAll) and destroyed the old model: start over.
            System.Array.Clear(overlayMeshes, 0, overlayMeshes.Length);
            merged.Clear();
            sails.Clear();
            hiddenByMast.Clear();
            painted.Clear();
            fires.Clear();
            smoke = wreckage = null;
            shownStage = -1;
            shadeShown = 0;
            effectsStopped = false;
            listTarget = Quaternion.identity;
            sinkTarget = 0f;

            k = Mathf.Clamp(b.length / 34f, 0.6f, 1.9f);
            seed = Hash(b.length, b.beam, b.mastCount, (int)b.sailCut, b.cannonsPerSide);

            // The overlay exists from the start (empty and switched off) so a ghost ship's tint, which runs once
            // over every renderer after the build, reaches it too.
            if (scorchMat == null)
            {
                scorchMat = ShipMaterials.Lit(new Color(0.07f, 0.05f, 0.04f), 0.05f, true);
                holeMat = ShipMaterials.Lit(new Color(0.015f, 0.012f, 0.01f), 0.0f, true);
                // Fresh-broken wood: glows a little so it still shows on the shaded side of a dark hull.
                splinterMat = new Material(ShipMaterials.Lit(new Color(0.95f, 0.76f, 0.5f), 0.1f, true)) { name = "Splintered Wood" };
                splinterMat.EnableKeyword("_EMISSION");
                splinterMat.SetColor("_EmissionColor", new Color(0.26f, 0.19f, 0.11f));
                emberMat = new Material(ShipMaterials.Lit(new Color(0.7f, 0.18f, 0.03f), 0f, true)) { name = "Hull Embers" };
                emberMat.EnableKeyword("_EMISSION");
                emberMat.SetColor("_EmissionColor", new Color(1.25f, 0.34f, 0.04f));
            }
            overlay = new GameObject("Battle Damage");
            overlay.transform.SetParent(root, false);
            overlayFilter = overlay.AddComponent<MeshFilter>();
            var r = overlay.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { scorchMat, holeMat, splinterMat, emberMat };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            overlay.SetActive(false);

            foreach (Transform c in root)
                if (c.name.StartsWith("Merged") && c.TryGetComponent(out MeshFilter mf) && mf.sharedMesh && mf.sharedMesh.isReadable)
                    merged.Add(new MergedPart { filter = mf, original = mf.sharedMesh });
            foreach (var s in b.Sails)
                if (s && s.TryGetComponent(out MeshFilter sf) && sf.sharedMesh)
                {
                    var layers = new List<Transform>();
                    foreach (var (t, _) in b.EmblemLayers) if (t && t.IsChildOf(s)) layers.Add(t);
                    sails.Add(new SailPart
                    {
                        filter = sf, go = s.gameObject, pivot = s.localPosition, original = sf.sharedMesh,
                        emblem = layers.ToArray(), emblemScale = layers.ConvertAll(t => t.localScale).ToArray(),
                    });
                }

            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == r || (b.Captain && mr.transform.IsChildOf(b.Captain))) continue;
                painted.Add(new Painted { r = mr, clean = mr.sharedMaterials });
            }

            if (health != null) Apply();   // a rebuilt hull keeps the damage it had
        }

        void Start()
        {
            health = GetComponent<Health>();
            // Not a fighting ship (a summoned ghost's look), or a sea monster whose hull is hidden under it.
            if (health == null || GetComponent<LeviathanBoss>() || GetComponent<WhaleBoss>() || GetComponent<KrakenBoss>() || GetComponent<Tortuga>())
            {
                disabled = true;
                if (overlay) Destroy(overlay);
                enabled = false;
                return;
            }
            // A ghost ship is veiled at range: smoke (a particle system, which the veil leaves alone) would give it away.
            smokeAllowed = !GetComponent<GhostVeil>();
        }

        void Update()
        {
            if (disabled || health == null || builder == null || root == null) return;
            float hp = health.IsDead ? 0f : health.Normalized;
            int s = stage;
            while (s < 4 && hp <= Threshold[s + 1]) s++;
            while (s > 0 && hp > Threshold[s] + Hysteresis) s--;
            if (s != stage) { stage = s; Apply(); }
            else if (shownStage != stage) Apply();

            // Ease into (or out of) the lean, and settle in the water.
            if (root.localRotation != listTarget)
                root.localRotation = Quaternion.RotateTowards(root.localRotation, listTarget, 2.5f * Time.deltaTime);
            var at = root.localPosition;
            if (at.y != sinkTarget)
            {
                at.y = Mathf.MoveTowards(at.y, sinkTarget, 0.25f * Time.deltaTime);
                root.localPosition = at;
            }

            // Going down: the sea puts the fires out.
            if (health.IsDead && !effectsStopped && root.position.y < OceanWaves.SeaLevel - builder.freeboard)
            {
                effectsStopped = true;
                Run(smoke, false);
                Run(wreckage, false);
                foreach (var f in fires) Run(f, false);
            }
        }

        /// <summary>Shows the current stage: overlay mesh, hull variant, sails, list and smoke.</summary>
        void Apply()
        {
            if (root == null || overlay == null) return;
            shownStage = stage;

            if (stage == 0) overlay.SetActive(false);
            else
            {
                if (overlayMeshes[stage] == null) overlayMeshes[stage] = owner.Add(BuildOverlay(stage));
                overlayFilter.sharedMesh = overlayMeshes[stage];
                overlay.SetActive(true);
            }

            foreach (var m in merged) ApplyMerged(m);
            ApplyMastObjects();
            ApplySails();

            ApplyShade();

            float side = (seed & 1) == 0 ? 1f : -1f;
            // Narrow hulls lean further before the rail goes under, so the angles suit every size.
            listTarget = stage switch
            {
                2 => Quaternion.Euler(0f, 0f, 2f * side),
                3 => Quaternion.Euler(1.5f, 0f, 5.5f * side),
                4 => Quaternion.Euler(2.5f, 0f, 9f * side),
                _ => Quaternion.identity,
            };
            sinkTarget = -builder.freeboard * stage switch { 2 => 0.06f, 3 => 0.17f, 4 => 0.3f, _ => 0f };

            if (!smokeAllowed || effectsStopped) return;
            if (stage >= 2 && smoke == null) smoke = MakeSmoke();
            if (smoke)
            {
                if (stage >= 2) SetSmoke(stage);
                Run(smoke, stage >= 2);
            }
            if (stage >= 3 && wreckage == null) wreckage = MakeWreckage();
            Run(wreckage, stage >= 3);
            if (stage >= 4 && fires.Count == 0)
            {
                // One amidships and one aft; a third forward on the long hulls.
                int n = builder.length > 30f ? 3 : 2;
                for (int i = 0; i < n; i++)
                {
                    float zn = i switch { 0 => -0.12f, 1 => -0.45f, _ => 0.3f };
                    float x = builder.beam * 0.2f * ((i & 1) == 0 ? side : -side);
                    fires.Add(FX.CreateFire(root, new Vector3(x, builder.DeckY(zn) + 0.1f, builder.ZOf(zn)), 0.75f * Mathf.Min(k, 1.4f)));
                }
            }
            foreach (var f in fires) Run(f, stage >= 4);
        }

        static void Run(ParticleSystem ps, bool on)
        {
            if (!ps) return;
            if (on) { if (!ps.isPlaying || !ps.isEmitting) ps.Play(true); }
            else ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>Soot and char: the timber darkens stage by stage (lamps keep glowing, cloth only gets a little grey).</summary>
        void ApplyShade()
        {
            // A ghost ship already wears its own tinted copies of the materials.
            if (shadeShown == stage || !smokeAllowed) return;
            shadeShown = stage;
            foreach (var p in painted)
            {
                if (!p.r) continue;
                if (stage == 0) { p.r.sharedMaterials = p.clean; continue; }
                if (p.dark[stage] == null)
                {
                    bool cloth = false;
                    foreach (var s in sails) if (s.go == p.r.gameObject) { cloth = true; break; }
                    float shade = cloth ? Mathf.Lerp(1f, Shade[stage], 0.35f) : Shade[stage];
                    var set = new Material[p.clean.Length];
                    for (int i = 0; i < set.Length; i++) set[i] = Darkened(p.clean[i], shade);
                    p.dark[stage] = set;
                }
                p.r.sharedMaterials = p.dark[stage];
            }
        }

        static Material Darkened(Material m, float shade)
        {
            if (m == null || m.IsKeywordEnabled("_EMISSION") || !m.HasProperty("_BaseColor")) return m;
            var key = (m, Mathf.RoundToInt(shade * 100f));
            if (darkCache.TryGetValue(key, out var d) && d != null) return d;
            d = new Material(m) { name = m.name + " (charred)" };
            var c = m.GetColor("_BaseColor");
            // Towards soot rather than plain dimming: the colour greys as it darkens.
            float grey = c.grayscale;
            var soot = Color.Lerp(new Color(grey, grey * 0.95f, grey * 0.9f), c, 0.35f + 0.65f * shade) * shade;
            soot.a = c.a;
            d.SetColor("_BaseColor", soot);
            d.SetColor("_Color", soot);
            darkCache[key] = d;
            return d;
        }

        // ================= snapped masts and broken rails =================

        /// <summary>Which masts have lost their topmast at a stage.</summary>
        bool MastSnapped(int m, int st)
        {
            int n = builder.Masts.Count;
            if (n == 0 || st < 3) return false;
            if (m == 0) return true;                       // the foremast goes first
            return st >= 4 && n >= 2 && m == n - 1;        // then the aftmost
        }

        /// <summary>Is a model-space point inside mast <paramref name="m"/>'s column above the break? Also gives the point in the mast's frame.</summary>
        bool InMastTop(in ShipBuilder.MastInfo mi, Vector3 p, out Vector3 q)
        {
            q = Quaternion.Inverse(mi.lean) * (p - mi.basePos);
            return q.y > mi.breakAt && Mathf.Abs(q.x) < mi.yardHalf + 0.6f && Mathf.Abs(q.z) < mi.zHalf;
        }

        /// <summary>Rail boxes broken away at a stage (model space).</summary>
        int RailBoxes(int st, Bounds[] boxes)
        {
            int n = 0;
            float len = builder.SternRailZB - builder.SternRailZA;
            if (len > 1f && st >= 2)
            {
                // The swivels sit at the castle's back corners, so the break is toward its forward end.
                float side = (seed & 2) == 0 ? 1f : -1f;
                boxes[n++] = RailBox(side, builder.SternRailHalfW, builder.SternRailY, builder.SternRailZB - len * 0.5f, builder.SternRailZB + 0.3f);
                if (st >= 4) boxes[n++] = RailBox(-side, builder.SternRailHalfW, builder.SternRailY, builder.SternRailZB - len * 0.35f, builder.SternRailZB + 0.3f);
            }
            if (st >= 3 && builder.ForeRailHalfW > 0.5f)
            {
                float side = (seed & 4) == 0 ? 1f : -1f;
                float hw = builder.ForeRailHalfW;
                var c = new Vector3(side * hw * 0.55f, builder.ForeRailY + 0.65f, builder.ForeRailZ);
                boxes[n++] = new Bounds(c, new Vector3(hw * 0.9f, 0.8f, 0.8f));
            }
            return n;
        }

        // The boxes start a little above the castle deck: a face goes if any corner is inside, so touching the deck
        // would take its planks too.
        static Bounds RailBox(float side, float halfW, float y, float z0, float z1)
            => new Bounds(new Vector3(side * halfW, y + 0.65f, (z0 + z1) * 0.5f), new Vector3(0.9f, 0.8f, z1 - z0));

        static readonly Bounds[] railBoxes = new Bounds[4];

        void ApplyMerged(MergedPart p)
        {
            if (p.filter == null) return;
            if (stage < 2) { if (p.filter.sharedMesh != p.original) p.filter.sharedMesh = p.original; return; }

            if (p.variant == null)
            {
                p.verts = p.original.vertices;
                p.work = new Vector3[p.verts.Length];
                p.above = new bool[p.verts.Length];
                p.drop = new bool[p.verts.Length];
                p.tris = new int[p.original.subMeshCount][];
                for (int s = 0; s < p.tris.Length; s++) p.tris[s] = p.original.GetTriangles(s);
                p.variant = owner.Add(Instantiate(p.original));
                p.variant.name = p.original.name + " (damaged)";
            }

            int nBoxes = RailBoxes(stage, railBoxes);
            var masts = builder.Masts;
            System.Array.Copy(p.verts, p.work, p.verts.Length);
            for (int i = 0; i < p.verts.Length; i++)
            {
                var v = p.verts[i];
                bool drop = false, above = false;
                for (int b = 0; b < nBoxes && !drop; b++) drop = railBoxes[b].Contains(v);
                for (int m = 0; m < masts.Count && !above; m++)
                {
                    if (!MastSnapped(m, stage)) continue;
                    var mi = masts[m];
                    if (InMastTop(mi, v, out var q))
                    {
                        above = true;
                        // Pulled down to the break: the mast ends in a stub and its stays end at the stub.
                        q.y = mi.breakAt;
                        p.work[i] = mi.basePos + mi.lean * q;
                    }
                }
                p.drop[i] = drop;
                p.above[i] = above;
            }

            p.variant.SetVertices(p.work);
            for (int s = 0; s < p.tris.Length; s++)
            {
                var t = p.tris[s];
                triBuf.Clear();
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2];
                    // Rails: any corner in a broken stretch takes the face. Masts: only faces wholly above the
                    // break go; faces that cross it (the mast pole, long stays) are cut short at it.
                    if (p.drop[a] || p.drop[b] || p.drop[c]) continue;
                    if (p.above[a] && p.above[b] && p.above[c]) continue;
                    triBuf.Add(a); triBuf.Add(b); triBuf.Add(c);
                }
                p.variant.SetTriangles(triBuf, s, false);
            }
            // Same bounds as the whole ship: other code reads ship size from the renderer.
            p.variant.bounds = p.original.bounds;
            if (p.filter.sharedMesh != p.variant) p.filter.sharedMesh = p.variant;
        }

        /// <summary>Hides the separate objects (upper sails, the flag) that stood on a snapped topmast.</summary>
        void ApplyMastObjects()
        {
            foreach (var go in hiddenByMast) if (go) go.SetActive(true);
            hiddenByMast.Clear();
            if (stage < 3) return;
            var masts = builder.Masts;
            foreach (Transform c in root)
            {
                if (c == overlay.transform || c.name.StartsWith("Merged") || !c.gameObject.activeSelf) continue;
                for (int m = 0; m < masts.Count; m++)
                    if (MastSnapped(m, stage) && InMastTop(masts[m], c.localPosition, out _))
                    {
                        c.gameObject.SetActive(false);
                        hiddenByMast.Add(c.gameObject);
                        break;
                    }
            }
        }

        // ================= torn sails =================

        void ApplySails()
        {
            for (int i = 0; i < sails.Count; i++)
            {
                var sp = sails[i];
                if (sp.filter == null) continue;
                int level = stage switch
                {
                    1 => i % 3 == 0 ? 1 : 0,
                    2 => i % 2 == 0 ? 2 : 1,
                    3 => i % 2 == 0 ? 3 : 2,
                    4 => 3,
                    _ => 0,
                };
                Mesh want = sp.original;
                if (level > 0)
                {
                    if (sp.torn[level] == null) sp.torn[level] = owner.Add(TearSail(sp.original, level, seed + i * 7919));
                    want = sp.torn[level];
                }
                if (sp.filter.sharedMesh != want) sp.filter.sharedMesh = want;
                // By scale: ShipController already switches the emblem renderers on and off by distance.
                for (int e = 0; e < sp.emblem.Length; e++)
                    if (sp.emblem[e]) sp.emblem[e].localScale = level >= 3 ? Vector3.zero : sp.emblemScale[e];
            }
        }

        /// <summary>A copy of a sail with shot holes (level 1), in tatters (2) or in strips (3): cells of the cloth grid are left out.</summary>
        static Mesh TearSail(Mesh src, int level, int seed)
        {
            var rng = new System.Random(seed);
            var uv = src.uv;
            var t = src.triangles;
            int holes = level switch { 1 => 3, 2 => 6, _ => 9 };
            var hu = new float[holes]; var hv = new float[holes]; var hr = new float[holes];
            for (int h = 0; h < holes; h++)
            {
                hu[h] = 0.15f + 0.7f * (float)rng.NextDouble();
                hv[h] = 0.2f + 0.65f * (float)rng.NextDouble();
                hr[h] = (level == 1 ? 0.07f : 0.08f) + 0.07f * (float)rng.NextDouble();
            }
            // Long rips up from the foot.
            int slits = level switch { 1 => 0, 2 => 2, _ => 4 };
            var su = new float[slits]; var sTop = new float[slits];
            for (int i = 0; i < slits; i++)
            {
                su[i] = (i + 0.3f + 0.4f * (float)rng.NextDouble()) / slits;
                sTop[i] = 0.4f + 0.45f * (float)rng.NextDouble();
            }
            float ragPhase = (float)rng.NextDouble() * 10f;

            var keep = new List<int>(t.Length);
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                Vector2 c = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3f;   // u across, v = 1 at the head
                bool gone = false;
                for (int h = 0; h < holes && !gone; h++)
                {
                    float du = (c.x - hu[h]) / hr[h], dv = (c.y - hv[h]) / (hr[h] * 1.25f);
                    gone = du * du + dv * dv < 1f;
                }
                if (level >= 2 && !gone)
                {
                    // A ragged foot, higher the worse it is, and rips that narrow towards their top.
                    float wave = 0.5f + 0.5f * Mathf.Sin(c.x * 29f + ragPhase) * Mathf.Sin(c.x * 11f + ragPhase * 0.7f);
                    gone = c.y < (level == 2 ? 0.08f + 0.16f * wave : 0.12f + 0.38f * wave);
                    for (int q = 0; q < slits && !gone; q++)
                        gone = c.y < sTop[q] && Mathf.Abs(c.x - su[q]) < 0.055f * (1.15f - c.y / sTop[q]);
                }
                if (!gone) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
            }
            var m = Instantiate(src);
            m.name = src.name + (level == 1 ? " (holed)" : " (tattered)");
            m.SetTriangles(keep, 0, false);
            m.bounds = src.bounds;
            return m;
        }

        // ================= overlay mesh =================

        readonly List<Vector3> ov = new();
        readonly List<Vector3> on = new();
        readonly List<int>[] ot = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
        const int Scorch = 0, Hole = 1, Splinter = 2, Ember = 3;

        /// <summary>Everything painted on for a stage (each stage includes the ones before it).</summary>
        Mesh BuildOverlay(int st)
        {
            ov.Clear(); on.Clear();
            foreach (var l in ot) l.Clear();
            var b = builder;

            // Shot holes on the hull sides, each in a scorch mark with splinters bursting out of it.
            // Each hole, scorch, rail and mast draws from its own generator: with one shared generator, the number of
            // holes at this stage (and the burning ones' extra draws) moved every later mark when the stage changed.
            for (int h = 0; h < HoleCount[st]; h++)
            {
                var rng = new System.Random(seed + 7919 * (h + 1));
                float side = h % 2 == 0 ? 1f : -1f;
                if ((seed >> 3 & 1) == 1) side = -side;
                // Spread along the side (a golden-ratio step), so the holes never bunch up and hide each other.
                float along = Mathf.Repeat((h / 2) * 0.618f + (h % 2) * 0.31f + (seed % 97) / 97f, 1f);
                float zn = Mathf.Lerp(-0.76f, 0.7f, along);
                float top = b.Sheer(zn) - 0.5f * k;
                float y = Mathf.Lerp(Mathf.Min(0.7f * k, top - 0.3f), top, (float)rng.NextDouble());
                float r = (0.5f + 0.3f * (float)rng.NextDouble()) * k;
                HullPatch(zn, y, side, r, st >= 4 && h % 3 == 0, rng);
            }

            // Scorched planks on the open deck.
            for (int d = 0; d < DeckScorchCount[st]; d++)
            {
                var rng = new System.Random(seed ^ (104729 * (d + 1)));
                float zn = Mathf.Lerp(-0.45f, 0.4f, (float)rng.NextDouble());
                float x = (float)(rng.NextDouble() - 0.5) * b.beam * 0.5f;
                var c = new Vector3(x, b.DeckY(zn) + 0.06f, b.ZOf(zn));
                Blob(c, Vector3.up, Vector3.forward, (0.9f + 0.5f * (float)rng.NextDouble()) * k, 9, 0.3f, Scorch, rng);
                if (st >= 3 && d % 2 == 0) DeckHole(c, 0.55f * k, rng);
            }

            // Broken rails: splinters standing up where the posts were.
            int nBoxes = RailBoxes(st, railBoxes);
            for (int i = 0; i < nBoxes; i++)
            {
                var bx = railBoxes[i];
                var rng = new System.Random(seed + 15485863 * (i + 1));
                for (int sIdx = 0; sIdx < 4; sIdx++)
                {
                    float f = sIdx / 3f;
                    var basePt = new Vector3(
                        Mathf.Lerp(bx.min.x, bx.max.x, bx.size.x > bx.size.z ? f : 0.5f),
                        bx.min.y - 0.25f,
                        Mathf.Lerp(bx.min.z, bx.max.z, bx.size.z >= bx.size.x ? f : 0.5f));
                    var dir = (Vector3.up + 0.4f * new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f)).normalized;
                    Spike(basePt, dir, (0.35f + 0.35f * (float)rng.NextDouble()) * Mathf.Min(k, 1.3f), 0.07f, Splinter);
                }
            }

            // Snapped topmasts: a jagged stub and the broken spar lying across the deck.
            for (int m = 0; m < b.Masts.Count; m++)
            {
                if (!MastSnapped(m, st)) continue;
                var mi = b.Masts[m];
                var rng = new System.Random(seed + 31 * (m + 1));
                Vector3 axis = mi.lean * Vector3.up;
                Vector3 stub = mi.basePos + axis * mi.breakAt;
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.PI * 2f + (float)rng.NextDouble();
                    var off = mi.lean * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.28f;
                    var dir = (axis + off * 1.2f).normalized;
                    Spike(stub + off - axis * 0.1f, dir, 0.5f + 0.6f * (float)rng.NextDouble(), 0.1f, Splinter);
                }
                // The fallen spar: across the deck at a slant, one end up on the rail.
                float zn = mi.basePos.z / (b.length * 0.5f);
                float sparLen = Mathf.Min(mi.yardHalf * 1.3f, b.beam * 1.1f);
                float deckY = b.DeckY(Mathf.Clamp(zn, -1f, 1f));
                var c = new Vector3(0f, deckY + 0.55f, mi.basePos.z + (m == 0 ? -2.2f : 2.2f) * Mathf.Min(k, 1.3f));
                var rot = Quaternion.Euler(0f, 90f + (m == 0 ? 25f : -30f), (m == 0 ? 8f : -6f));
                Box(c, rot, new Vector3(0.32f, 0.32f, sparLen) * Mathf.Clamp(k, 0.8f, 1.3f), Splinter);
                // A torn scrap of sail draped from it.
                Blob(c + Vector3.up * 0.2f, Vector3.up, rot * Vector3.forward, 1.1f * k, 7, 0.45f, Scorch, rng);
            }

            var mesh = new Mesh { name = "Battle Damage " + st };
            mesh.SetVertices(ov);
            mesh.SetNormals(on);
            mesh.subMeshCount = 4;
            for (int i = 0; i < 4; i++) mesh.SetTriangles(ot[i], i, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A hole on the hull side at (zn, y): scorch, the dark hole, and splinters around its rim.</summary>
        void HullPatch(float zn, float y, float side, float r, bool burning, System.Random rng)
        {
            var b = builder;
            const float e = 0.02f;
            float x = b.ProfileX(zn, y);
            float dxdz = (b.ProfileX(zn + e, y) - b.ProfileX(zn - e, y)) / (b.ZOf(zn + e) - b.ZOf(zn - e));
            float dxdy = (b.ProfileX(zn, y + 0.05f) - b.ProfileX(zn, y - 0.05f)) / 0.1f;
            var tz = new Vector3(side * dxdz, 0f, 1f).normalized;
            var ty = new Vector3(side * dxdy, 1f, 0f).normalized;
            var n = Vector3.Cross(tz, ty).normalized;
            if (n.x * side < 0f) n = -n;
            var p = new Vector3(side * x, y, b.ZOf(zn));

            // Scorch, then a rim of fresh broken wood, then the dark hole: the pale rim is what reads at range.
            HullBlob(zn, y, side, n, r * 2.2f, 0.06f, 11, 0.4f, Scorch, rng);
            HullBlob(zn, y, side, n, r * 1.5f, 0.1f, 11, 0.6f, Splinter, rng);
            HullBlob(zn, y, side, n, r, 0.14f, 9, 0.4f, Hole, rng);
            if (burning) HullBlob(zn, y - r * 0.2f, side, n, r * 0.6f, 0.17f, 7, 0.6f, Ember, rng);
            int spikes = 7;
            float w = 0.1f * Mathf.Min(k, 1.5f);
            for (int i = 0; i < spikes; i++)
            {
                float a = (i + (float)rng.NextDouble() * 0.6f) / spikes * Mathf.PI * 2f;
                var radial = tz * Mathf.Cos(a) + Vector3.Cross(n, tz) * Mathf.Sin(a);
                var dir = (n * 0.8f + radial * 0.7f).normalized;
                Spike(p + n * 0.05f + radial * r * 0.95f, dir, (0.5f + 0.6f * (float)rng.NextDouble()) * Mathf.Min(k, 1.5f), w, Splinter);
            }
            // A plank or two knocked loose, hanging across the hole.
            if (rng.NextDouble() < 0.6)
            {
                var rot = Quaternion.LookRotation((tz + ty * ((float)rng.NextDouble() * 1.4f - 0.7f)).normalized, n);
                Box(p + n * 0.3f + ty * r * 0.4f, rot * Quaternion.Euler(12f, 0f, 0f), new Vector3(0.24f, 0.09f, r * 2.3f), Splinter);
            }
        }

        /// <summary>A ragged patch that follows the curve of the hull side, standing <paramref name="lift"/> off it.</summary>
        void HullBlob(float zn, float y, float side, Vector3 n, float r, float lift, int points, float jag, int sub, System.Random rng)
        {
            var b = builder;
            float half = b.length * 0.5f;
            int b0 = ov.Count;
            Vector3 At(float dz, float dy)
            {
                float zz = Mathf.Clamp(zn + dz / half, -0.97f, 0.97f);
                float yy = Mathf.Min(y + dy, b.Sheer(zz) - 0.05f);
                return new Vector3(side * b.ProfileX(zz, yy), yy, b.ZOf(zz)) + n * lift;
            }
            ov.Add(At(0f, 0f)); on.Add(n);
            // Two rings, so a wide patch bends with the hull instead of cutting into it.
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < points; i++)
                {
                    float a = i / (float)points * Mathf.PI * 2f;
                    float rr = ring == 0 ? r * 0.5f : r * (1f - jag * 0.5f + jag * (float)rng.NextDouble());
                    ov.Add(At(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr)); on.Add(n);
                }
            var t = ot[sub];
            for (int i = 0; i < points; i++)
            {
                int j = (i + 1) % points, i0 = b0 + 1 + i, j0 = b0 + 1 + j, i1 = i0 + points, j1 = j0 + points;
                t.Add(b0); t.Add(i0); t.Add(j0);
                t.Add(i0); t.Add(i1); t.Add(j1);
                t.Add(i0); t.Add(j1); t.Add(j0);
            }
        }

        /// <summary>A shot hole through the deck planks, splinters standing round it.</summary>
        void DeckHole(Vector3 c, float r, System.Random rng)
        {
            Blob(c + Vector3.up * 0.03f, Vector3.up, Vector3.forward, r * 1.3f, 9, 0.5f, Splinter, rng);
            Blob(c + Vector3.up * 0.06f, Vector3.up, Vector3.forward, r, 8, 0.4f, Hole, rng);
            for (int i = 0; i < 5; i++)
            {
                float a = (i + (float)rng.NextDouble() * 0.6f) / 5f * Mathf.PI * 2f;
                var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Spike(c + radial * r, (Vector3.up + radial * 0.5f).normalized, 0.4f + 0.4f * (float)rng.NextDouble(), 0.08f, Splinter);
            }
        }

        /// <summary>A flat, ragged disc (a fan) facing <paramref name="n"/>.</summary>
        void Blob(Vector3 c, Vector3 n, Vector3 tangent, float r, int points, float jag, int sub, System.Random rng)
        {
            var u = Vector3.Cross(n, tangent).sqrMagnitude < 1e-4f ? Vector3.Cross(n, Vector3.right).normalized : Vector3.Cross(n, tangent).normalized;
            var w = Vector3.Cross(u, n);
            int b0 = ov.Count;
            ov.Add(c); on.Add(n);
            for (int i = 0; i < points; i++)
            {
                float a = i / (float)points * Mathf.PI * 2f;
                float rr = r * (1f - jag * 0.5f + jag * (float)rng.NextDouble());
                ov.Add(c + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * rr);
                on.Add(n);
            }
            var t = ot[sub];
            for (int i = 0; i < points; i++)
            {
                t.Add(b0); t.Add(b0 + 1 + i); t.Add(b0 + 1 + (i + 1) % points);
            }
        }

        /// <summary>A three-sided splinter from <paramref name="basePt"/> to a point along <paramref name="dir"/>.</summary>
        void Spike(Vector3 basePt, Vector3 dir, float len, float w, int sub)
        {
            var a = Vector3.Cross(dir, Vector3.up).sqrMagnitude < 1e-4f ? Vector3.right : Vector3.Cross(dir, Vector3.up).normalized;
            var bb = Vector3.Cross(dir, a).normalized;
            int b0 = ov.Count;
            for (int i = 0; i < 3; i++)
            {
                float ang = i / 3f * Mathf.PI * 2f;
                var o = (a * Mathf.Cos(ang) + bb * Mathf.Sin(ang));
                ov.Add(basePt + o * w); on.Add(o);
            }
            ov.Add(basePt + dir * len); on.Add(dir);
            var t = ot[sub];
            for (int i = 0; i < 3; i++) { t.Add(b0 + i); t.Add(b0 + (i + 1) % 3); t.Add(b0 + 3); }
        }

        /// <summary>A box (the fallen spar), flat-shaded.</summary>
        void Box(Vector3 c, Quaternion rot, Vector3 size, int sub)
        {
            var t = ot[sub];
            for (int f = 0; f < 6; f++)
            {
                int axis = f / 2; float sgn = f % 2 == 0 ? 1f : -1f;
                var n = Vector3.zero; n[axis] = sgn;
                var u = Vector3.zero; u[(axis + 1) % 3] = 1f;
                var v = Vector3.zero; v[(axis + 2) % 3] = 1f;
                int b0 = ov.Count;
                for (int i = 0; i < 4; i++)
                {
                    float su = (i == 1 || i == 2) ? 1f : -1f, sv = i >= 2 ? 1f : -1f;
                    var local = Vector3.Scale(n + u * su + v * sv, size * 0.5f);
                    ov.Add(c + rot * local); on.Add(rot * n);
                }
                t.Add(b0); t.Add(b0 + 1); t.Add(b0 + 2);
                t.Add(b0); t.Add(b0 + 2); t.Add(b0 + 3);
            }
        }

        // ================= smoke and wreckage =================

        /// <summary>Thin and grey at stage 2, thick at 3, black and tall at 4.</summary>
        void SetSmoke(int st)
        {
            var main = smoke.main;
            float dark = st switch { 2 => 0.36f, 3 => 0.18f, _ => 0.05f };
            float alpha = st switch { 2 => 0.7f, 3 => 0.85f, _ => 1f };
            float size = st switch { 2 => 0.9f, 3 => 1.4f, _ => 1.9f };
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(dark, dark * 0.95f, dark * 0.9f, alpha), new Color(dark + 0.12f, dark + 0.11f, dark + 0.1f, alpha * 0.85f));
            main.startSize = new ParticleSystem.MinMaxCurve(2.2f * k * size, 3.6f * k * size);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f + st * 0.5f, 3f + st * 0.7f);
            var em = smoke.emission;
            em.rateOverTime = st switch { 2 => 5f, 3 => 8f, _ => 11f };
        }

        /// <summary>Broken planks left floating in the wake of a badly holed ship.</summary>
        ParticleSystem MakeWreckage()
        {
            var b = builder;
            var go = new GameObject("Wreckage Astern");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, 0.2f, b.ZOf(-0.8f));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 13f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.35f * k, 0.65f * k);
            main.startSizeY = new ParticleSystem.MinMaxCurve(1.6f * k, 3.4f * k);
            main.startSizeZ = 1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.6f, 0.43f, 0.25f), new Color(0.36f, 0.24f, 0.14f));
            main.maxParticles = 26;
            var em = ps.emission;
            em.rateOverTime = 0.5f;
            em.rateOverDistance = 0.16f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = b.beam * 0.6f;
            var rol = ps.rotationOverLifetime;
            rol.enabled = true;
            rol.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            var lv = ps.limitVelocityOverLifetime;
            lv.enabled = true;
            lv.drag = 0.5f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.sharedMaterial = FX.TrailMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<SurfaceParticles>().offset = 0.22f;
            return ps;
        }

        ParticleSystem MakeSmoke()
        {
            var b = builder;
            var go = new GameObject("Damage Smoke");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(b.beam * 0.15f, b.DeckY(0.1f) + 0.3f, b.ZOf(0.1f));
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.2f * k, 3.6f * k);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.16f, 0.15f, 0.14f, 0.6f), new Color(0.3f, 0.28f, 0.26f, 0.5f));
            main.maxParticles = 60;
            var em = ps.emission;
            em.rateOverTime = 5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.6f * k;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FX.SmokeMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        // ================= seed =================

        /// <summary>The same on every machine: built from the hull's measurements, not instance ids.</summary>
        static int Hash(float length, float beam, int masts, int cut, int guns)
        {
            unchecked
            {
                uint h = 2166136261;
                void Mix(int v) { h = (h ^ (uint)v) * 16777619; }
                Mix(Mathf.RoundToInt(length * 100f)); Mix(Mathf.RoundToInt(beam * 100f)); Mix(masts); Mix(cut); Mix(guns);
                return (int)(h & 0x7fffffff);
            }
        }
    }
}
