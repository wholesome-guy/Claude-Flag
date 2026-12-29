using UnityEngine;

namespace Naval
{
    /// <summary>
    /// Every number of the balance pass in one place (Docs/BalancePass.md). Loaded from
    /// Resources/BalanceConfig.asset when there is one, so tuning needs no code change; otherwise the
    /// defaults written here are used. All values are code values (the UI shows hull, damage and XP x10).
    /// </summary>
    [CreateAssetMenu(menuName = "Naval/Balance Config", fileName = "BalanceConfig")]
    public class BalanceConfig : ScriptableObject
    {
        static BalanceConfig instance;
        public static BalanceConfig I
        {
            get
            {
                if (instance) return instance;
                instance = Resources.Load<BalanceConfig>("BalanceConfig");
                if (!instance) { instance = CreateInstance<BalanceConfig>(); instance.name = "BalanceConfig (defaults)"; }
                return instance;
            }
        }

        [Header("Crew value (section 2)")]
        [Tooltip("DPS of a fresh sloop: 5 guns x 9 damage / 3.2 s.")]
        public float dpsRef = 14.06f;
        [Tooltip("Max hull of a fresh sloop.")]
        public float ehpRef = 220f;
        public float crewMeanWeight = 0.6f, crewMinWeight = 0.4f;
        public float trinketNudge = 0.03f, trinketNudgeCap = 5f;
        [Tooltip("Mortar damage counts at this share in loadout DPS: its shells miss far more than balls.")]
        public float mortarWeight = 0.5f;
        [Tooltip("Floor for G: 1 + this x targets cleared (anti-sandbagging). 0 = off.")]
        public float progressPerTarget = 0.15f;
        public float measuredWindow = 90f, measuredMin = 20f, measuredClamp = 3f;
        [Tooltip("Seconds between crew-value updates on the host.")]
        public float updateInterval = 5f;
        [Tooltip("Most G can climb per minute, so one big upgrade can't skip the peak. 0 = no limit.")]
        public float gRisePerMin = 0.6f;

        [Header("Curve (section 3): Shape over G")]
        [Tooltip("Points 1-6 name the phases (learn, ramp, peak, relief, plateau). Later points make the plateau climb slowly again.")]
        public Vector2[] shapePoints =
        {
            new(1.0f, 0.30f), new(1.4f, 0.40f), new(2.2f, 0.75f), new(3.0f, 1.00f), new(3.6f, 0.82f), new(4.0f, 0.86f),
            new(8.0f, 0.93f), new(14.0f, 1.00f),
        };
        [Tooltip("G of the peak: flagships unlock for good once G passes it.")]
        public float peakG = 3.0f;

        [Header("Phase gates (Shape at which each unlocks; unlocked stays unlocked)")]
        public float gateMedium = 0.40f, gateLarge = 0.60f, gateFlagship = 0.85f;
        public float gateRamNations = 0.40f, gateTrickNations = 0.48f;
        public float gateEscortTortugaGhost = 0.45f, gateMonsters = 0.70f;

        [Header("Enemy stats (section 4)")]
        // 28 Dec run: hull hit its cap of 12 at 33 min while crew damage went on to x760, and enemy damage
        // (x2.6 at 40 min) let the player go 18 minutes taking almost nothing. Caps raised, damage exponent up.
        public float hullExp = 0.7f, hullScaleMax = 40f;
        public float dmgExp = 0.75f, dmgScaleMax = 10f;
        public float hitCap = 0.35f, telegraphedHitCap = 0.60f;
        public float[] bossCrew = { 1f, 1.6f, 2.1f, 2.6f };
        [Tooltip("Sea monsters: hull = base x this x crew damage rating (Dn, one to one) x bossCrew. 29 Dec run: the Leviathan " +
                 "on hull scale (Dn^0.7) took 17 and 14 min; 0.25 aims for about 6.")]
        public float monsterHullMul = 0.25f, monsterScaleMax = 120f;
        public float[] allyCrew = { 1f, 1.2f, 1.4f, 1.6f };
        [Tooltip("Accuracy from Shape: values at Shape 0.30 (x) and 1.00 (y).")]
        public Vector2 wildVolley = new(0.35f, 0.12f);
        public Vector2 spreadMul = new(1f, 0.52f);
        public Vector2 reloadMul = new(1f, 0.85f);
        public Vector2 extraWeaponMul = new(0.75f, 1.1f);

