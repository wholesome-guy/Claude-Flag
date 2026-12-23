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
    }
}
