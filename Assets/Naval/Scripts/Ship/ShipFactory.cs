using UnityEngine;

namespace Naval
{
    /// <summary>Wires up the component stack for player and enemy ships.</summary>
    public static class ShipFactory
    {
        static T Ensure<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        static void SetupCommon(GameObject go, float mass)
        {
            var rb = Ensure<Rigidbody>(go);
            rb.mass = mass;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 1.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            Ensure<ShipBuoyancy>(go);
        }

        /// <summary>Adds everything the player's ship needs. Safe to call in the editor.</summary>
        public static void SetupPlayer(GameObject go)
        {
            var b = Ensure<ShipBuilder>(go);
            b.length = 34f; b.beam = 9f; b.mastCount = 3; b.mastHeight = 24f; b.cannonsPerSide = 7;
            b.ram = true; b.captain = true;
            SetupCommon(go, 1000f);
            var h = Ensure<Health>(go);
            h.team = 0; h.maxHealth = 300f; h.regenPerSecond = 4f; h.regenDelay = 6f;
            var c = Ensure<ShipController>(go);
            c.sailSpeeds = new[] { 0f, 8f, 15f };
            Ensure<PlayerShipInput>(go);
            Ensure<ShipWeapons>(go);
            // Roguelike run: XP, cargo and the ship loadout, plus sailing-skill XP.
            Ensure<Captain>(go);
            Ensure<SailingSkill>(go);
        }

        /// <summary>
        /// Another player's ship (multiplayer): looks like <paramref name="template"/> but with its own flag,
        /// and nothing here steers or fires it.
        /// </summary>
        public static Captain CreateRemoteCaptain(Captain template, Vector3 pos, Quaternion rot, Color flag)
        {
            var go = new GameObject("Captain");
            go.transform.SetPositionAndRotation(pos, rot);
            var tb = template.Builder;
            var b = go.AddComponent<ShipBuilder>();
            b.hullColor = tb.hullColor; b.trimColor = tb.trimColor; b.deckColor = tb.deckColor;
            b.sailColor = tb.sailColor; b.flagColor = flag;
            b.figurehead = tb.figurehead; b.emblem = tb.emblem; b.emblemColor = tb.emblemColor;
            b.captain = true;
            SetupCommon(go, 1000f);
            var h = go.AddComponent<Health>();
            h.team = 0; h.regenPerSecond = template.Health.regenPerSecond; h.regenDelay = template.Health.regenDelay;
            var c = go.AddComponent<ShipController>();
            c.sailSpeeds = (float[])template.Ship.sailSpeeds.Clone();
            c.ramDamagePerMps = template.Ship.ramDamagePerMps;
            return go.AddComponent<Captain>();
        }

        public static GameObject CreateEnemy(Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("Enemy Ship");
            go.transform.SetPositionAndRotation(pos, rot);
            var b = go.AddComponent<ShipBuilder>();
            // Bigger than the player's ship so they are easy to hit.
            b.length = 44f; b.beam = 12f; b.freeboard = 3f; b.draft = 2.8f;
            b.mastCount = 3; b.mastHeight = 28f; b.cannonsPerSide = 8;
            b.chaseCannons = false; b.mortar = false; b.swivelGuns = false;
            b.hullColor = new Color(0.13f, 0.12f, 0.12f);
            b.trimColor = new Color(0.55f, 0.12f, 0.08f);
            b.deckColor = new Color(0.42f, 0.33f, 0.24f);
            b.sailColor = new Color(0.70f, 0.66f, 0.58f);
            b.flagColor = new Color(0.1f, 0.1f, 0.1f);
            SetupCommon(go, 1400f);
            var h = go.AddComponent<Health>();
            h.team = 1; h.maxHealth = 160f;
            h.ResetHealth(); // Awake already ran with the default max
            var c = go.AddComponent<ShipController>();
            c.sailSpeeds = new[] { 0f, 7f, 12.5f };
            c.turnRate = 16f;
            go.AddComponent<EnemyShipAI>();
            return go;
        }

