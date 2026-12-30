using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Naval.EditorTools
{
    /// <summary>
    /// The staged shots for the store pages and the trailer, filmed with <see cref="SteamCapture"/>. In Play mode call
    /// <see cref="Begin"/> once, then <see cref="Shoot"/> with shot names; they are set up and filmed one after another.
    /// </summary>
    public static class SteamShots
    {
        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
        static Captain Me => Captain.Local;
        static Transform T => Me.transform;
        static int spot;
        const float OpenYaw = 95f;

        public static string Begin()
        {
            if (!EditorApplication.isPlaying || RunDirector.Instance == null) return "not ready";
            string msg = SteamCapture.Prepare();
            RunHUD.PassTitle();
            DebugPanel.God = true;
            var run = RunDirector.Instance;
            run.forcedEncounter = (int)Encounter.Convoy;
            run.waveInterval = 99999f;
            run.SetSail();
            return msg;
        }

        static void Calm()
        {
            Me.PendingLevels = 0;
            UpgradeDirector.Instance.StopRun();
            UpgradeDirector.ApplyTimeScale(1f);
            foreach (var p in UnityEngine.Object.FindObjectsByType<PlayerShipInput>(FindObjectsSortMode.None)) p.enabled = false;
        }

        static void NoRocks(float within = 320f)
        {
            foreach (var r in UnityEngine.Object.FindObjectsByType<Rock>(FindObjectsSortMode.None))
                if ((r.transform.position - T.position).sqrMagnitude < within * within) r.gameObject.SetActive(false);
        }

        /// <summary>A fresh stretch of open sea, the ship whole and under way.</summary>
        static void Set(float clock, float yaw, Weather w)
        {
            Calm();
            SteamCapture.Clear();
            foreach (var tn in new List<Tornado>(Tornado.all)) if (tn) UnityEngine.Object.Destroy(tn.gameObject);
            SteamCapture.Arm(false);
            Me.Health.Heal(99999f);
            SteamCapture.Sky(w, clock);
            spot++;
            SteamCapture.Put(T, new Vector3(-5000f - spot * 1500f, 0f, 9000f), Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, 12f);
            Me.Ship.sailLevel = Me.Ship.MaxSailLevel;
            Me.Ship.steerInput = 0f;
        }

        static void Boss(Encounter e, float yaw, float dist)
        {
            RunDirector.Instance.forcedEncounter = (int)e;
            RunDirector.Instance.PlaygroundRetarget(T.position, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, dist);
        }

        static void SetField(object o, string f, object v) => o.GetType().GetField(f, Any).SetValue(o, v);
        static Vector3 At(float x, float y, float z) => SteamCapture.At(T, x, y, z);

        static readonly Dictionary<string, (Action stage, float settle, Action shoot)> Shots = new()
        {
            // The opening: a kraken takes hold of the ship at dawn, the camera sweeping round.
            ["kraken_grab"] = (() => { Set(0.08f, OpenYaw, Weather.Clear); Boss(Encounter.Kraken, OpenYaw, 62f); }, 6f, () =>
            {
                Calm(); NoRocks();
                var kr = UnityEngine.Object.FindAnyObjectByType<KrakenBoss>();
                Vector3 toK = Quaternion.Euler(0f, OpenYaw, 0f) * Vector3.forward, side = Vector3.Cross(Vector3.up, toK);
                SteamCapture.Put(T, kr.transform.position - toK * 30f - side * 34f, (toK + side * 0.75f).normalized, 4f);
                Face(kr, -toK - side * 0.35f);
                SetField(kr, "nextStrike", Time.time + 999f);
                bool grabbed = false;
                SteamCapture.HideMarks = true;
                SteamCapture.OnFrame = t => { if (t > 0.6f && !grabbed) { grabbed = true; kr.OnBossEvent(3, Me.Health, T.position); } };
                SteamCapture.Cam = t =>
                {
                    Vector3 c = T.position; c.y = 0f;
                    float e = Mathf.SmoothStep(0f, 1f, t / 8f);
                    return new SteamCapture.View(c - toK * Mathf.Lerp(58f, 46f, e) + side * Mathf.Lerp(-22f, 20f, e) + Vector3.up * Mathf.Lerp(4f, 8f, e), c + toK * 10f + side * 13f + Vector3.up * 12f, 52f);
                };
                SteamCapture.Record("kraken_grab", 8f);
            }),
            ["kraken_grab2"] = (() => { Set(0.98f, 280f, Weather.Clear); Boss(Encounter.Kraken, 280f, 45f); }, 7f, () =>
            {
                Calm(); NoRocks();
                var kr = UnityEngine.Object.FindAnyObjectByType<KrakenBoss>();
                Vector3 f = Quaternion.Euler(0f, 280f, 0f) * Vector3.forward, side = Vector3.Cross(Vector3.up, f);
                SteamCapture.Put(T, kr.transform.position - f * 24f + side * 36f, (f - side * 0.7f).normalized, 4f);
                Face(kr, -f + side * 0.3f);
                SetField(kr, "nextStrike", Time.time + 999f);
                bool grabbed = false;
                SteamCapture.HideMarks = true;
                SteamCapture.OnFrame = t => { if (t > 0.2f && !grabbed) { grabbed = true; kr.OnBossEvent(3, Me.Health, T.position); } };
                SteamCapture.Cam = t =>
                {
                    Vector3 c = T.position; c.y = 0f;
                    return new SteamCapture.View(c - f * (46f - t * 1.5f) + side * (14f - t * 3f) + Vector3.up * 6f, c + f * 10f - side * 15f + Vector3.up * 13f, 52f);
                };
                SteamCapture.Record("kraken_grab2", 7f);
            }),
            // The serpent on your tail: filmed from ahead of the bow, looking back.
            ["leviathan_chase"] = (() => { Set(0.955f, 106f, Weather.Clear); Boss(Encounter.Leviathan, 286f, 120f); }, 2.5f, () =>
            {
                Calm(); NoRocks();
                var lv = UnityEngine.Object.FindAnyObjectByType<LeviathanBoss>();
                Vector3 f = Ballistics.Flat(T.forward).normalized;
                SteamCapture.Put(lv.transform, At(24f, 0f, -52f), f, 16f);
                ((List<Vector3>)typeof(LeviathanBoss).GetField("path", Any).GetValue(lv)).Clear();
                ((List<Vector3>)typeof(LeviathanBoss).GetField("path", Any).GetValue(lv)).Add(Vector3.Scale(lv.transform.position + f * 20f, new Vector3(1f, 0f, 1f)));
                SetField(lv, "phaseStart", Time.time + 99f);
                SetField(lv, "surfaced", 1f);
                var ai = lv.GetComponent<EnemyShipAI>(); if (ai) ai.enabled = false;
                var rb = lv.GetComponent<Rigidbody>();
                SteamCapture.HideMarks = true;
                SteamCapture.OnFrame = t =>
                {
                    // Gaining on the ship, weaving a little so the body coils behind the head.
                    Vector3 fwd = Ballistics.Flat(T.forward).normalized, right = Vector3.Cross(Vector3.up, fwd);
                    Vector3 v = fwd * (Me.GetComponent<Rigidbody>().linearVelocity.magnitude + 3f) + right * Mathf.Cos(t * 1.9f) * 5f;
                    rb.linearVelocity = new Vector3(v.x, rb.linearVelocity.y, v.z);
                    rb.MoveRotation(Quaternion.LookRotation(v));
                };
                SteamCapture.Cam = t => new SteamCapture.View(At(36f, 5f, 40f - t * 2f), At(9f, 9f, -14f), 58f);
                SteamCapture.Record("leviathan_chase", 6f);
            }),
            // The whale comes down beside the ship: the wave throws it, the bodies never touch.
            ["whale_beside"] = (() => { Set(0.955f, 250f, Weather.Clear); Boss(Encounter.GiantWhale, 268f, 135f); }, 1.5f, () =>
            {
                Calm(); NoRocks();
                var wh = UnityEngine.Object.FindAnyObjectByType<WhaleBoss>();
                bool leapt = false;
                SteamCapture.HideMarks = true;
                Me.Ship.sailLevel = 1;
                SteamCapture.OnFrame = t =>
                {
                    if (t < 0.3f || leapt) return;
                    leapt = true;
                    // Aim the same leap at a point off the starboard bow instead of the deck.
                    var mark = new GameObject("Leap Mark").AddComponent<Health>();
                    mark.enabled = false;
                    mark.transform.position = At(-24f, 0f, 62f);
                    typeof(WhaleBoss).GetMethod("Leap", Any).Invoke(wh, new object[] { mark, null, OceanWaves.HeightAt(wh.transform.position) });
                    UnityEngine.Object.Destroy(mark.gameObject);
                };
                SteamCapture.Cam = t => new SteamCapture.View(At(-46f, 5f, -2f), Vector3.Lerp(At(0f, 12f, 40f), wh.transform.position, 0.3f), 66f);
                SteamCapture.Record("whale_beside", 5f);
            }),
            // A level-up with the best cards in the game: two epics, then a legendary.
            ["cards_hud2"] = (() => Set(0.965f, 200f, Weather.Clear), 1.5f, () =>
            {
                Calm(); NoRocks();
                Navy[] ns = { Navy.Peacock, Navy.Leopard, Navy.Octopus, Navy.Crane };
                for (int i = 0; i < 4; i++) SteamCapture.Foe(ns[i], i < 1 ? ShipSize.Flagship : ShipSize.Large, 75f + (i % 2) * 40f, 60f - i * 38f, 0f, 1.2f);
                var up = UpgradeDirector.Instance;
                bool asked = false, dealt = false, picked = false;
                float next = 0.5f;
                SteamCapture.Quiet = false;
                SteamCapture.LookPitch = 13f; SteamCapture.LookZoom = 50f; SteamCapture.LookSide = -14f; SteamCapture.LookTurn = 200f;
                SteamCapture.LookAt = () => At(100f, 0f, 0f);
                SteamCapture.OnFrame = t =>
                {
                    var n = SteamCapture.Nearest(250f);
                    if (n && t > next && Me.Weapons.BotFire(ShipWeapons.BotGun.Right, n, 0.8f)) next = t + 1.8f;
                    if (t > 1f && !asked) { asked = true; Me.PendingLevels = 1; up.Running = true; }
                    if (up.Choosing && !dealt) { dealt = true; Deal(up, ("ghostship", UpgradeCards.Epic), ("krakenpact", UpgradeCards.Epic), ("leviathanhunger", UpgradeCards.Legendary)); }
                    if (dealt && !picked && up.Choosing && up.RevealClock > up.RevealEnd + 1.6f) { picked = true; up.Pick(2); }
                };
                SteamCapture.Record("cards_hud2", 12f);
            }),
        };

        /// <summary>Turn a boss to look this way and keep it there.</summary>
        static void Face(Component boss, Vector3 dir)
        {
            var ai = boss.GetComponent<EnemyShipAI>();
            if (ai) ai.enabled = false;
            var ship = boss.GetComponent<ShipController>();
            if (ship) { ship.sailLevel = 0; ship.steerInput = 0f; }
            SteamCapture.Put(boss.transform, boss.transform.position, dir);
        }

        /// <summary>Swap the cards on offer, keeping the game's own reveal timing for their rarities.</summary>
        static void Deal(UpgradeDirector up, params (string id, int rarity)[] cards)
        {
            up.Offer.Clear(); up.OfferRarity.Clear(); up.OfferShownRarity.Clear(); up.GlowAt.Clear(); up.FlipAt.Clear(); up.ShiftAt.Clear();
            float t = UpgradeDirector.DealTime + UpgradeDirector.DealStagger * (cards.Length - 1);
            foreach (var (id, rarity) in cards)
            {
                up.Offer.Add(UpgradeCards.Get(id));
                up.OfferRarity.Add(rarity); up.OfferShownRarity.Add(rarity);
                up.GlowAt.Add(t);
                t += rarity == UpgradeCards.Legendary ? 1.6f : rarity == UpgradeCards.Epic ? 1.15f : 0.8f;
                up.ShiftAt.Add(t); up.FlipAt.Add(t);
                t += UpgradeDirector.FlipTime + UpgradeDirector.FlipGap;
            }
            typeof(UpgradeDirector).GetProperty("RevealEnd").SetValue(up, t);
        }

        public static string Log = "";

        public static string Shoot(params string[] names)
        {
            var todo = new Queue<string>(names);
            string now = null;
            double at = 0;
            Log = "";
            void Tick()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
                if (SteamCapture.Busy) return;
                try
                {
                    if (now == null)
                    {
                        if (todo.Count == 0) { Log += "all done"; EditorApplication.update -= Tick; return; }
                        now = todo.Dequeue();
                        Shots[now].stage();
                        at = EditorApplication.timeSinceStartup + Shots[now].settle;
                    }
                    else if (EditorApplication.timeSinceStartup >= at) { string n = now; now = null; Log += n + "; "; Shots[n].shoot(); }
                }
                catch (Exception e) { Debug.LogException(e); Log += "FAILED; "; now = null; }
            }
            EditorApplication.update += Tick;
            return "queued " + names.Length;
        }

        // ---------- key art ----------

        static KrakenBoss posed;
        static readonly List<(Transform root, List<Transform> segs)> arms = new();

        /// <summary>Set the key-art stage: calm noon sea, a kraken whose own animation is off so it can be posed.</summary>
        public static void StageKey(float yaw)
        {
            Set(0.5f, yaw, Weather.Clear);
            Boss(Encounter.Kraken, yaw, 70f);
            arms.Clear(); posed = null;
        }

        /// <summary>One raised arm: from the sea at <paramref name="foot"/> up to <paramref name="height"/>, leaning, its tip curling over.</summary>
        public struct ArmPose
        {
            public Vector3 foot, lean; public float height, curl, scale;
            public ArmPose(float x, float z, float height, float leanX, float leanZ, float curl, float scale)
            { foot = new Vector3(x, 0f, z); lean = new Vector3(leanX, 0f, leanZ); this.height = height; this.curl = curl; this.scale = scale; }
        }

        /// <summary>Freeze time and pose the kraken in the frame (x right, z away) whose origin is the ship.</summary>
        public static string PoseKey(Vector3 right, Vector3 away, float scale, float x, float z, float sink, float turn, ArmPose[] poses)
        {
            Calm(); NoRocks(900f);
            var type = typeof(KrakenBoss);
            if (!posed) posed = UnityEngine.Object.FindAnyObjectByType<KrakenBoss>();
            posed.enabled = false;
            var o = T.position; o.y = 0f;
            var rig = (Transform)type.GetField("rig", Any).GetValue(posed);
            rig.position = o + right * x + away * z + Vector3.up * (-sink * scale);
            rig.rotation = Quaternion.LookRotation(-away) * Quaternion.Euler(0f, turn, 0f);
            rig.localScale = Vector3.one * scale;
            while (arms.Count < poses.Length)
            {
                var s = type.GetMethod("MakeTentacle", Any).Invoke(posed, null);
                arms.Add(((Transform)s.GetType().GetField("root", Any).GetValue(s), (List<Transform>)s.GetType().GetField("segs", Any).GetValue(s)));
            }
            var orient = type.GetMethod("OrientChain", Any);
            for (int i = 0; i < arms.Count; i++)
            {
                var (root, segs) = arms[i];
                root.gameObject.SetActive(i < poses.Length);
                if (i >= poses.Length) continue;
                var p = poses[i];
                root.localScale = Vector3.one * p.scale;
                // Walk up the arm at a fixed step, turning: straight at first, then bending into the curl.
                Vector3 lean = (right * p.lean.x + away * p.lean.z), pos = o + right * p.foot.x + away * p.foot.z - Vector3.up * 5f;
                Vector3 flat = lean.sqrMagnitude > 0.001f ? lean.normalized : right;
                float step = (p.height + 5f) * 1.35f / (segs.Count - 1), angle = 90f + lean.magnitude * 12f;   // starts leaning away, then swings over
                for (int k = 0; k < segs.Count; k++)
                {
                    segs[k].position = pos;
                    float u = k / (segs.Count - 1f);
                    angle -= p.curl * (0.25f + 1.9f * u * u) / segs.Count;
                    pos += (flat * Mathf.Cos(angle * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(angle * Mathf.Deg2Rad)) * step;
                }
                orient.Invoke(null, new object[] { segs, -flat });
            }
            return "posed " + arms.Count;
        }

        /// <summary>
        /// The picture plus exact cut-outs: <paramref name="file"/>_full, and masks for the kraken, the ship and the sky.
        /// Each mask comes from drawing the thing once in white and once in black: only its own pixels change.
        /// </summary>
        public static void Layers(string file, SteamCapture.View v, int w, int h)
        {
            var cam = Camera.main;
            SteamCapture.Still(file + "_full.png", v, w, h);
            var rig = (Transform)typeof(KrakenBoss).GetField("rig", Any).GetValue(posed);
            var kraken = new List<Renderer>(rig.GetComponentsInChildren<Renderer>());
            foreach (var a in arms) if (a.root) kraken.AddRange(a.root.GetComponentsInChildren<Renderer>());
            var ship = new List<Renderer>();
            foreach (var r in T.GetComponentsInChildren<Renderer>()) if (r is MeshRenderer or SkinnedMeshRenderer) ship.Add(r);
            foreach (var (n, set) in new[] { ("kraken", kraken), ("ship", ship) })
            {
                var was = new List<Material[]>();
                foreach (var r in set) was.Add(r.sharedMaterials);
                foreach (var (tag, c) in new[] { ("w", Color.white), ("b", Color.black) })
                {
                    var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = c };
                    m.SetFloat("_Cull", 0f);
                    for (int i = 0; i < set.Count; i++) { var ms = new Material[was[i].Length]; for (int k = 0; k < ms.Length; k++) ms[k] = m; set[i].sharedMaterials = ms; }
                    SteamCapture.Still($"{file}_{n}_{tag}.png", v, w, h);
                }
                for (int i = 0; i < set.Count; i++) set[i].sharedMaterials = was[i];
            }
            var flags = cam.clearFlags; var bg = cam.backgroundColor;
            foreach (var (tag, c) in new[] { ("w", Color.white), ("b", Color.black) })
            {
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = c;
                SteamCapture.Still($"{file}_sky_{tag}.png", v, w, h);
            }
            cam.clearFlags = flags; cam.backgroundColor = bg;
        }
    }
}
