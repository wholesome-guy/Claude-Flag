using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>
    /// Player weapons. The camera direction picks the battery:
    ///   look left/right -> broadside on that side, look forward -> chase cannons.
    /// Hold RMB to aim (shows white trajectory arcs); the battery locks until RMB is released. LMB always fires.
    /// Hold Q to aim the mortar through a spyglass or hold F to aim the swivel gun; LMB fires them while held.
    /// Look astern and LMB drops a barrel over the transom.
    /// Hold R for the ammunition wheel (<see cref="AmmoWheel"/>): point at a kind for any weapon and let go.
    /// The ram is a passive bow attachment (see ShipController).
    /// </summary>
    [RequireComponent(typeof(ShipBuilder), typeof(ShipController), typeof(Health))]
    public class ShipWeapons : MonoBehaviour
    {
        public enum AimZone { Front, Left, Right, Rear }

        public ShipCamera cam;

        [Header("Broadside")]
        public float broadsideReload = 3.2f;
        public float cannonSpeed = 80f;
        public float broadsideDamage = 9f;
        [Tooltip("How far (deg) the broadside can swing fore/aft of the beam. The camera is held to the same limit while aiming.")]
        public float maxBroadsideYaw = 50f;
        public float minElevation = -3f, maxElevation = 14f;

        [Header("Chase cannons")]
        public float chaseReload = 1.6f;
        public float chaseSpeed = 95f;
        public float chaseDamage = 14f;
        [Tooltip("How far (deg) the chase guns can swing off the bow. The camera is held to the same limit while aiming.")]
        public float chaseMaxYaw = 40f;
        [Tooltip("Look within this many degrees of the bow to pick the chase guns; further round picks a broadside.")]
        public float frontZoneAngle = 25f;

        [Header("Swivel gun")]
        public float swivelReload = 1f;
        public float swivelSpeed = 160f;
        public float swivelDamage = 22f;
        [Tooltip("Range to the target's hull, not its centre.")]
        public float swivelRange = 120f;
        public float swivelLockAngle = 25f;

        [Header("Upgrades")]
        [Tooltip("Cannon and chase shots set targets on fire.")]
        public bool fireShot;
        [Tooltip("Chain Shot card: broadside hits slow ships.")]
        public bool chainShot;
        [Tooltip("Carronades card: broadsides spread wider (the damage and shorter reach are set by the captain).")]
        public bool carronade;
        [Tooltip("Harpoon Gun card: the first bow gun of a volley fires a harpoon that reels the ship in.")]
        public bool harpoon;
        public float harpoonReload = 8f;
        [Tooltip("Rocket Battery card: swivels fire a spray of rockets.")]
        public bool rockets;
        public const int RocketsPerShot = 3;
        float nextHarpoon;
        public float HarpoonReady01 => Ready01(nextHarpoon, harpoonReload);

        // ---------- ammunition (hold R: the AmmoWheel) ----------
        // A card that adds a harpoon, rockets or shrapnel shells adds a second kind to that gun rather than replacing
        // the plain one. A new kind starts loaded, so the card is felt at once.
        public bool harpoonMode = true, rocketMode = true, clusterMode = true;
        public bool HarpoonOn => harpoon && harpoonMode;
        public bool RocketsOn => rockets && rocketMode;
        public bool ClusterOn => clusterMortar && clusterMode;

        /// <summary>The weapons with ammunition to choose, clockwise from the top of the wheel.</summary>
        public enum AmmoGun { Chase, Mortar, Barrel, Swivel }

        // Above AmmoNames, which reads it: static fields are filled in from the top.
        public static readonly string[] BarrelNames = { "FIRE", "FRAGMENT", "OIL", "FIRE SHIP", "SMOKE" };
        static readonly string[] GunNames = { "CHASE GUNS", "MORTAR", "BARRELS", "SWIVELS" };
        static readonly string[][] AmmoNames =
        {
            new[] { "ROUND SHOT", "HARPOON" }, new[] { "SHELLS", "SHRAPNEL SHELLS" }, BarrelNames, new[] { "SWIVEL SHOT", "ROCKETS" },
        };
        // The upgrade cards' pictures. The fire barrel comes with the ship, so it has no card: the HUD's barrel stands in.
        static readonly (string folder, string id)[][] AmmoIcons =
        {
            new[] { ("CardIcons", "chase"), ("CardIcons", "harpoon") },
            new[] { ("CardIcons", "mortar"), ("CardIcons", "shrapnel") },
            new[] { ("GunIcons", "barrel"), ("CardIcons", "fragkegs"), ("CardIcons", "oilcasks"), ("CardIcons", "fireship"), ("CardIcons", "smokepots") },
            new[] { ("CardIcons", "swivel"), ("CardIcons", "rockets") },
        };
        public static string GunName(AmmoGun g) => GunNames[(int)g];
        public static string AmmoName(AmmoGun g, int ammo) => AmmoNames[(int)g][ammo];
        public static (string folder, string id) AmmoIcon(AmmoGun g, int ammo) => AmmoIcons[(int)g][ammo];
        /// <summary>How many kinds this weapon could ever have.</summary>
        public static int AmmoKinds(AmmoGun g) => AmmoNames[(int)g].Length;

        /// <summary>Is the weapon aboard, and do we carry this kind for it? (0 is its plain shot.)</summary>
        public bool HasAmmo(AmmoGun g, int ammo) => g switch
        {
            AmmoGun.Chase => builder.ChaseCannons.Count > 0 && (ammo == 0 || harpoon),
            AmmoGun.Mortar => builder.Mortar != null && (ammo == 0 || clusterMortar),
            AmmoGun.Swivel => builder.Swivels.Count > 0 && (ammo == 0 || rockets),
            _ => HasBarrelRack && Carries(ammo),
        };

        /// <summary>Kinds aboard for this weapon now; 0 if we don't have the weapon.</summary>
        public int AmmoCount(AmmoGun g)
        {
            int n = 0;
            for (int i = 0; i < AmmoKinds(g); i++) if (HasAmmo(g, i)) n++;
            return n;
        }

        public int LoadedAmmo(AmmoGun g) => g switch
        {
            AmmoGun.Chase => HarpoonOn ? 1 : 0,
            AmmoGun.Mortar => ClusterOn ? 1 : 0,
            AmmoGun.Swivel => RocketsOn ? 1 : 0,
            _ => BarrelChoice,
        };

        /// <summary>Load this kind (the crew fires whatever is loaded, too).</summary>
        public void LoadAmmo(AmmoGun g, int ammo)
        {
            if (!HasAmmo(g, ammo) || LoadedAmmo(g) == ammo) return;
            switch (g)
            {
                case AmmoGun.Chase: harpoonMode = ammo == 1; break;
                case AmmoGun.Mortar: clusterMode = ammo == 1; break;
                case AmmoGun.Swivel: rocketMode = ammo == 1; break;
                default: BarrelChoice = ammo; break;
            }
            SayMode(GunName(g), AmmoName(g, ammo));
        }

        readonly AmmoWheel wheel = new();
        bool wheelUp;

        /// <summary>R held: the wheel is up and the mouse points at it. Let go: load what it points at.</summary>
        void UpdateWheel(Keyboard kb, Mouse mouse)
        {
            if (!wheelUp)
            {
                if (!kb.rKey.wasPressedThisFrame || !Tutorial.Allows(Tutorial.Control.Other)) return;
                if (!Carries(BarrelChoice)) NextBarrel();
                // It starts on the gun you're aiming.
                wheel.Open(this, MortarAiming ? AmmoGun.Mortar : SwivelAiming ? AmmoGun.Swivel : Aiming && Zone == AimZone.Front ? AmmoGun.Chase : AmmoGun.Barrel);
                wheelUp = AmmoWheel.IsOpen;
                return;
            }
            wheel.Steer(mouse.delta.ReadValue());
            if (!kb.rKey.isPressed) CloseWheel(true);
        }

        /// <summary>The gun the AMMO button is about: the one you're aiming or looking down, else the barrels.</summary>
        public AmmoGun GunInHand => MortarAiming ? AmmoGun.Mortar : SwivelAiming ? AmmoGun.Swivel
            : Zone == AimZone.Front && builder != null && builder.ChaseCannons.Count > 0 ? AmmoGun.Chase : AmmoGun.Barrel;

        /// <summary>The phone's AMMO button, both styles (Settings > Controls). HOLD: the wheel is up while it's held and
        /// the thumb's slide points at it; a quick tap loads the next kind for the gun in hand. TAP: a tap brings the
        /// wheel up, and a tap on a slice loads it.</summary>
        void UpdateTouchWheel()
        {
            bool tapStyle = GameSettings.AmmoTapWheel;
            if (!wheelUp)
            {
                if (!Tutorial.Allows(Tutorial.Control.Other)) return;
                if (!Carries(BarrelChoice)) NextBarrel();
                if (TouchControls.AmmoTapped && !tapStyle)
                {
                    var g = GunInHand;
                    int kinds = AmmoKinds(g);
                    for (int i = 1; i < kinds; i++)
                    {
                        int next = (LoadedAmmo(g) + i) % kinds;
                        if (HasAmmo(g, next)) { LoadAmmo(g, next); break; }
                    }
                }
                else if (tapStyle ? TouchControls.AmmoTapped : TouchControls.AmmoHeld)
                {
                    wheel.Open(this, GunInHand);
                    wheelUp = AmmoWheel.IsOpen;
                }
                return;
            }
            if (!tapStyle)
            {
                // Letting go keeps what it points at; the slide is turned into the mouse travel the wheel expects.
                wheel.Steer(TouchControls.AmmoDelta * 1.4f);
                if (!TouchControls.AmmoHeld) CloseWheel(true);
                return;
            }
            if (TouchControls.AmmoTapped) { CloseWheel(false); return; }
            bool onSlice = false;
            if (TouchControls.WheelPoint is Vector2 at) onSlice = wheel.Point(at);
            wheel.Steer(Vector2.zero);
            // Off the ring (or on its hub): put it away as it was.
            if (TouchControls.WheelReleased) CloseWheel(onSlice);
        }

        void CloseWheel(bool take)
        {
            if (!wheelUp) return;
            wheelUp = false;
            wheel.Close(take);
        }

        void OnDisable() => CloseWheel(false);

        /// <summary>For the note box at the top, a moment at a time: the ammunition just loaded, or who has the gun now.</summary>
        public string Note => Time.unscaledTime < noteUntil ? note : "";
        string note = "";
        float noteUntil = -1f;

        void Say(string text) { note = text; noteUntil = Time.unscaledTime + 1.5f; }

        string tookGun;   // the crewed gun you're aiming, or null

        /// <summary>Say so, by name, when you take a gun from the crew by aiming it and when you give it back.</summary>
        void SayWhoFires()
        {
            if (Submerged) return;
            string gun = Tutorial.Allows(Tutorial.Control.CrewGuns) ? CrewedGunAimed() : null;
            if (gun == tookGun) return;
            Say(gun != null ? gun + ": CAPTAIN FREE AIM" : tookGun + ": CREW AUTO FIRE");
            tookGun = gun;
        }

        string CrewedGunAimed()
        {
            if (MortarAiming) return autoMortar ? GunName(AmmoGun.Mortar) : null;
            if (SwivelAiming) return autoSwivel ? GunName(AmmoGun.Swivel) : null;
            if (!Aiming) return null;
            return Zone switch
            {
                AimZone.Front => autoChase ? GunName(AmmoGun.Chase) : null,
                AimZone.Left => autoBroadside ? "LEFT BROADSIDE" : null,
                AimZone.Right => autoBroadside ? "RIGHT BROADSIDE" : null,
                _ => null,   // the barrels have no crew
            };
        }

        /// <summary>The ammunition just chosen, in the note box at the top.</summary>
        void SayMode(string gun, string mode)
        {
            Say($"{gun}: {mode}");
            Sfx.Play(Sfx.Kind.Wood, transform.position, 0.5f, AmmoWheel.KnockPitch);
        }

        [Header("Auto-fire crews (upgrade cards)")]
        [Tooltip("Broadsides fire by themselves at enemies abeam.")]
        public bool autoBroadside;
        [Tooltip("Chase guns fire by themselves at enemies ahead.")]
        public bool autoChase;
        [Tooltip("Swivel guns fire by themselves at the nearest enemy in range.")]
        public bool autoSwivel;
        [Tooltip("The mortar fires by itself at enemies in range.")]
        public bool autoMortar;
        public float autoBroadsideRange = 200f, autoChaseRange = 240f;
        [Tooltip("Spotter card: aim at a ship within this range to mark it; crews fire at it first. 0 = no spotter.")]
        public float spotRange;

        /// <summary>Set by CaptainPerks: damage multiplier on every shot, chance of a second cannonball,
        /// and how far barrels are thrown.</summary>
        [System.NonSerialized] public float damageBoost = 1f, extraShotChance, barrelThrow = 1f;

        /// <summary>The ship you've marked for your crews (Spotter card), or null.</summary>
        public Health MarkedTarget { get; private set; }

        [Header("Mortar")]
        public float mortarReload = 7f;
        public float mortarDamage = 35f;
        public float mortarRadius = 10f;
        public float mortarMinRange = 50f, mortarMaxRange = 380f;
        public float mortarFlightTime = 3.2f;
        public int mortarShells = 3;
        [Tooltip("Shrapnel Shells card: shells burst over the target into a rain of fragments.")]
        public bool clusterMortar;

        /// <summary>A mortar shell's time in the air: long and high, and longer the further it goes.</summary>
        public float MortarFlight(float distance) => Mathf.Lerp(4.2f, 6.8f, Mathf.Clamp01(distance / Mathf.Max(1f, mortarMaxRange)));

        [Header("Barrels")]
        public bool hasBarrels = true;
        /// <summary>Bitmask of barrel kinds carried: 1 fire, 2 fragment, 4 oil, 8 fire ship, 16 smoke.</summary>
        public int barrelKinds = 1;
        public float barrelReload = 6f;
        public float barrelDamage = 18f;
        public float barrelDamageMul = 1f;
        public int barrelsPerDrop = 1;
        /// <summary>Which barrel goes over next: 0 fire, 1 fragment, 2 oil, 3 fire ship, 4 smoke.</summary>
        public int BarrelChoice { get; private set; }
        public float BarrelReady01 => Ready01(nextBarrel, barrelReload);
        public bool HasBarrelRack => hasBarrels && builder != null && builder.BarrelDrop != null;
        public const int BarrelKindCount = 5;

        public AimZone Zone { get; private set; }
        public bool Aiming { get; private set; }
        public bool MortarAiming { get; private set; }
        /// <summary>When the player last lobbed a mortar shell by hand (Q + click); the tutorial waits for one.</summary>
        public float LastHandMortar { get; private set; } = -99f;
        /// <summary>Shots the player fired by hand, per weapon (the tutorial asks for three of each).</summary>
        public int HandBroadsides { get; private set; }
        public int HandSwivels { get; private set; }
        public int HandMortars { get; private set; }
        public bool SwivelAiming { get; private set; }
        public Vector3 MortarPoint { get; private set; }
        public Health SwivelTarget { get; private set; }
        /// <summary>True when the swivel target is close enough to fire at.</summary>
        public bool SwivelInRange { get; private set; }
        public float ElevationDeg { get; private set; }

        public float LeftReady01 => Ready01(nextLeft, broadsideReload);
        public float RightReady01 => Ready01(nextRight, broadsideReload);
        public float ChaseReady01 => Ready01(nextChase, chaseReload);
        public float SwivelReady01 => Ready01(nextSwivel, swivelReload);
        public float MortarReady01 => Ready01(nextMortar, mortarReload);

        ShipBuilder builder;
        ShipController ship;
        Health health;
        float nextLeft, nextRight, nextChase, nextSwivel, nextMortar, nextBarrel;
        bool wasLocked;
        [Header("Aim preview")]
        public float arcWidth = 0.28f;
        [Tooltip("Camera distance behind the bow / side viewpoint while aiming.")]
        public float chaseViewDistance = 9f;
        public float broadsideViewDistance = 6f;
        [Tooltip("Debug: keep the aim arcs visible without holding RMB.")]
        public bool debugAlwaysAim;

        AimSheet sheet;   // every gun's flight path joined into one see-through sheet
        LineRenderer ring;
        // The other aim style (Settings > Aim guide > LINES): a white line per gun and a circle where it lands.
        readonly List<LineRenderer> arcs = new(), splashes = new();
        static readonly List<Vector3> arcPoints = new();
        [Tooltip("Radius (m) of the landing circle each gun's line ends in (LINES aim guide).")]
        public float splashRadius = 3f;

        static float Ready01(float next, float reload) => Mathf.Clamp01(1f - (next - Time.time) / reload);

        void Start()
        {
            builder = GetComponent<ShipBuilder>();
            ship = GetComponent<ShipController>();
            health = GetComponent<Health>();
            builder.EnsureBuilt();
            if (cam == null && Camera.main) cam = Camera.main.GetComponent<ShipCamera>();

            EnsureArcs();
            ring = MakeLine("Mortar Ring", FX.LineMaterial, 0.7f, new Color(1f, 0.3f, 0.2f, 0.95f), new Color(1f, 0.3f, 0.2f, 0.95f), true);
            builder.Rebuilt += EnsureArcs; // a bigger hull may carry more guns
        }

        /// <summary>The aim preview: one sheet for whichever battery is aimed.</summary>
        void EnsureArcs()
        {
            if (sheet == null) sheet = AimSheet.Create("Aim Sheet");
            int lines = Mathf.Max(builder.LeftCannons.Count, builder.RightCannons.Count, builder.ChaseCannons.Count, 1);
            while (arcs.Count < lines)
            {
                arcs.Add(MakeLine("Aim Arc", FX.LineMaterial, arcWidth, new Color(1f, 1f, 1f, 0.95f), new Color(1f, 1f, 1f, 0.75f), false));
                var c = new Color(1f, 1f, 1f, 0.85f);
                splashes.Add(MakeLine("Aim Splash", FX.LineMaterial, arcWidth * 0.7f, c, c, true));
            }
        }

        static LineRenderer MakeLine(string name, Material mat, float width, Color a, Color b, bool loop)
        {
            var lr = new GameObject(name).AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.widthMultiplier = width;
            lr.startColor = a;
            lr.endColor = b;
            lr.loop = loop;
            lr.numCapVertices = 3;
            lr.positionCount = loop ? 24 : 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        void OnDestroy()
        {
            if (sheet) Destroy(sheet.gameObject);
            if (ring) Destroy(ring.gameObject);
            foreach (var a in arcs) if (a) Destroy(a.gameObject);
            foreach (var a in splashes) if (a) Destroy(a.gameObject);
        }

        void Update()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            bool touch = TouchControls.On;
            bool locked = touch || Cursor.lockState == CursorLockMode.Locked;
            // Not while dived under (the shot would burst on the surface right above us).
            bool canFire = locked && wasLocked && !health.IsDead && cam != null && !Submerged;
            wasLocked = locked;

            if ((!touch && (mouse == null || kb == null)) || cam == null || health.IsDead || GameUI.Blocking)
            {
                CloseWheel(false);
                Aiming = MortarAiming = SwivelAiming = false;
                tookGun = null;
                SwivelTarget = null;
                SwivelInRange = false;
                if (cam) { cam.aiming = false; cam.spyglass = false; cam.ClearAimView(); cam.ClearYawLimit(); }
                HidePreviews();
                return;
            }

            bool aimHeld = touch ? TouchControls.Aim : mouse.rightButton.isPressed;
            UpdateMark(aimHeld);

            // The battery is picked when you start aiming and stays locked until you let go of RMB,
            // so swinging the camera while aiming never switches guns.
            // You can only aim a battery the ship actually has (no chase guns = nothing to aim forward).
            bool wantAim = (aimHeld && Tutorial.Allows(Tutorial.Control.Aim)) || debugAlwaysAim;
            if (!wantAim || !Aiming) Zone = ComputeZone();
            Aiming = wantAim && HasBattery(Zone);
            ElevationDeg = Mathf.Lerp(maxElevation, minElevation, Mathf.InverseLerp(-12f, 28f, cam.Pitch));

            // Hold Q = aim the mortar, hold F = aim the swivel gun. LMB fires whatever is being aimed.
            // On a phone a tap on the ship card picks either, until it's tapped again.
            MortarAiming = (touch ? TouchControls.Mode == TouchControls.GunMode.Mortar : kb.qKey.isPressed) && builder.Mortar != null && Tutorial.Allows(Tutorial.Control.Mortar);
            SwivelAiming = !MortarAiming && (touch ? TouchControls.Mode == TouchControls.GunMode.Swivel : kb.fKey.isPressed) && builder.Swivels.Count > 0 && Tutorial.Allows(Tutorial.Control.Swivel);
            SayWhoFires();
            AutoFire();   // after the aiming, so the crew leaves the gun you've just taken
            if (MortarAiming) MortarPoint = ComputeMortarPoint();
            SwivelTarget = SwivelAiming ? FindSwivelTarget() : null;
            SwivelInRange = SwivelTarget != null && SwivelDistance(SwivelTarget) <= swivelRange;

            cam.aiming = Aiming || MortarAiming || SwivelAiming;
            cam.spyglass = MortarAiming;
            if (MortarAiming)
            {
                // Zoom so the strike circle stays a useful size however far away it is.
                float d = Ballistics.FlatDistance(MortarPoint, transform.position);
                cam.spyglassFov = Mathf.Lerp(36f, 11f, Mathf.InverseLerp(mortarMinRange, mortarMaxRange, d));
            }
            if (touch) UpdateTouchWheel(); else UpdateWheel(kb, mouse);
            UpdateAimView();
            bool fire = canFire && !wheelUp && (touch ? TouchControls.FirePressed : mouse.leftButton.wasPressedThisFrame) && Tutorial.Allows(Tutorial.Control.Fire);

            if (fire && MortarAiming)
            {
                if (Time.time >= nextMortar) { LastHandMortar = Time.time; HandMortars++; StartCoroutine(FireMortar(MortarPoint)); }
            }
            else if (fire && SwivelAiming)
            {
                if (SwivelInRange && Time.time >= nextSwivel)
                {
                    nextSwivel = Time.time + swivelReload;
                    HandSwivels++;
                    FireSwivel(SwivelTarget);
                }
            }
            else if (fire)
            {
                switch (Zone)
                {
                    case AimZone.Left:
                        if (Time.time >= nextLeft && builder.LeftCannons.Count > 0) { nextLeft = Time.time + broadsideReload; HandBroadsides++; StartCoroutine(FireBroadside(builder.LeftCannons)); }
                        break;
                    case AimZone.Right:
                        if (Time.time >= nextRight && builder.RightCannons.Count > 0) { nextRight = Time.time + broadsideReload; HandBroadsides++; StartCoroutine(FireBroadside(builder.RightCannons)); }
                        break;
                    case AimZone.Front:
                        if (Time.time >= nextChase && builder.ChaseCannons.Count > 0) { nextChase = Time.time + chaseReload; StartCoroutine(FireChase()); }
                        break;
                    case AimZone.Rear:
                        if (Time.time >= nextBarrel && HasBarrelRack) { nextBarrel = Time.time + barrelReload; StartCoroutine(DropBarrels()); }
                        break;
                }
            }


            UpdatePreviews();
        }

        /// <summary>Does the ship carry guns that fire into this zone?</summary>
        public bool HasBattery(AimZone zone) => zone switch
        {
            AimZone.Left => builder.LeftCannons.Count > 0,
            AimZone.Right => builder.RightCannons.Count > 0,
            AimZone.Front => builder.ChaseCannons.Count > 0,
            _ => HasBarrelRack,
        };

        // ---------- barrels ----------

        bool Carries(int choice) => (barrelKinds & (1 << choice)) != 0;

        /// <summary>The next kind of barrel you carry, for when the chosen one is gone.</summary>
        void NextBarrel()
        {
            for (int i = 1; i <= BarrelKindCount; i++)
            {
                int c = (BarrelChoice + i) % BarrelKindCount;
                if (Carries(c)) { BarrelChoice = c; return; }
            }
        }

        IEnumerator DropBarrels()
        {
            if (!Carries(BarrelChoice)) NextBarrel();
            var kind = (Projectile.Kind)((int)Projectile.Kind.BarrelFire + BarrelChoice);
            for (int i = 0; i < Mathf.Max(1, barrelsPerDrop); i++)
            {
                if (health.IsDead || builder.BarrelDrop == null) yield break;
                Vector3 from = builder.BarrelDrop.position;
                // Tossed over the stern, a little to either side when several go at once.
                Vector3 side = transform.right * (barrelsPerDrop > 1 ? (i - (barrelsPerDrop - 1) * 0.5f) * 2.5f : 0f);
                Vector3 v = Ballistics.Flat(-transform.forward) * 5f * barrelThrow + Vector3.up * (3.5f + 2.5f * (barrelThrow - 1f)) + side + ShipFlatVelocity() * 0.4f;
                var p = Projectile.Launch(from, v, barrelDamage * barrelDamageMul * damageBoost, health.team, kind);
                p.Owner = health;
                Sfx.Play(Sfx.Kind.Mortar, from, 0.35f);
                yield return new WaitForSeconds(0.25f);
            }
        }

        /// <summary>
        /// Which battery the view points at. Uses where the mouse is taking the camera (not the smoothed camera),
        /// so the guns switch as soon as you look. With chase guns the bow cone is narrow; without them there's
        /// no bow cone at all: just ahead keeps the last broadside, and a small turn either way picks a side.
        /// </summary>
        AimZone ComputeZone()
        {
            float a = Mathf.DeltaAngle(transform.eulerAngles.y, cam.TargetYaw);
            float abs = Mathf.Abs(a);
            if (abs >= 155f) return AimZone.Rear;
            bool chasers = HasBattery(AimZone.Front);
            float bowCone = chasers ? frontZoneAngle : 8f;
            if (abs <= bowCone)
                return chasers ? AimZone.Front : (Zone == AimZone.Left || Zone == AimZone.Right ? Zone : AimZone.Front);
            return a > 0f ? AimZone.Right : AimZone.Left;
        }

        Vector3 ShipFlatVelocity()
        {
            Vector3 v = ship.Body ? ship.Body.linearVelocity : Vector3.zero;
            v.y = 0f;
            return v;
        }

        // ---------- broadside ----------

        Vector3 BroadsideVelocity(Transform muzzle, bool withSpread)
        {
            Vector3 side = Ballistics.Flat(muzzle.forward);
            float yaw = Mathf.Clamp(Vector3.SignedAngle(side, Ballistics.Flat(cam.transform.forward), Vector3.up), -maxBroadsideYaw, maxBroadsideYaw);
            float elev = ElevationDeg;
            float speed = cannonSpeed;
            if (withSpread)
            {
                float k = carronade ? 2.6f : 1f;   // carronades: short, fat and wild
                yaw += Random.Range(-1.2f, 1.2f) * k;
                elev += Random.Range(-0.8f, 0.8f) * k;
                speed *= Random.Range(0.97f, 1.03f);
            }
            Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * side;
            float e = elev * Mathf.Deg2Rad;
            return (dir * Mathf.Cos(e) + Vector3.up * Mathf.Sin(e)) * speed + ShipFlatVelocity();
        }

        IEnumerator FireBroadside(List<Transform> cannons)
        {
            // A snapshot: a refit mid-volley rebuilds the cannon lists (and destroys the old muzzles).
            foreach (var muzzle in cannons.ToArray())
            {
                if (health.IsDead) yield break;
                if (muzzle == null) continue;
                Vector3 v = BroadsideVelocity(muzzle, true);
                Shoot(muzzle.position, v, broadsideDamage, Projectile.Kind.Cannonball, 1f, 0f, carronade ? 0.1f : 0.06f, broadside: true);
                yield return new WaitForSeconds(Random.Range(0.05f, 0.11f));
            }
        }

        // ---------- chase ----------

        Vector3 ChaseAimPoint()
        {
            Ray r = new Ray(cam.transform.position, cam.transform.forward);
            foreach (var hit in SortedHits(r, 450f))
            {
                var h = Health.Of(hit.collider);
                if (h == health) continue;
                return hit.point;
            }
            return WaterPoint(r, 30f, 300f);
        }

        Vector3 ChaseVelocity(Transform muzzle, Vector3 target, bool withSpread)
        {
            Vector3 fwd = Ballistics.Flat(transform.forward);
            Vector3 flat = Ballistics.Flat(target - muzzle.position);
            float limit = chaseMaxYaw + 5f; // slack: the camera sits off to one side, so let it reach its limit first
            float yaw = Mathf.Clamp(Vector3.SignedAngle(fwd, flat, Vector3.up), -limit, limit);
            Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * fwd;
            float dist = Vector3.Distance(new Vector3(target.x, 0f, target.z), new Vector3(muzzle.position.x, 0f, muzzle.position.z));
            Vector3 clamped = muzzle.position + dir * dist;
            clamped.y = target.y;
            Vector3 v = Ballistics.LaunchVelocity(muzzle.position, clamped, chaseSpeed);
            if (withSpread) v = Quaternion.Euler(Random.Range(-0.5f, 0.5f), Random.Range(-0.6f, 0.6f), 0f) * v;
            return v + ShipFlatVelocity();
        }

        IEnumerator FireChase()
        {
            Vector3 target = ChaseAimPoint();
            bool harpoonUp = TakeHarpoon();
            foreach (var muzzle in builder.ChaseCannons.ToArray())
            {
                if (muzzle == null) continue;
                var kind = harpoonUp ? Projectile.Kind.Harpoon : Projectile.Kind.Cannonball;
                harpoonUp = false;   // the first gun throws the harpoon, the rest fire balls
                Shoot(muzzle.position, ChaseVelocity(muzzle, target, true), chaseDamage, kind, 1f, 0f, 0.04f);
                yield return new WaitForSeconds(0.12f);
            }
        }

        /// <summary>Harpoon Gun: is a harpoon loaded? Takes it if so (it reloads on its own, slower than the balls).</summary>
        bool TakeHarpoon()
        {
            if (!HarpoonOn || Time.time < nextHarpoon) return false;
            nextHarpoon = Time.time + harpoonReload;
            return true;
        }

        // ---------- swivel ----------

        Health FindSwivelTarget()
        {
            Health best = null;
            float bestAngle = swivelLockAngle;
            Vector3 camPos = cam.transform.position, camFwd = cam.transform.forward;
            foreach (var h in Health.All)
            {
                if (!IsFoe(h)) continue;
                Vector3 c = TargetCenter(h);
                // Also pick ships a little out of range, so the HUD can show them greyed out.
                if (SwivelDistance(h) > swivelRange * 2f) continue;
                float a = Vector3.Angle(camFwd, c - camPos);
                if (a < bestAngle) { bestAngle = a; best = h; }
            }
            return best;
        }

        /// <summary>Distance from this ship to the nearest point of the target's hull.</summary>
        float SwivelDistance(Health h)
        {
            var col = h.HullCollider;
            Vector3 p = col ? col.ClosestPoint(transform.position) : h.transform.position;
            return Vector3.Distance(p, transform.position);
        }

        public static Vector3 TargetCenter(Health h)
        {
            // The Leviathan's hull is hidden and shots pass through it: aim at its body.
            if (h.TryGetComponent(out LeviathanBoss lv) && lv.TryAimPoint(out var body)) return body + Vector3.up * 1.2f;
            var col = h.HullCollider;
            return col ? col.bounds.center + Vector3.up * 1.2f : h.transform.position + Vector3.up * 2f;
        }

        void FireSwivel(Health target)
        {
            Vector3 aim = TargetCenter(target);
            Transform best = null;
            float bestD = float.MaxValue;
            foreach (var s in builder.Swivels)
            {
                float d = (s.position - aim).sqrMagnitude;
                if (d < bestD) { bestD = d; best = s; }
            }
            Vector3 from = best ? best.position : transform.position + Vector3.up * 4f;
            float t = Vector3.Distance(from, aim) / swivelSpeed;
            aim += target.Velocity * t;   // enemies are kinematic copies on a co-op client
            if (RocketsOn) { FireRockets(from, aim, target); return; }
            Vector3 v = Ballistics.LaunchVelocity(from, aim, swivelSpeed);
            Shoot(from, v, swivelDamage, Projectile.Kind.Swivel, 0.4f, 0f, 0f);
        }

        /// <summary>Rocket Battery: a hissing spray of rockets in place of the swivel ball. Each is weaker than the
        /// ball, but bursts, sets fire, and some always go wide.</summary>
        void FireRockets(Vector3 from, Vector3 aim, Health target)
        {
            const float speed = 115f;
            for (int i = 0; i < RocketsPerShot; i++)
            {
                Vector3 v = Ballistics.LaunchVelocity(from, aim + Random.insideUnitSphere * 4f, speed);
                v = Quaternion.Euler(Random.Range(-2.5f, 1f), Random.Range(-5f, 5f), 0f) * v;
                FX.MuzzleFlash(from, v.normalized, 0.6f);
                var p = Projectile.Launch(from, v + ShipFlatVelocity(), swivelDamage * 0.55f * damageBoost, health.team, Projectile.Kind.Rocket, 7f);
                p.Owner = health;
                p.Incendiary = true;
            }
            Sfx.Play(Sfx.Kind.Mortar, from, 0.45f);
        }

        // ---------- mortar ----------

        Vector3 ComputeMortarPoint()
        {
            Ray r = new Ray(cam.transform.position, cam.transform.forward);
            Vector3 p = WaterPoint(r, 0f, mortarMaxRange + 400f);
            Vector3 origin = transform.position;
            Vector3 off = p - origin;
            off.y = 0f;
            float d = Mathf.Clamp(off.magnitude, mortarMinRange, mortarMaxRange);
            Vector3 flat = off.sqrMagnitude > 0.01f ? off.normalized : Ballistics.Flat(transform.forward);
            Vector3 result = origin + flat * d;
            result.y = OceanWaves.HeightAt(result);
            return result;
        }

        IEnumerator FireMortar(Vector3 target)
        {
            nextMortar = Time.time + mortarReload;
            for (int i = 0; i < mortarShells; i++)
            {
                if (health.IsDead) yield break;
                Vector2 rnd = Random.insideUnitCircle * mortarRadius * 0.5f;
                Vector3 p = target + new Vector3(rnd.x, 0f, rnd.y);
                p.y = OceanWaves.SeaLevel;
                if (builder.Mortar == null) yield break;   // refitted away mid-salvo
                Vector3 from = builder.Mortar.position;
                float flight = MortarFlight(Ballistics.FlatDistance(p, from));
                Vector3 v = Ballistics.VelocityForTime(from, p, flight * Random.Range(0.97f, 1.03f));
                FX.MuzzleFlash(from, v.normalized, 1.3f);
                Sfx.Play(Sfx.Kind.Mortar, from, 1f);
                var shell = Projectile.Launch(from, v, mortarDamage * damageBoost, health.team, Projectile.Kind.Mortar, mortarRadius);
                shell.Owner = health;
                shell.Cluster = ClusterOn;
                shell.Incendiary = fireShot;
                if (ship.Body) ship.Body.AddForceAtPosition(Vector3.down * ship.Body.mass * 0.6f, from, ForceMode.Impulse);
                yield return new WaitForSeconds(0.3f);
            }
        }

        // ---------- auto-fire crews ----------

        /// <summary>Crews fire any gun they man as soon as it's loaded and an enemy is in its arc.
        /// They share the reload with your own shots. The gun you're aiming is yours: they leave it alone until you
        /// stop aiming, and keep firing the others.</summary>
        void AutoFire()
        {
            if (!(autoBroadside || autoChase || autoSwivel || autoMortar) || Submerged) return;
            if (!Tutorial.Allows(Tutorial.Control.CrewGuns)) return;   // the gun lessons are the player's own
            Vector3 pos = transform.position;
            Vector3 fwd = Ballistics.Flat(transform.forward);
            // What LMB would fire: Q and F come before the battery RMB aims.
            bool battery = Aiming && !MortarAiming && !SwivelAiming;
            bool Mine(AimZone z) => battery && Zone == z;

            if (autoBroadside)
            {
                if (!Mine(AimZone.Left) && Time.time >= nextLeft && builder.LeftCannons.Count > 0)
                {
                    var t = Prefer(NearestEnemy(pos, autoBroadsideRange, -transform.right, maxBroadsideYaw), autoBroadsideRange, -transform.right, maxBroadsideYaw);
                    if (t) { nextLeft = Time.time + broadsideReload; StartCoroutine(AutoVolley(builder.LeftCannons, t, cannonSpeed, broadsideDamage, 0.06f)); }
                }
                if (!Mine(AimZone.Right) && Time.time >= nextRight && builder.RightCannons.Count > 0)
                {
                    var t = Prefer(NearestEnemy(pos, autoBroadsideRange, transform.right, maxBroadsideYaw), autoBroadsideRange, transform.right, maxBroadsideYaw);
                    if (t) { nextRight = Time.time + broadsideReload; StartCoroutine(AutoVolley(builder.RightCannons, t, cannonSpeed, broadsideDamage, 0.06f)); }
                }
            }
            if (autoChase && !Mine(AimZone.Front) && Time.time >= nextChase && builder.ChaseCannons.Count > 0)
            {
                var t = Prefer(NearestEnemy(pos, autoChaseRange, fwd, chaseMaxYaw), autoChaseRange, fwd, chaseMaxYaw);
                if (t) { nextChase = Time.time + chaseReload; StartCoroutine(AutoVolley(builder.ChaseCannons, t, chaseSpeed, chaseDamage, 0.04f)); }
            }
            if (autoSwivel && !SwivelAiming && Time.time >= nextSwivel && builder.Swivels.Count > 0)
            {
                Health best = null;
                float bestD = swivelRange;
                foreach (var h in Health.All)
                {
                    if (!IsFoe(h)) continue;
                    float d = SwivelDistance(h);
                    if (d < bestD) { bestD = d; best = h; }
                }
                if (MarkedTarget != null && IsFoe(MarkedTarget) && SwivelDistance(MarkedTarget) <= swivelRange) best = MarkedTarget;
                if (best) { nextSwivel = Time.time + swivelReload; FireSwivel(best); }
            }
            if (autoMortar && !MortarAiming && Time.time >= nextMortar && builder.Mortar != null)
            {
                var t = Prefer(NearestEnemy(pos, mortarMaxRange, Vector3.zero, 180f, mortarMinRange), mortarMaxRange, Vector3.zero, 180f, mortarMinRange);
                if (t)
                {
                    Vector3 p = t.transform.position;
                    p += Ballistics.FlatVec(t.Velocity) * MortarFlight(Ballistics.FlatDistance(p, transform.position)) * 0.9f;
                    p.y = OceanWaves.HeightAt(p);
                    StartCoroutine(FireMortar(p));
                }
            }
        }

        /// <summary>Spotter: the ship under the crosshair (wider cone while aiming) becomes the marked target.
        /// It stays marked until it sinks, drifts out of range, or you aim at another ship.</summary>
        void UpdateMark(bool aiming)
        {
            if (spotRange <= 0f) { MarkedTarget = null; return; }
            if (MarkedTarget != null && (!IsFoe(MarkedTarget) ||
                Vector3.Distance(MarkedTarget.transform.position, transform.position) > spotRange * 1.2f))
                MarkedTarget = null;

            float cone = aiming ? 12f : 5f;
            Vector3 camPos = cam.transform.position, camFwd = cam.transform.forward;
            Health best = null;
            float bestAngle = cone;
            foreach (var h in Health.All)
            {
                if (!IsFoe(h)) continue;
                if (Vector3.Distance(h.transform.position, transform.position) > spotRange) continue;
                float a = Vector3.Angle(camFwd, TargetCenter(h) - camPos);
                if (a < bestAngle) { bestAngle = a; best = h; }
            }
            if (best != null) MarkedTarget = best;
        }

        /// <summary>The marked ship if it's in this gun's arc and range, else the given fallback.</summary>
        Health Prefer(Health fallback, float range, Vector3 dir, float arc, float minRange = 0f)
        {
            var m = MarkedTarget;
            if (m == null || !IsFoe(m)) return fallback;
            Vector3 to = m.transform.position - transform.position;
            to.y = 0f;
            float d = to.magnitude;
            if (d > range || d < minRange) return fallback;
            if (dir.sqrMagnitude > 0.01f && Vector3.Angle(Ballistics.Flat(dir), to) > arc) return fallback;
            return m;
        }

        // Not ships that can't be hit right now (dived, mid-entrance) or that are hidden from us (a ghost's veil).
        bool IsFoe(Health h) => h != null && h != health && !h.IsDead && h.team != health.team
            && !ShipAbility.Protected(h) && !DramaticEntry.Protects(h) && !GhostVeil.Hidden(h);

        // Dived under = more than 3 m below the sea surface right here. Measured from the local surface, not from
        // sea level: in windy weather and storms a wave trough is 4-5 m deep and the ship riding it is not under.
        bool Submerged
        {
            get
            {
                if (submergedFrame != Time.frameCount)
                {
                    submergedFrame = Time.frameCount;
                    Vector3 p = transform.position;
                    submerged = p.y < OceanWaves.HeightAt(p) - 3f;
                }
                return submerged;
            }
        }
        int submergedFrame = -1;
        bool submerged;

        /// <summary>The nearest enemy within <paramref name="range"/>, and within <paramref name="arc"/> degrees of
        /// <paramref name="dir"/> (pass a zero dir for any bearing).</summary>
        Health NearestEnemy(Vector3 from, float range, Vector3 dir, float arc, float minRange = 0f)
        {
            Health best = null;
            float bestD = range;
            bool anyBearing = dir.sqrMagnitude < 0.01f;
            Vector3 flatDir = anyBearing ? Vector3.zero : Ballistics.Flat(dir);
            foreach (var h in Health.All)
            {
                if (!IsFoe(h)) continue;
                Vector3 to = h.transform.position - from;
                to.y = 0f;
                float d = to.magnitude;
                if (d >= bestD || d < minRange) continue;
                if (!anyBearing && Vector3.Angle(flatDir, to) > arc) continue;
                bestD = d;
                best = h;
            }
            return best;
        }

        public enum BotGun { Left, Right, Chase, Swivel }

        /// <summary>Playtest bot: fire a battery at a target like a player would (leading it, with a
        /// human's aim error). False if that battery is missing or reloading.</summary>
        public bool BotFire(BotGun gun, Health target, float aimError = 2.5f)
        {
            if (target == null || health.IsDead || GameUI.Blocking) return false;
            switch (gun)
            {
                case BotGun.Left:
                    if (Time.time < nextLeft || builder.LeftCannons.Count == 0) return false;
                    nextLeft = Time.time + broadsideReload;
                    StartCoroutine(AutoVolley(builder.LeftCannons, target, cannonSpeed, broadsideDamage, 0.06f, aimError));
                    return true;
                case BotGun.Right:
                    if (Time.time < nextRight || builder.RightCannons.Count == 0) return false;
                    nextRight = Time.time + broadsideReload;
                    StartCoroutine(AutoVolley(builder.RightCannons, target, cannonSpeed, broadsideDamage, 0.06f, aimError));
                    return true;
                case BotGun.Chase:
                    if (Time.time < nextChase || builder.ChaseCannons.Count == 0) return false;
                    nextChase = Time.time + chaseReload;
                    StartCoroutine(AutoVolley(builder.ChaseCannons, target, chaseSpeed, chaseDamage, 0.04f, aimError));
                    return true;
                default:
                    if (Time.time < nextSwivel || builder.Swivels.Count == 0 || SwivelDistance(target) > swivelRange) return false;
                    nextSwivel = Time.time + swivelReload;
                    FireSwivel(target);
                    return true;
            }
        }

        public bool HasGun(BotGun gun) => gun switch
        {
            BotGun.Left => builder.LeftCannons.Count > 0,
            BotGun.Right => builder.RightCannons.Count > 0,
            BotGun.Chase => builder.ChaseCannons.Count > 0,
            _ => builder.Swivels.Count > 0,
        };

        /// <summary>A volley from <paramref name="guns"/>, each gun leading the target.</summary>
        IEnumerator AutoVolley(List<Transform> guns, Health target, float speed, float damage, float recoil, float aimError = 1f)
        {
            bool broadside = guns == builder.LeftCannons || guns == builder.RightCannons;
            bool harpoonUp = guns == builder.ChaseCannons && TakeHarpoon();
            if (broadside && carronade) aimError *= 1.8f;
            foreach (var muzzle in guns.ToArray())
            {
                if (health.IsDead || target == null || target.IsDead) yield break;
                if (muzzle == null) continue;
                Vector3 aim = TargetCenter(target) - Vector3.up * 1.2f;
                Vector3 shipV = ShipFlatVelocity();
                Vector3 tv = target.Velocity;
                float t = Vector3.Distance(muzzle.position, aim) / speed;
                aim += (new Vector3(tv.x, 0f, tv.z) - shipV) * t;
                Vector3 v = Ballistics.LaunchVelocity(muzzle.position, aim, speed);
                // Crews aren't perfect.
                v = Quaternion.Euler(Random.Range(-0.8f, 0.8f) * aimError, Random.Range(-1.5f, 1.5f) * aimError, 0f) * v;
                Shoot(muzzle.position, v + shipV, damage, harpoonUp ? Projectile.Kind.Harpoon : Projectile.Kind.Cannonball, 1f, 0f, recoil, broadside);
                harpoonUp = false;
                yield return new WaitForSeconds(Random.Range(0.05f, 0.11f));
            }
        }

        /// <summary>Ram and Reload card: every gun loaded at once.</summary>
        public void ReloadAll()
        {
            nextLeft = nextRight = nextChase = nextSwivel = nextMortar = nextBarrel = Time.time;
        }

        /// <summary>Gust Gunners card: both broadsides loaded at once.</summary>
        public void ReloadBroadsides() => nextLeft = nextRight = Time.time;

        // ---------- shared ----------

        void Shoot(Vector3 from, Vector3 velocity, float damage, Projectile.Kind kind, float fxScale, float splash, float recoil, bool broadside = false)
        {
            FX.MuzzleFlash(from, velocity.normalized, fxScale);
            damage *= damageBoost;
            var p = Projectile.Launch(from, velocity, damage, health.team, kind, splash);
            p.Owner = health;
            p.Incendiary = fireShot && kind == Projectile.Kind.Cannonball;
            p.Chain = chainShot && broadside && kind == Projectile.Kind.Cannonball;
            if (kind == Projectile.Kind.Harpoon) Sfx.Play(Sfx.Kind.Wood, from, 0.7f);
            // Double Load: now and then a cannon has a second ball in it.
            if (kind == Projectile.Kind.Cannonball && extraShotChance > 0f && Random.value < extraShotChance)
            {
                var v2 = Quaternion.Euler(Random.Range(-0.6f, 0.6f), Random.Range(-1.5f, 1.5f), 0f) * velocity;
                var p2 = Projectile.Launch(from, v2 * Random.Range(0.96f, 1.02f), damage, health.team, kind, splash);
                p2.Owner = health;
                p2.Incendiary = p.Incendiary;
                p2.Chain = p.Chain;
            }
            if (recoil > 0f && ship.Body)
                ship.Body.AddForceAtPosition(-velocity.normalized * ship.Body.mass * recoil, from, ForceMode.Impulse);
        }

        static RaycastHit[] SortedHits(Ray r, float dist)
        {
            var hits = Physics.RaycastAll(r, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            return hits;
        }

        static Vector3 WaterPoint(Ray r, float minDist, float maxDist)
        {
            float sea = OceanWaves.SeaLevel;
            if (r.direction.y < -0.01f)
            {
                float t = (r.origin.y - sea) / -r.direction.y;
                return r.GetPoint(Mathf.Clamp(t, minDist, maxDist));
            }
            Vector3 p = r.origin + Ballistics.Flat(r.direction) * maxDist;
            p.y = sea;
            return p;
        }

        // ---------- previews ----------

        void HidePreviews()
        {
            if (sheet) sheet.Hide();
            if (ring) ring.enabled = false;
            foreach (var a in arcs) if (a) a.enabled = false;
            foreach (var a in splashes) if (a) a.enabled = false;
        }

        void UpdatePreviews()
        {
            HidePreviews();

            // Previews only show for guns that are loaded.
            if (MortarAiming)
            {
                if (Time.time < nextMortar) return;
                // Through the glass the circle is far away: draw it thick enough to read.
                float d = Ballistics.FlatDistance(MortarPoint, transform.position);
                ring.widthMultiplier = Mathf.Lerp(0.7f, 2.2f, d / Mathf.Max(1f, mortarMaxRange));
                DrawCircle(ring, MortarPoint, ClusterOn ? mortarRadius * 1.8f : mortarRadius);
                BeginGuide();
                AddGuide(0, builder.Mortar.position, Ballistics.VelocityForTime(builder.Mortar.position, MortarPoint, MortarFlight(d)), false);
                EndGuide();
                return;
            }

            if (!Aiming) return;

            if (Zone == AimZone.Left || Zone == AimZone.Right)
            {
                // One arc per gun on that side, so you see the whole spread of the volley.
                if (Time.time < (Zone == AimZone.Left ? nextLeft : nextRight)) return;
                var list = Zone == AimZone.Left ? builder.LeftCannons : builder.RightCannons;
                BeginGuide();
                for (int i = 0; i < list.Count; i++) AddGuide(i, list[i].position, BroadsideVelocity(list[i], false), true);
                EndGuide();
            }
            else if (Zone == AimZone.Front)
            {
                if (Time.time < nextChase) return;
                Vector3 target = ChaseAimPoint();
                BeginGuide();
                for (int i = 0; i < builder.ChaseCannons.Count; i++) AddGuide(i, builder.ChaseCannons[i].position, ChaseVelocity(builder.ChaseCannons[i], target, false), true);
                EndGuide();
            }
        }

        /// <summary>While aiming a cannon battery, move the camera out to the bow or to that side's rail.</summary>
        void UpdateAimView()
        {
            if (!Aiming || MortarAiming || SwivelAiming || Zone == AimZone.Rear)
            {
                cam.ClearAimView();
                cam.ClearYawLimit();
                return;
            }
            Vector3 fwd = Ballistics.Flat(transform.forward);
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            // Pinned to sea level so the view doesn't bob with the hull, but it rises with a Kite Rig leap:
            // pinned while 20 m up, the camera swung down under the ship to the water.
            float lifted = Mathf.Max(0f, transform.position.y - OceanWaves.HeightAt(transform.position) - 2f);
            Vector3 basePos = new Vector3(transform.position.x, OceanWaves.SeaLevel + builder.freeboard + lifted, transform.position.z);
            if (Zone == AimZone.Front)
            {
                // Off to starboard and up, clear of the bowsprit and jib.
                cam.SetAimView(basePos + fwd * (builder.length * 0.5f + 3f) + right * 4.5f + Vector3.up * 7f, chaseViewDistance);
                cam.SetYawLimit(0f, chaseMaxYaw);
            }
            else
            {
                float side = Zone == AimZone.Right ? 1f : -1f;
                // Pivot well out over the water so the camera sits just outside the rail, aft of the main mast.
                Vector3 pivot = basePos + right * side * (builder.beam * 0.5f + 1.5f + broadsideViewDistance)
                              - fwd * (builder.length * 0.15f) + Vector3.up * 4.5f;
                cam.SetAimView(pivot, broadsideViewDistance);
                cam.SetYawLimit(90f * side, maxBroadsideYaw);
            }
        }

        // ---------- the aim guide in either style ----------

        void BeginGuide() { if (!GameSettings.AimLines) sheet.Begin(); }
        void EndGuide() { if (!GameSettings.AimLines) sheet.End(); }

        /// <summary>One gun's flight: a strip of the sheet, or (LINES) its own white line ending in a circle on the
        /// water where the ball lands. The mortar has its own red strike circle, so it gets no landing circle.</summary>
        void AddGuide(int i, Vector3 from, Vector3 v, bool splash)
        {
            if (!GameSettings.AimLines) { sheet.AddArc(from, v); return; }
            if (i >= arcs.Count) EnsureArcs();
            if (i >= arcs.Count) return;
            Vector3 land = DrawArc(arcs[i], from, v);
            if (splash) DrawCircle(splashes[i], land, splashRadius);
        }

        /// <summary>Traces a shot's flight and returns where it meets the water.</summary>
        static Vector3 DrawArc(LineRenderer lr, Vector3 from, Vector3 v)
        {
            arcPoints.Clear();
            Vector3 p = from;
            const float step = 0.08f;
            for (int i = 0; i < 160; i++)
            {
                arcPoints.Add(p);
                v += Ballistics.G * step * Vector3.down;
                p += v * step;
                if (p.y < OceanWaves.HeightAt(p)) { arcPoints.Add(p); break; }
            }
            lr.positionCount = arcPoints.Count;
            for (int i = 0; i < arcPoints.Count; i++) lr.SetPosition(i, arcPoints[i]);
            lr.enabled = true;
            return arcPoints[arcPoints.Count - 1];
        }

        static void DrawCircle(LineRenderer lr, Vector3 center, float radius)
        {
            for (int i = 0; i < lr.positionCount; i++)
            {
                float a = i / (float)lr.positionCount * Mathf.PI * 2f;
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                p.y = OceanWaves.HeightAt(p) + 0.35f;
                lr.SetPosition(i, p);
            }
            lr.enabled = true;
        }

    }
}