        /// <summary>An enemy ship of a given navy and size. Navies differ in colours, hull shape, toughness,
        /// gunnery and tactics (EnemyShipAI). Every ship also rolls a random set of extra weapons (swivels,
        /// a mortar, chase guns, a barrel rack), weighted by its navy's taste. This runs under the spawn's
        /// random seed, so every machine builds the same ship.</summary>
        /// <summary>
        /// Just the look of a nation's ship: hull, rig and carvings, with no physics, health, AI or guns (the
        /// summoned ghost ship). Built at once, colliders off, so nothing can hit it or run into it.
        /// </summary>
        public static GameObject CreateHullVisual(Vector3 pos, Quaternion rot, Navy navy, ShipSize size)
        {
            var style = Navies.Style(navy);
            var design = ShipDesigns.For(navy);
            bool flagship = size == ShipSize.Flagship;
            var spec = HullSpec.Of(flagship ? HullTier.Frigate : (HullTier)(int)size);
            float scale = flagship ? 1.65f : 1.15f;
            var go = new GameObject($"{style.name} {spec.name} (visual)");
            go.transform.SetPositionAndRotation(pos, rot);
            var b = go.AddComponent<ShipBuilder>();
            b.length = spec.length * scale * style.lengthMul; b.beam = spec.beam * scale * style.beamMul;
            b.freeboard = spec.freeboard * 1.1f; b.draft = spec.draft * 1.1f;
            b.mastCount = flagship ? 4 : design.masts > 0 ? Mathf.Min(design.masts, spec.masts + 1) : spec.masts;
            b.mastHeight = spec.mastHeight * (flagship ? 1.35f : 1.1f) * style.mastMul;
            b.cannonsPerSide = flagship ? spec.cannonsPerSide + 3 : spec.cannonsPerSide - 1;
            b.bowPow = design.bowPow; b.sternTaper = design.sternTaper; b.sheerMul = design.sheer; b.bowKick = design.bowKick;
            b.castleMul = design.castle * (flagship ? 1.3f : 1f); b.forecastleMul = design.forecastle;
            b.sailCut = design.sails; b.mastRake = design.rake; b.sailWidthMul = design.sailWidth; b.sailHeightMul = design.sailHeight;
            b.ornament = design.ornament;
            b.hullColor = style.hull; b.trimColor = style.trim; b.deckColor = style.deck;
            b.sailColor = style.sail; b.flagColor = style.flag;
            b.figurehead = ""; b.emblem = style.emblem; b.emblemColor = style.emblemColor;
            b.EnsureBuilt();
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            return go;
        }

