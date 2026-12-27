using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>The one-time summons a card or trinket can give (press E; see <see cref="Summons"/>).</summary>
    public enum Summon : byte { Leviathan, Fury, Whale, Kraken, Ghost, Zeus }

    /// <summary>
    /// One-time summons for when you're in a deep mess: the Leviathan (and its enraged form), Moby Dick, the
    /// kraken, a ghost ship and Zeus's lightning. Cards and trinkets add charges to the loadout; the captain
    /// presses E (with this summon picked, see <see cref="ShipAbility"/>) and a charge is spent.
    /// The host runs every summon: it picks each strike's target and plays it here and on every machine as a
    /// boss event on the captain's ship (routed through <see cref="CaptainPerks"/>). Every machine animates
    /// the strike; only the host deals the damage and the knock, at the moment it lands.
    /// </summary>
    public class Summons : MonoBehaviour, IBossEvents
    {
        public const int Count = 6;
        // Boss-event kinds on a captain's ship: begin 170-175, strike 180-185 (clear of the prize 200s,
        // Tortuga 210s, telegraphs 220s and perks 230s).
        public const byte EvBegin = 170, EvStrike = 180, EvFirst = 170, EvLast = 189;

        public struct Spec
        {
            public string name, shout;
            public Sfx.Kind cue;
            public int strikes;
            public float first, interval, damage, reach;
            public Color color;
        }

        /// <summary>What each summon does. Damage is in units of a Medium ship's hull at the current scaling.</summary>
        public static Spec Of(Summon s) => s switch
        {
            Summon.Leviathan => new Spec { name = "Leviathan's Call", shout = "The Leviathan answers the horn!", cue = Sfx.Kind.WarHorn,
                strikes = 5, first = 1.6f, interval = 1.8f, damage = 0.6f, reach = 220f, color = new Color(0.4f, 0.95f, 0.85f) },
            Summon.Fury => new Spec { name = "Leviathan's Hunger", shout = "The Leviathan rises in a fury!", cue = Sfx.Kind.WarHorn,
                strikes = 8, first = 1.6f, interval = 1.2f, damage = 0.75f, reach = 260f, color = new Color(1f, 0.45f, 0.35f) },
            Summon.Whale => new Spec { name = "Moby Dick", shout = "Thar she blows! Moby Dick fights for you!", cue = Sfx.Kind.WhaleMoan,
                strikes = 3, first = 2.2f, interval = 3.4f, damage = 1.05f, reach = 220f, color = new Color(0.9f, 0.92f, 0.95f) },
            Summon.Kraken => new Spec { name = "Kraken's Pact", shout = "Release the kraken!", cue = Sfx.Kind.EldritchHorn,
                strikes = 6, first = 2f, interval = 1.4f, damage = 0.6f, reach = 200f, color = new Color(0.35f, 0.75f, 1f) },
            Summon.Ghost => new Spec { name = "Ghost Ship", shout = "The dead sail with you!", cue = Sfx.Kind.GhostWhispers,
                strikes = 6, first = 3f, interval = 2.6f, damage = 0.13f, reach = 200f, color = new Color(0.5f, 1f, 0.7f) },
            _ => new Spec { name = "Zeus's Prayer", shout = "Zeus hears your prayer!", cue = Sfx.Kind.Thunder,
                strikes = 6, first = 0.8f, interval = 0.45f, damage = 0.75f, reach = 220f, color = new Color(0.75f, 0.85f, 1f) },
        };

        public static int Charges(ShipLoadout L, Summon s) => s switch
        {
            Summon.Leviathan => L.sumLeviathan, Summon.Fury => L.sumFury, Summon.Whale => L.sumWhale,
            Summon.Kraken => L.sumKraken, Summon.Ghost => L.sumGhost, _ => L.sumZeus,
        };

        public static void AddCharges(ShipLoadout L, Summon s, int n)
        {
            switch (s)
            {
                case Summon.Leviathan: L.sumLeviathan = Mathf.Max(0, L.sumLeviathan + n); break;
                case Summon.Fury: L.sumFury = Mathf.Max(0, L.sumFury + n); break;
                case Summon.Whale: L.sumWhale = Mathf.Max(0, L.sumWhale + n); break;
                case Summon.Kraken: L.sumKraken = Mathf.Max(0, L.sumKraken + n); break;
                case Summon.Ghost: L.sumGhost = Mathf.Max(0, L.sumGhost + n); break;
                default: L.sumZeus = Mathf.Max(0, L.sumZeus + n); break;
            }
        }

        Captain captain;

        // Host: summons under way.
        class Active { public Summon kind; public float next; public int left; public int index; }
        readonly List<Active> active = new();

        // Every machine: strikes being animated.
        readonly List<Strike> strikes = new();
        GhostShip ghost;

        void Awake() => captain = GetComponent<Captain>();

        void OnDestroy()
        {
            foreach (var s in strikes) s.Free();
            strikes.Clear();
            ghost?.Free();
        }

        /// <summary>Local captain: spend a charge and call the summon.</summary>
        public bool Use(Summon s)
        {
            if (captain == null || captain.IsSunk || Charges(captain.loadout, s) <= 0) return false;
            AddCharges(captain.loadout, s, -1);
            if (Net.IsAuthority) HostBegin(s);
            else NetSession.ClientSummon(captain, s);
            return true;
        }

        /// <summary>Host: start a summon for this captain, on every machine.</summary>
        public void HostBegin(Summon s)
        {
            if (!Net.IsAuthority || captain == null) return;
            var spec = Of(s);
            BossEvents.Send(this, captain.Health, (byte)(EvBegin + (byte)s), null, transform.position);
            active.Add(new Active { kind = s, next = Time.time + spec.first, left = spec.strikes });
        }

        void Update()
        {
            if (Net.IsAuthority) HostTick();
            for (int i = strikes.Count - 1; i >= 0; i--)
                if (!strikes[i].Tick(this)) { strikes[i].Free(); strikes.RemoveAt(i); }
            if (ghost != null && !ghost.Tick(this)) { ghost.Free(); ghost = null; }
        }

        void HostTick()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var a = active[i];
                if (captain == null || captain.IsSunk) { active.RemoveAt(i); continue; }
                if (Time.time < a.next) continue;
                var spec = Of(a.kind);
                a.next += spec.interval;
                a.left--;
                var target = PickTarget(spec.reach, a.index++, a.kind);
                if (target != null)
                    BossEvents.Send(this, captain.Health, (byte)(EvStrike + (byte)a.kind), target, target.transform.position);
                if (a.left <= 0) active.RemoveAt(i);
            }
        }

        static readonly List<Health> near = new();

        /// <summary>One of the nearest enemies in reach, taking turns through the closest few so strikes spread out.</summary>
        Health PickTarget(float reach, int index, Summon kind)
        {
            near.Clear();
            Vector3 p = transform.position;
            foreach (var h in Health.All)
            {
                if (h == null || h.IsDead || h.team == captain.Health.team || h.GetComponent<Captain>()) continue;
                if (ShipAbility.Protected(h) || DramaticEntry.Protects(h)) continue;
                if (h.GetComponent<Tortuga>() || h.GetComponent<TowedPrize>()) continue;   // allies and the prize
                if (Ballistics.FlatDistance(h.transform.position, p) > reach) continue;
                near.Add(h);
            }
            if (near.Count == 0) return null;
            near.Sort((a, b) => Ballistics.FlatDistance(a.transform.position, p).CompareTo(Ballistics.FlatDistance(b.transform.position, p)));
            int pool = Mathf.Min(near.Count, kind == Summon.Zeus ? 4 : 3);
            return kind == Summon.Zeus ? near[Random.Range(0, pool)] : near[index % pool];
        }

        /// <summary>Damage for one strike: units of a Medium hull, at the run's hull scaling and the captain's level.</summary>
        public float Damage(Summon s)
        {
            var cv = CrewValue.Instance;
            float scale = cv != null ? cv.HullScale : 1f;
            return Of(s).damage * Threat.BaseHull(ShipSize.Medium) * scale * (captain ? captain.LevelDamageMul : 1f);
        }

        public Captain Owner => captain;

        // ---------- every machine ----------

        public void OnBossEvent(byte kind, Health target, Vector3 pos)
        {
            if (kind >= EvBegin && kind < EvBegin + Count) Begin((Summon)(kind - EvBegin));
            else if (kind >= EvStrike && kind < EvStrike + Count) StartStrike((Summon)(kind - EvStrike), target, pos);
        }

        void Begin(Summon s)
        {
            var spec = Of(s);
            Vector3 at = transform.position;
            Sfx.Play(spec.cue, at, 1f);
            if (s == Summon.Zeus) Sfx.Play(Sfx.Kind.Thunder, at, 0.7f);
            string who = captain && captain.IsLocal ? spec.shout : $"{(captain ? captain.displayName : "A crewmate")}: {spec.shout}";
            RunLog.PostLocal(who, spec.color);
            if (s == Summon.Ghost)
            {
                ghost?.Free();
                ghost = new GhostShip(this, spec.first + spec.interval * spec.strikes + 2f);
            }
            else if (s is Summon.Leviathan or Summon.Fury or Summon.Whale or Summon.Kraken)
            {
                // Something huge stirs under the ship: foam rings and a rumble before the first strike.
                FX.FoamPatch(at, 30f, 16, new Vector2(1.5f, 3f));
                Sfx.Play(Sfx.Kind.CreatureSurface, at, 0.6f);
            }
        }

        void StartStrike(Summon s, Health target, Vector3 pos)
        {
            switch (s)
            {
                case Summon.Leviathan:
                case Summon.Fury: strikes.Add(new SerpentStrike(this, s, target, pos)); break;
                case Summon.Whale: strikes.Add(new WhaleStrike(this, target, pos)); break;
                case Summon.Kraken: strikes.Add(new TentacleStrike(this, target, pos)); break;
                case Summon.Ghost: ghost?.Volley(this, target); break;
                case Summon.Zeus: strikes.Add(new BoltStrike(this, target, pos)); break;
            }
        }

        /// <summary>Host: hurt one ship, with the captain as the source (XP and kills are theirs).</summary>
        public void Hurt(Health target, float damage, Vector3 at)
        {
            if (!Net.IsAuthority || target == null || target.IsDead || captain == null) return;
            target.TakeDamage(damage, at, captain.Health);
        }

        /// <summary>Host: knock an enemy ship (the host simulates every enemy).</summary>
        public static void Knock(Health target, Vector3 velocityChange, float spin = 0f)
        {
            if (!Net.IsAuthority || target == null) return;
            var rb = target.GetComponent<Rigidbody>();
            if (rb == null || rb.isKinematic) return;
            rb.AddForce(velocityChange, ForceMode.VelocityChange);
            if (spin != 0f) rb.AddTorque(Vector3.up * spin, ForceMode.VelocityChange);
        }

        /// <summary>Host: hurt and knock every enemy whose hull is within range of a point, more the closer.</summary>
        public void HurtNear(Vector3 at, float range, float damage, float knock)
        {
            if (!Net.IsAuthority || captain == null) return;
            near.Clear();
            foreach (var h in Health.All)
                if (h != null && !h.IsDead && h.team != captain.Health.team && !h.GetComponent<Captain>() && !h.GetComponent<Tortuga>() && !h.GetComponent<TowedPrize>())
                    near.Add(h);
            foreach (var h in near)
            {
                float d = Ballistics.HullDistance(h, at);
                if (d > range) continue;
                float k = 1f - d / range;
                Hurt(h, damage * Mathf.Lerp(0.4f, 1f, k), h.transform.position + Vector3.up * 2f);
                Vector3 away = Ballistics.FlatVec(h.transform.position - at);
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                Knock(h, away.normalized * knock * k + Vector3.up * 2f, Random.Range(-0.4f, 0.4f));
            }
        }

        // ---------- the strikes ----------

        abstract class Strike
        {
            protected readonly float start = Time.time;
            protected Transform rig;
            protected float T => Time.time - start;
            /// <summary>Animate; false when it's finished.</summary>
            public abstract bool Tick(Summons s);
            public virtual void Free() { if (rig) Object.Destroy(rig.gameObject); rig = null; }
        }

        /// <summary>The Leviathan bursts up under the target, arcs over it and dives (the helper serpent's strike).</summary>
        class SerpentStrike : Strike
        {
            const float Duration = 2.4f, ArcHeight = 16f, ArcLength = 34f;
            readonly List<Transform> segments;
            readonly Summon kind;
            readonly Health target;
            Vector3 from, dir;
            bool hit, dove;

            public SerpentStrike(Summons s, Summon kind, Health target, Vector3 pos)
            {
                this.kind = kind;
                this.target = target;
                dir = Ballistics.FlatVec(pos - s.transform.position);
                dir = dir.sqrMagnitude > 0.01f ? dir.normalized : s.transform.forward;
                from = pos - dir * 6f; from.y = OceanWaves.SeaLevel;
                rig = new GameObject("Summoned Leviathan").transform;
                segments = HelperLeviathan.BuildSerpentVisual(rig);
                if (kind == Summon.Fury) rig.localScale = Vector3.one * 1.25f;   // the enraged one is bigger
                rig.gameObject.SetActive(true);
                FX.Splash(from, 2.6f);
                FX.FoamPatch(from, 12f, 10, new Vector2(2f, 4f));
                Sfx.Play(Sfx.Kind.CreatureRoar, from, 0.8f);
            }

            public override void Free() { HelperLeviathan.FreeRig(rig); rig = null; }

            Vector3 Arc(float s)
            {
                float a = Mathf.Clamp01(s) * Mathf.PI;
                Vector3 p = from + dir * (ArcLength * 0.5f * (1f - Mathf.Cos(a)));
                p.y = OceanWaves.SeaLevel - 3f + (ArcHeight + 3f) * Mathf.Sin(a);
                if (s < 0f || s > 1f) p.y -= 4f;
                return p;
            }

            public override bool Tick(Summons s)
            {
                float t = T / Duration;
                if (t >= 1f || rig == null) return false;
                if (!hit && target != null && !target.IsDead)
                {
                    Vector3 to = target.transform.position - dir * 6f;
                    from = new Vector3(to.x, OceanWaves.SeaLevel, to.z);
                }
                int n = segments.Count;
                const float spacing = 0.045f;
                float head = Mathf.SmoothStep(0f, 1f, t) * (1f + spacing * n) - 0.02f;
                for (int i = 0; i < n; i++)
                {
                    float u = head - i * spacing;
                    var seg = segments[i];
                    bool show = u > -0.02f && u < 1.02f;
                    if (seg.gameObject.activeSelf != show) seg.gameObject.SetActive(show);
                    if (!show) continue;
                    seg.position = Arc(u);
                    Vector3 tangent = Arc(u + 0.01f) - Arc(u - 0.01f);
                    if (tangent.sqrMagnitude > 1e-4f)
                        seg.rotation = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 6f + i) * 6f);
                }
                if (!hit && head >= 0.12f)
                {
                    hit = true;
                    Vector3 at = from + dir * 4f;
                    FX.Splash(at, 3.2f);
                    FX.Spout(at, 1.6f);
                    Sfx.Play(Sfx.Kind.Splash, at, 1f);
                    Sfx.Play(Sfx.Kind.Wood, at, 0.8f);
                    ShipCamera.Shake(at, 0.25f);
                    if (target != null)
                    {
                        s.Hurt(target, s.Damage(kind), target.transform.position + Vector3.up * 2f);
                        Knock(target, dir * 7f + Vector3.up * 4f, 0.6f);
                    }
                }
                if (!dove && head >= 1f)
                {
                    dove = true;
                    Vector3 end = Arc(1f); end.y = OceanWaves.SeaLevel;
                    FX.Splash(end, 2.2f);
                }
                return true;
            }
        }

        /// <summary>Moby Dick breaches beside the target, sails through the air over it and crashes down on it.</summary>
        class WhaleStrike : Strike
        {
            const float Duration = 2.6f, Height = 22f, Length = 36f;
            readonly Health target;
            Vector3 from, dir;
            bool rose, landed;

            public WhaleStrike(Summons s, Health target, Vector3 pos)
            {
                this.target = target;
                dir = Ballistics.FlatVec(pos - s.transform.position);
                dir = dir.sqrMagnitude > 0.01f ? dir.normalized : s.transform.forward;
                // Up on the near side, down right on top of it.
                from = pos - dir * Length; from.y = OceanWaves.SeaLevel;
                rig = BuildWhite();
                rig.gameObject.SetActive(false);
            }

            Vector3 Arc(float u)
            {
                Vector3 p = from + dir * (Length * u);
                p.y = OceanWaves.SeaLevel - 6f + (Height + 6f) * Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI) - (u > 1f ? (u - 1f) * 30f : 0f);
                return p;
            }

            public override bool Tick(Summons s)
            {
                float t = T / Duration;
                if (t >= 1f || rig == null) return false;
                if (!landed && target != null && !target.IsDead)
                {
                    Vector3 to = target.transform.position - dir * Length;
                    from = Vector3.Lerp(from, new Vector3(to.x, OceanWaves.SeaLevel, to.z), 0.08f);
                }
                // 0-0.15: nothing yet but foam; then the arc; the last bit is the body sliding under.
                float u = Mathf.InverseLerp(0.1f, 0.85f, t) * 1.15f;
                if (t >= 0.1f && !rose)
                {
                    rose = true;
                    rig.gameObject.SetActive(true);
                    FX.Splash(from, 3.5f);
                    FX.Spout(from + Vector3.up, 2f);
                    Sfx.Play(Sfx.Kind.WaveRoar, from, 0.9f);
                    Sfx.Play(Sfx.Kind.WhaleMoan, from, 0.6f);
                }
                if (rose)
                {
                    Vector3 p = Arc(u);
                    Vector3 tangent = Arc(u + 0.01f) - Arc(u - 0.01f);
                    rig.position = p;
                    if (tangent.sqrMagnitude > 1e-4f) rig.rotation = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, 0f, 25f * Mathf.Sin(t * 3f));
                }
                else FX.SplashSilent(from + Random.insideUnitSphere * 5f, 0.6f);
                if (!landed && u >= 0.95f)
                {
                    landed = true;
                    Vector3 at = from + dir * Length; at.y = OceanWaves.SeaLevel;
                    FX.Splash(at, 4.5f);
                    FX.Splash(at + dir * 10f, 3f);
                    FX.Splash(at - dir * 10f, 3f);
                    Sfx.Play(Sfx.Kind.HeavySplash, at, 1f);
                    Sfx.Play(Sfx.Kind.DeepImpact, at, 0.8f);
                    ShipCamera.Shake(at, 0.5f);
                    s.HurtNear(at, 24f, s.Damage(Summon.Whale), 14f);
                }
                return true;
            }

            /// <summary>The white whale: a blunt square head, a long tapering body, flukes and a pale scarred hide.</summary>
            static Transform BuildWhite()
            {
                var root = new GameObject("Moby Dick").transform;
                var hide = ShipMaterials.Lit(new Color(0.9f, 0.9f, 0.86f), 0.3f);
                var scar = ShipMaterials.Lit(new Color(0.72f, 0.7f, 0.66f), 0.15f);
                var dark = ShipMaterials.Lit(new Color(0.04f, 0.04f, 0.05f), 0.7f);
                var tooth = ShipMaterials.Lit(new Color(0.97f, 0.94f, 0.85f), 0.3f);
                var iron = ShipMaterials.Lit(new Color(0.25f, 0.17f, 0.12f), 0.35f);
                // Forward is +z. The head is the blunt front third.
                Part(root, ShipOrnaments.BlobMesh(3f, 0.95f, 0.9f), hide, new Vector3(0f, 0f, 5f), new Vector3(7f, 6.5f, 13f), Quaternion.identity);
                Part(root, ShipOrnaments.BlobMesh(2.2f, 0.6f, 0.65f), hide, new Vector3(0f, -0.2f, -6f), new Vector3(6.2f, 5.6f, 18f), Quaternion.identity);
                Part(root, ShipOrnaments.BlobMesh(2f, 0.5f, 0.5f), hide, new Vector3(0f, 0f, -15f), new Vector3(2.4f, 2.2f, 8f), Quaternion.identity);
                // Lower jaw with a row of teeth.
                Part(root, ShipOrnaments.BlobMesh(2.2f, 0.6f, 0.8f), scar, new Vector3(0f, -3f, 6.5f), new Vector3(2f, 1f, 9f), Quaternion.Euler(-6f, 0f, 0f));
                for (int i = 0; i < 6; i++)
                    for (int side = -1; side <= 1; side += 2)
                        Part(root, ShipOrnaments.BlobMesh(2f, 0.5f, 0.5f), tooth, new Vector3(side * 0.6f, -2.3f, 3.5f + i * 1.1f), new Vector3(0.3f, 0.7f, 0.3f), Quaternion.identity);
                for (int side = -1; side <= 1; side += 2)
                {
                    Part(root, ShipOrnaments.BlobMesh(2f, 1f, 1f), dark, new Vector3(side * 3.1f, -0.8f, 4f), new Vector3(0.5f, 0.5f, 0.6f), Quaternion.identity);
                    // Flippers and flukes.
                    Part(root, ShipOrnaments.BlobMesh(2.4f, 0.5f, 0.3f), hide, new Vector3(side * 3.6f, -2.2f, 1f), new Vector3(4f, 0.4f, 2.2f), Quaternion.Euler(0f, side * 25f, side * -20f));
                    Part(root, ShipOrnaments.BlobMesh(2.4f, 0.4f, 0.3f), hide, new Vector3(side * 3.2f, 0f, -19.5f), new Vector3(6.5f, 0.45f, 3.2f), Quaternion.Euler(0f, side * -30f, 0f));
                    // Old harpoons and scars down the flank.
                    Part(root, ShipOrnaments.BlobMesh(2f, 1f, 1f), scar, new Vector3(side * 3.15f, 1f, -2f - side), new Vector3(0.15f, 0.4f, 4f), Quaternion.Euler(0f, side * 6f, 0f));
                }
                for (int i = 0; i < 3; i++)
                    Part(root, ShipOrnaments.BlobMesh(2f, 1f, 1f), iron, new Vector3(-1f + i, 3.4f, -3f - i * 2.5f), new Vector3(0.18f, 3.5f, 0.18f), Quaternion.Euler(-35f + i * 10f, i * 20f, 0f));
                return root;
            }
        }

        /// <summary>A kraken arm rises beside the target, rears up and slams down across its deck.</summary>
        class TentacleStrike : Strike
        {
            const float Rise = 0.8f, Hold = 0.25f, Slam = 0.22f, Sink = 0.9f;
            readonly Health target;
            readonly Vector3 side;
            Vector3 root;
            MeshFilter mf;
            bool hit;
            static Material skin;

            public TentacleStrike(Summons s, Health target, Vector3 pos)
            {
                this.target = target;
                Vector3 r = target ? target.transform.right : Vector3.right;
                side = Random.value < 0.5f ? r : -r;
                root = pos + side * 9f; root.y = OceanWaves.SeaLevel - 2f;
                if (skin == null) skin = ShipMaterials.Lit(new Color(0.07f, 0.2f, 0.24f), 0.55f);
                var go = new GameObject("Kraken Arm");
                rig = go.transform;
                mf = go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>().sharedMaterial = skin;
                FX.Splash(root, 2.4f);
                Sfx.Play(Sfx.Kind.CreatureSurface, root, 0.8f);
            }

            public override void Free()
            {
                if (mf && mf.sharedMesh) Object.Destroy(mf.sharedMesh);
                base.Free();
            }

            public override bool Tick(Summons s)
            {
                float t = T;
                if (t > Rise + Hold + Slam + Sink || rig == null) return false;
                if (!hit && target != null && !target.IsDead)
                {
                    Vector3 r = target.transform.position + side * 9f;
                    root = new Vector3(r.x, OceanWaves.SeaLevel - 2f, r.z);
                }
                Vector3 over = target != null ? target.transform.position - side * 3f : root - side * 12f;
                // How far up it reaches (0 under water, 1 full height) and how far over the deck it has swung.
                float up, swing;
                if (t < Rise) { up = Mathf.SmoothStep(0f, 1f, t / Rise); swing = 0f; }
                else if (t < Rise + Hold) { up = 1f; swing = 0.1f * Mathf.Sin((t - Rise) * 40f); }
                else if (t < Rise + Hold + Slam) { up = 1f; swing = Mathf.Pow((t - Rise - Hold) / Slam, 2f); }
                else { up = 1f - Mathf.SmoothStep(0f, 1f, (t - Rise - Hold - Slam) / Sink); swing = 1f; }
                float h = 26f * up;
                Vector3 top = root + Vector3.up * h + side * 2f;
                Vector3 down = new Vector3(over.x, OceanWaves.SeaLevel + 3f, over.z);
                Vector3 tip = Vector3.Lerp(top + side * 4f + Vector3.up * 4f, down, swing);
                Vector3 mid = Vector3.Lerp(root + Vector3.up * h * 0.55f, (root + down) * 0.5f + Vector3.up * 10f, swing);
                var pts = ShipOrnaments.Bez(root, mid, Vector3.Lerp(mid, tip, 0.6f), tip, 14);
                if (mf.sharedMesh) Object.Destroy(mf.sharedMesh);
                mf.sharedMesh = ShipOrnaments.TubeMesh(pts, f => Mathf.Lerp(1.9f, 0.25f, f), 9);
                if (!hit && t >= Rise + Hold + Slam)
                {
                    hit = true;
                    FX.Splash(down, 3f);
                    FX.Splinters(down + Vector3.up * 2f, Vector3.up, 1.5f);
                    Sfx.Play(Sfx.Kind.Wood, down, 1f);
                    Sfx.Play(Sfx.Kind.HeavySplash, down, 0.7f);
                    ShipCamera.Shake(down, 0.3f);
                    if (target != null)
                    {
                        s.Hurt(target, s.Damage(Summon.Kraken), target.transform.position + Vector3.up * 2f);
                        Knock(target, -side * 5f + Vector3.down * 2f, 0.4f);
                    }
                }
                return true;
            }
        }

        /// <summary>Zeus's lightning: a jagged bolt from the sky onto the target, a flash and a thunderclap.</summary>
        class BoltStrike : Strike
        {
            const float Life = 0.35f;
            readonly LineRenderer line;
            readonly Light flash;
            static Material mat;

            public BoltStrike(Summons s, Health target, Vector3 pos)
            {
                Vector3 at = target ? target.transform.position + Vector3.up * 6f : pos;
                rig = new GameObject("Zeus Bolt").transform;
                rig.position = at;
                line = rig.gameObject.AddComponent<LineRenderer>();
                if (mat == null) mat = ShipMaterials.Emissive(new Color(0.75f, 0.85f, 1f), 6f);
                line.sharedMaterial = mat;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.widthMultiplier = 1.4f;
                line.widthCurve = AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f);
                const int n = 14;
                line.positionCount = n;
                Vector3 sky = at + new Vector3(Random.Range(-25f, 25f), 160f, Random.Range(-25f, 25f));
                for (int i = 0; i < n; i++)
                {
                    float f = i / (float)(n - 1);
                    Vector3 p = Vector3.Lerp(sky, at, f);
                    if (i > 0 && i < n - 1) p += new Vector3(Random.Range(-6f, 6f), Random.Range(-3f, 3f), Random.Range(-6f, 6f)) * (1f - f * 0.5f);
                    line.SetPosition(i, p);
                }
                flash = rig.gameObject.AddComponent<Light>();
                flash.type = LightType.Point;
                flash.color = new Color(0.75f, 0.85f, 1f);
                flash.range = 120f;
                flash.intensity = 12f;
                flash.shadows = LightShadows.None;
                FX.Explosion(at, 0.8f);
                FX.Sparkle(at, 2.5f);
                Sfx.Play(Sfx.Kind.Thunder, at, 1f);
                Sfx.Play(Sfx.Kind.Explosion, at, 0.6f);
                ShipCamera.Shake(at, 0.3f);
                if (target != null) s.Hurt(target, s.Damage(Summon.Zeus), at);
            }

            public override bool Tick(Summons s)
            {
                float t = T / Life;
                if (t >= 1f || rig == null) return false;
                float k = (1f - t) * (Random.value < 0.3f ? 0.3f : 1f);   // flicker
                if (flash) flash.intensity = 12f * k;
                if (line) line.widthMultiplier = 1.4f * k;
                return true;
            }
        }

        /// <summary>A spectral galleon rises from the deep beside the captain, keeps pace and fires green volleys.</summary>
        class GhostShip
        {
            const float RiseTime = 2.2f, Off = 48f;
            readonly GameObject go;
            readonly float start, life;
            readonly float sideSign;
            readonly Light glow;
            static Material ghostMat;

            public GhostShip(Summons s, float life)
            {
                start = Time.time;
                this.life = life;
                sideSign = Random.value < 0.5f ? 1f : -1f;
                var t = s.transform;
                Vector3 at = t.position + t.right * sideSign * Off;
                go = ShipFactory.CreateHullVisual(at + Vector3.down * 25f, Quaternion.Euler(0f, t.eulerAngles.y, 0f), Navy.Ghost, ShipSize.Large);
                if (ghostMat == null) ghostMat = ShipMaterials.Emissive(new Color(0.35f, 0.95f, 0.65f), 0.9f);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = ghostMat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                var lg = new GameObject("Ghost Light");
                lg.transform.SetParent(go.transform, false);
                lg.transform.localPosition = Vector3.up * 10f;
                glow = lg.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.color = new Color(0.4f, 1f, 0.7f);
                glow.range = 60f;
                glow.intensity = 0f;
                glow.shadows = LightShadows.None;
                FX.Splash(at, 3f);
                FX.FoamPatch(at, 30f, 14, new Vector2(2f, 4f));
                Sfx.Play(Sfx.Kind.GhostMoan, at, 0.9f);
            }

            public void Free() { if (go) Object.Destroy(go); }

            float Rise(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / RiseTime)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - (life - RiseTime)) / RiseTime)));

            public bool Tick(Summons s)
            {
                float t = Time.time - start;
                if (t > life || go == null) return false;
                var ship = s.transform;
                float r = Rise(t);
                Vector3 want = ship.position + ship.right * sideSign * Off;
                want.y = OceanWaves.HeightAt(want) - 25f * (1f - r);
                float k = 1f - Mathf.Exp(-3f * Time.deltaTime);
                go.transform.position = Vector3.Lerp(go.transform.position, want, k);
                go.transform.rotation = Quaternion.Slerp(go.transform.rotation, Quaternion.Euler(Mathf.Sin(t * 0.7f) * 2f, ship.eulerAngles.y, Mathf.Sin(t * 0.9f) * 3f), k);
                if (glow) glow.intensity = 3.5f * r;
                if (Time.frameCount % 8 == 0 && r > 0.1f) FX.SplashSilent(go.transform.position + Random.insideUnitSphere * 10f, 0.5f);
                return true;
            }

            /// <summary>A broadside of green-glowing shot at the target (real shot, fired by the host).</summary>
            public void Volley(Summons s, Health target)
            {
                if (go == null || target == null) return;
                Vector3 from = go.transform.position + Vector3.up * 3f;
                Vector3 toT = Ballistics.FlatVec(target.transform.position - from);
                Vector3 side = toT.sqrMagnitude > 0.01f ? toT.normalized : go.transform.right;
                Sfx.Play(Sfx.Kind.Cannon, from, 0.9f);
                Sfx.Play(Sfx.Kind.GhostMoan, from, 0.3f);
                for (int i = 0; i < 6; i++)
                {
                    Vector3 muzzle = from + go.transform.forward * (-10f + i * 4f) + side * 4f;
                    FX.MuzzleFlash(muzzle, side, 1.2f);
                    if (!Net.IsAuthority || s.Owner == null) continue;
                    Vector3 aim = target.transform.position + Random.insideUnitSphere * 3f;
                    aim.y = OceanWaves.HeightAt(aim) + 1.5f;
                    var p = Projectile.Launch(muzzle, Ballistics.LaunchVelocity(muzzle, aim, 95f), s.Damage(Summon.Ghost), s.Owner.Health.team, Projectile.Kind.Cannonball);
                    p.Owner = s.Owner.Health;
                }
            }
        }

        static void Part(Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var go = new GameObject("Part");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
}
