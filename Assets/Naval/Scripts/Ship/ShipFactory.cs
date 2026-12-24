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

        /// <summary>An enemy ship of a given navy and size. Navies differ in colours, toughness,
        /// gunnery and (for the Rhino) a ram; their behaviour lives in EnemyShipAI.</summary>
        public static GameObject CreateEnemy(Vector3 pos, Quaternion rot, Navy navy, ShipSize size)
        {
            var style = Navies.Style(navy);
            var spec = HullSpec.Of((HullTier)(int)size);
            bool merchant = navy == Navy.Merchant;
            const float scale = 1.15f; // a bit bigger than the same player hull, so easier to hit

            var go = new GameObject($"{style.name} {spec.name}");
            go.transform.SetPositionAndRotation(pos, rot);
            var b = go.AddComponent<ShipBuilder>();
            b.length = spec.length * scale; b.beam = spec.beam * scale;
            b.freeboard = spec.freeboard * 1.1f; b.draft = spec.draft * 1.1f;
            b.mastCount = spec.masts; b.mastHeight = spec.mastHeight * 1.1f;
            b.cannonsPerSide = merchant ? Mathf.Max(2, spec.cannonsPerSide / 2 - 1) : spec.cannonsPerSide - 1;
            b.chaseCannons = false; b.mortar = false; b.swivelGuns = false;
            b.ram = navy == Navy.Rhino;
            b.hullColor = style.hull; b.trimColor = style.trim; b.deckColor = style.deck;
            b.sailColor = style.sail; b.flagColor = style.flag;
            b.figurehead = style.figurehead; b.emblem = style.emblem; b.emblemColor = style.emblemColor;
            SetupCommon(go, spec.mass * 1.3f);

            float hp = size switch { ShipSize.Small => 120f, ShipSize.Medium => 190f, _ => 300f };
            if (navy == Navy.Lion) hp *= 1.3f;
            if (navy == Navy.Rhino) hp *= 1.15f;
            if (merchant) hp *= 0.75f;
            var h = go.AddComponent<Health>();
            h.team = 1; h.maxHealth = hp;
            h.ResetHealth();

            var c = go.AddComponent<ShipController>();
            float speed = merchant ? 0.75f : navy == Navy.Rhino ? 0.95f : 0.88f;
            c.sailSpeeds = new[] { 0f, spec.halfSail * speed, spec.fullSail * speed };
            c.turnRate = spec.turnRate * (navy == Navy.Rhino ? 0.85f : 0.7f);
            c.ramDamagePerMps = 11f;

            var ai = go.AddComponent<EnemyShipAI>();
            ai.navy = navy;
            ai.size = size;
            switch (navy)
            {
                case Navy.Eagle: ai.preferredRange = 85f; ai.inaccuracyDeg = 2.2f; ai.damagePerBall = 5.5f; break;
                case Navy.Lion: ai.preferredRange = 50f; ai.damagePerBall = 6f; ai.broadsideReload = 6f; break;
                case Navy.Rhino: ai.preferredRange = 60f; ai.damagePerBall = 4f; break;
                case Navy.Merchant: ai.damagePerBall = 3f; ai.broadsideReload = 9f; ai.fireRangeMax = 140f; ai.engageRange = 320f; break;
            }
            return go;
        }
    }
}