        public static GameObject CreateEnemy(Vector3 pos, Quaternion rot, Navy navy, ShipSize size, float weaponMul = 1f)
        {
            var style = Navies.Style(navy);
            var design = ShipDesigns.For(navy);
            bool flagship = size == ShipSize.Flagship;
            var spec = HullSpec.Of(flagship ? HullTier.Frigate : (HullTier)(int)size);
            bool merchant = navy == Navy.Merchant;
            bool rams = style.tactic is Tactic.Ram or Tactic.Lance or Tactic.Breach;
            // A bit bigger than the same player hull, so easier to hit; a flagship is a massive galleon.
            float scale = flagship ? 1.65f : 1.15f;

            var go = new GameObject($"{style.name} {spec.name}");
            go.transform.SetPositionAndRotation(pos, rot);
            var b = go.AddComponent<ShipBuilder>();
            b.length = spec.length * scale * style.lengthMul; b.beam = spec.beam * scale * style.beamMul;
            b.freeboard = spec.freeboard * 1.1f; b.draft = spec.draft * 1.1f;
            b.mastCount = flagship ? 4 : design.masts > 0 ? Mathf.Min(design.masts, spec.masts + 1) : spec.masts;
            b.mastHeight = spec.mastHeight * (flagship ? 1.35f : 1.1f) * style.mastMul;
            b.cannonsPerSide = merchant ? Mathf.Max(2, spec.cannonsPerSide / 2 - 1) : flagship ? spec.cannonsPerSide + 3 : spec.cannonsPerSide - 1;
            // The nation's own hull lines, rig and carvings.
            b.bowPow = design.bowPow; b.sternTaper = design.sternTaper; b.sheerMul = design.sheer; b.bowKick = design.bowKick;
            b.castleMul = design.castle * (flagship ? 1.3f : 1f); b.forecastleMul = design.forecastle;
            b.sailCut = design.sails; b.mastRake = design.rake; b.sailWidthMul = design.sailWidth; b.sailHeightMul = design.sailHeight;
            b.ornament = design.ornament;
            b.hideRamLog = navy is Navy.Narwhal or Navy.Whale;
            // Extra weapons: small ships carry fewer, big ones more.
            float sizeBoost = size switch { ShipSize.Small => 0.7f, ShipSize.Medium => 1f, ShipSize.Large => 1.3f, _ => 10f } * weaponMul;
            b.swivelGuns = Random.value < style.swivelChance * sizeBoost;
            b.mortar = (size != ShipSize.Small || navy == Navy.Scorpion) && Random.value < style.mortarChance * sizeBoost;
            b.chaseCannons = Random.value < style.chaseChance * sizeBoost;
            b.barrels = Random.value < style.barrelChance * sizeBoost;
            b.ram = rams;
            // The carved head is the figurehead; only the eagle and lion keep the kit's carved ones.
            if (navy is not (Navy.Eagle or Navy.Lion or Navy.Merchant)) style.figurehead = "";
            b.hullColor = style.hull; b.trimColor = style.trim; b.deckColor = style.deck;
            b.sailColor = style.sail; b.flagColor = style.flag;
            b.figurehead = rams ? "" : style.figurehead; b.emblem = style.emblem; b.emblemColor = style.emblemColor;
            SetupCommon(go, spec.mass * 1.3f);

            float hp = size switch { ShipSize.Small => 120f, ShipSize.Medium => 190f, ShipSize.Large => 300f, _ => 900f };
            hp *= style.hp;
            if (navy == Navy.Lion) hp *= 1.3f;
            if (navy == Navy.Rhino) hp *= 1.15f;
            if (merchant) hp *= 0.75f;
            var h = go.AddComponent<Health>();
            // Sea monsters and the ghost fleet are nobody's allies: team 2, so they and the navies hurt each other.
            // Pirate ships (the Great War, Fleet Support) are on the captains' side: team 0.
            h.team = navy is Navy.Ghost or Navy.Leviathan or Navy.GiantWhale or Navy.Kraken ? 2 : navy == Navy.Pirate ? 0 : 1;
            h.maxHealth = hp;
            h.ResetHealth();

            var c = go.AddComponent<ShipController>();
            float speed = (merchant ? 0.75f : rams ? 0.95f : 0.88f) * style.speed * (flagship ? 0.9f : 1f);
            c.sailSpeeds = new[] { 0f, spec.halfSail * speed, spec.fullSail * speed };
            c.turnRate = spec.turnRate * (rams ? 0.85f : 0.7f) * style.turn * (flagship ? 0.8f : 1f);
            c.ramDamagePerMps = navy switch { Navy.Elephant or Navy.Whale => 15f, Navy.Narwhal => 19f, _ => 11f };

            var ai = go.AddComponent<EnemyShipAI>();
            go.AddComponent<ShipTelegraph>();   // red warnings on the water before it fires or rams
            ai.navy = navy;
            ai.size = size;
            ai.tactic = style.tactic;
            switch (style.tactic)
            {
                case Tactic.Stern: ai.preferredRange = 85f; ai.inaccuracyDeg = 2.2f; ai.damagePerBall = 5.5f; break;
                case Tactic.Duel: ai.preferredRange = 50f; ai.damagePerBall = 6f; ai.broadsideReload = 6f; break;
                case Tactic.Ram: ai.preferredRange = 60f; ai.damagePerBall = 4f; break;
                case Tactic.Flee: ai.damagePerBall = 3f; ai.broadsideReload = 9f; ai.fireRangeMax = 140f; ai.engageRange = 320f; break;
                case Tactic.Ambush: ai.preferredRange = 55f; ai.damagePerBall = 6f; ai.engageRange = 160f; break;
                case Tactic.Snipe: ai.preferredRange = 170f; ai.damagePerBall = 5f; ai.fireRangeMax = 240f; ai.engageRange = 360f; break;
                case Tactic.Circle: ai.preferredRange = 70f; ai.damagePerBall = 4.5f; ai.broadsideReload = 5.5f; break;
                case Tactic.Trap: ai.preferredRange = 90f; ai.damagePerBall = 4f; break;
                case Tactic.Sting: ai.preferredRange = 120f; ai.damagePerBall = 4.5f; ai.mortarReload = 6f; ai.mortarRangeMin = 35f; ai.mortarDamage = 14f; break;
                case Tactic.Dazzle: ai.preferredRange = 75f; ai.damagePerBall = 4f; ai.broadsideReload = 5f; break;
                case Tactic.Pinch: ai.preferredRange = 28f; ai.damagePerBall = 5.5f; ai.fireRangeMin = 10f; break;
                case Tactic.Hunt: ai.preferredRange = 60f; ai.damagePerBall = 5f; ai.engageRange = 480f; break;
                case Tactic.Burn: ai.preferredRange = 55f; ai.damagePerBall = 4.5f; ai.fireShot = true; break;
                case Tactic.Pack: ai.preferredRange = 70f; ai.damagePerBall = 3.5f; ai.broadsideReload = 6f; break;
                case Tactic.Breach: ai.preferredRange = 50f; ai.damagePerBall = 5f; break;
                case Tactic.Skirmish: ai.preferredRange = 85f; ai.damagePerBall = 3.5f; ai.inaccuracyDeg = 3.5f; ai.swivelReload = 1.8f; break;
                case Tactic.Lance: ai.preferredRange = 260f; ai.damagePerBall = 4f; ai.engageRange = 420f; break;
                case Tactic.Pounce: ai.preferredRange = 40f; ai.damagePerBall = 6.5f; ai.engageRange = 240f; break;
                case Tactic.Ink: ai.preferredRange = 90f; ai.damagePerBall = 4.5f; break;
                case Tactic.Puff: ai.preferredRange = 45f; ai.damagePerBall = 5f; break;
            }
            if (navy == Navy.Bear) ai.damagePerBall *= 1.35f;
            if (flagship) { ai.damagePerBall *= 1.4f; ai.broadsideReload *= 0.85f; ai.engageRange = Mathf.Max(ai.engageRange, 360f); }
            // Every machine adds the nation's trick (ink, spout, fire breath...): see NavyTraits.
            if (navy == Navy.Ghost) go.AddComponent<GhostVeil>();
            if (navy == Navy.Leviathan)
            {
                // No guns: it bites and rams. The hull is hidden under the serpent (LeviathanBoss).
                ai.fireRangeMax = 0f;
                c.ramDamagePerMps = 22f;
                go.AddComponent<LeviathanBoss>();
            }
            if (navy == Navy.GiantWhale || navy == Navy.Kraken)
            {
                // No guns: the whale rams and breaches, the kraken's tentacles do its fighting.
                ai.fireRangeMax = 0f;
                c.ramDamagePerMps = navy == Navy.GiantWhale ? 26f : 12f;
                if (navy == Navy.GiantWhale) go.AddComponent<WhaleBoss>(); else go.AddComponent<KrakenBoss>();
            }
            if (navy == Navy.Tortuga)
            {
                // No guns, no ram: it's on your side (Tortuga steers itself and sets its team).
                ai.fireRangeMax = 0f;
                c.ramDamagePerMps = 0f;
                go.AddComponent<Tortuga>();
            }
            var traits = go.AddComponent<NavyTraits>();
            traits.navy = navy;
            traits.flagship = flagship;
            return go;
        }
    }
}