        [Header("Threat budget (section 5)")]
        public float[] crewFactor = { 1f, 1.85f, 2.45f, 2.95f };
        public float costSmall = 1f, costMedium = 2f, costLarge = 4f, costFlagship = 8f;
        public float costRam = 1f, costTrick = 1f, costPackMul = 0.7f, costMerchantMul = 0.5f;
        public float targetBudgetMult = 1.5f, targetBudgetMin = 3f, ambientBudgetMult = 1f;
        [Tooltip("Safety net for frame rate: never more enemy ships afloat than this, whatever the budgets allow.")]
        public int maxEnemiesAlive = 30;
        [Tooltip("Most ships one target builds, whatever its budget.")]
        public int maxTargetShips = 9;
        [Tooltip("Solo, once flagships are unlocked: chance a fleet's lead may take soloLeadShare of the budget instead of half, so a flagship (8, or 9 for a ram) fits a solo budget of 12.")]
        [Range(0f, 1f)] public float soloFlagshipChance = 0.5f;
        [Range(0.5f, 1f)] public float soloLeadShare = 0.75f;

        [Header("The Great War (final mission) and endless mode")]
        [Tooltip("The war is the next target once the curve reaches its plateau, the haven has opened and at least this many minutes have passed.")]
        public float warMinMinutes = 24f;
        [Tooltip("The war comes at this many minutes even if the curve has not reached its plateau (the haven must still be open). A run should end by 35 min.")]
        public float warForceMinutes = 27f;
        [Tooltip("Enemy hull, damage and budgets in the war, on top of notoriety. 29 Dec: the war felt too easy.")]
        public float warHardMul = 1.5f;
        [Tooltip("Nations in the war solo, and how many more for each extra captain.")]
        public int warNations = 10, warNationsPerCaptain = 2;
        [Tooltip("Seconds between nations joining the war (a nation comes sooner when fewer than warLowShips enemies are left).")]
        public float warWaveInterval = 28f;
        public int warLowShips = 4;
        [Tooltip("Share of the target budget each nation's escorts get (its flagship is extra).")]
        public float warEscortShare = 0.6f;
        [Tooltip("Most enemy ships afloat at once in the war, by detail level (frame rate).")]
        public int warCapLow = 14, warCap = 24;
        [Tooltip("Pirate allies at the start of the war: this many plus one per captain. Their hull and guns, times the crew's scaling.")]
        public int warAllies = 3;
        public float allyHull = 1.6f, allyDamage = 1f;
        [Tooltip("Endless mode: each target after the war adds this to enemy hull, damage and budgets.")]
        public float endlessStep = 0.2f;
        [Tooltip("Notoriety (saved, +1 per war won): each level adds this to enemy hull, damage and budgets.")]
        public float notorietyStep = 0.15f;

        [Header("Record hits (HitCam, solo)")]
        [Tooltip("The first damage number that gets the slow-mo camera shot; each later record needs this much more.")]
        public float recordHitFirst = 1000f, recordHitStep = 1000f;
        public float patrolSpawnRange = 600f, patrolDespawnPassed = 800f;
        public float strayDespawnRange = 1200f, strayDespawnTime = 20f;

        [Header("Attack director (section 6)")]
        public float tokensMin = 2f, tokensPeak = 9f;
        public Vector2 tokenPowerClamp = new(0.6f, 1.2f);
        public float allyTokenMult = 0.75f;
        public Vector2 standbyRing = new(220f, 320f);
        public float minActiveTime = 10f, promoteCooldown = 8f, firstShotDelay = 1.5f, demoteMinIdle = 6f;
        public int overflow = 1, overflowLate = 2;
        public float overflowLateShape = 0.85f;
        [Tooltip("The tutorial: Shape and tokens forced.")]
        public float tutorialShape = 0.20f;
        public int tutorialTokens = 1;

        [Header("XP (section 7)")]
        [Tooltip("Kill XP grows with enemy hull scale to this power. Was 0.8: with hull scale feeding on crew damage it fed back into levels (level 163 in 56 min).")]
        public float xpExp = 0.5f;

        [Header("Trinket breaking (section 8)")]
        public float effortPerTarget = 0.15f, effortFloor = 0.40f;

        // ---------- helpers ----------

        public float Shape(float g)
        {
            var p = shapePoints;
            if (p == null || p.Length == 0) return 1f;
            if (g <= p[0].x) return p[0].y;
            for (int i = 1; i < p.Length; i++)
                if (g <= p[i].x) return Mathf.Lerp(p[i - 1].y, p[i].y, (g - p[i - 1].x) / Mathf.Max(0.0001f, p[i].x - p[i - 1].x));
            return p[p.Length - 1].y;
        }

        /// <summary>Attack tokens for one average captain at this Shape (2 at learn, 9 at the peak).</summary>
        public int AttackTokens(float shape)
            => Mathf.Max(1, Mathf.RoundToInt(tokensMin + (tokensPeak - tokensMin) * (shape - 0.30f) / 0.70f));

        /// <summary>0 at Shape 0.30, 1 at Shape 1.00 (clamped): for the accuracy table.</summary>
        public static float ShapeT(float shape) => Mathf.Clamp01((shape - 0.30f) / 0.70f);

        public static float ByCrew(float[] table, int n)
        {
            if (table == null || table.Length == 0) return 1f;
            return table[Mathf.Clamp(n, 1, table.Length) - 1];
        }
    }
}
