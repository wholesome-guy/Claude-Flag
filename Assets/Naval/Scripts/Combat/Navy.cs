using UnityEngine;

namespace Naval
{
    /// <summary>The rival navies (names are placeholders) plus unarmed-ish merchants.</summary>
    public enum Navy
    {
        /// <summary>Sneaky: works round behind you and fires into your stern.</summary>
        Eagle,
        /// <summary>Head-on: sails straight at you and slugs it out at close range.</summary>
        Lion,
        /// <summary>Rams you, again and again.</summary>
        Rhino,
        /// <summary>Cargo ships: run away, carry loot.</summary>
        Merchant,
        // Added in patch 3: animal nations, each with its own look and way of fighting.
        /// <summary>Lies low with sails furled, then lunges when you come close.</summary>
        Crocodile,
        /// <summary>Slow, heavy hulls that slug it out at close range.</summary>
        Bear,
        /// <summary>Fast and skittish: darts in behind you and away.</summary>
        Deer,
        /// <summary>Crawls along under thick armour, shelling you with mortars from afar.</summary>
        Tortoise,
        /// <summary>Nimble ships that circle you at middling range, swivels blazing.</summary>
        Cat,
        /// <summary>Long-range snipers: mortars and bow chasers, keeping their distance.</summary>
        Crane,
        /// <summary>Quick flankers that swarm round your stern.</summary>
        Leopard,
        /// <summary>Trappers that run ahead of you laying oil and fire barrels.</summary>
        Spider,
        /// <summary>Huge rams.</summary>
        Elephant,
        /// <summary>Tall-masted lookouts with long chase guns.</summary>
        Giraffe,
    }

    /// <summary>How a navy fights (see EnemyShipAI).</summary>
    public enum Tactic { Stern, Duel, Ram, Flee, Ambush, Snipe, Circle, Trap }

    public enum ShipSize { Small, Medium, Large }

    public struct NavyStyle
    {
        public string name;
        public Color hull, trim, deck, sail, flag;
        /// <summary>ShipKit names: carved figurehead at the bow (empty for none) and the main-sail emblem.</summary>
        public string figurehead, emblem;
        public Color emblemColor;
        public Tactic tactic;
        /// <summary>Multipliers on the hull, speed and turning of this navy's ships, and the guns they prefer
        /// (chance of each extra weapon on top of the usual).</summary>
        public float hp, speed, turn;
        public float swivelChance, mortarChance, chaseChance, barrelChance;
        /// <summary>Hull shape: length and beam scale, mast height scale.</summary>
        public float lengthMul, beamMul, mastMul;
    }

    public static class Navies
    {
        public static readonly Navy[] Warlike =
        {
            Navy.Eagle, Navy.Lion, Navy.Rhino, Navy.Crocodile, Navy.Bear, Navy.Deer, Navy.Tortoise,
            Navy.Cat, Navy.Crane, Navy.Leopard, Navy.Spider, Navy.Elephant, Navy.Giraffe,
        };

        static NavyStyle Make(string name, Tactic tactic, Color hull, Color trim, Color sail, Color flag, string emblem, Color emblemColor,
            float hp = 1f, float speed = 1f, float turn = 1f, float swivel = 0.3f, float mortar = 0.2f, float chase = 0.3f, float barrel = 0.15f,
            float length = 1f, float beam = 1f, float mast = 1f) => new NavyStyle
        {
            name = name, tactic = tactic, hull = hull, trim = trim, deck = new Color(0.45f, 0.36f, 0.26f), sail = sail, flag = flag,
            figurehead = "", emblem = emblem, emblemColor = emblemColor, hp = hp, speed = speed, turn = turn,
            swivelChance = swivel, mortarChance = mortar, chaseChance = chase, barrelChance = barrel,
            lengthMul = length, beamMul = beam, mastMul = mast,
        };

        public static NavyStyle Style(Navy n)
        {
            var s = Base(n);
            // The original four predate the per-navy numbers: fill in sensible ones.
            if (s.lengthMul <= 0f)
            {
                s.hp = s.speed = s.turn = s.lengthMul = s.beamMul = s.mastMul = 1f;
                s.tactic = n switch { Navy.Eagle => Tactic.Stern, Navy.Lion => Tactic.Duel, Navy.Rhino => Tactic.Ram, _ => Tactic.Flee };
                s.swivelChance = n == Navy.Merchant ? 0.1f : 0.3f;
                s.mortarChance = n == Navy.Merchant ? 0f : 0.2f;
                s.chaseChance = n == Navy.Eagle ? 0.5f : n == Navy.Merchant ? 0.05f : 0.25f;
                s.barrelChance = n == Navy.Merchant ? 0.3f : 0.12f;
            }
            return s;
        }

        static NavyStyle Base(Navy n) => n switch
        {
            Navy.Crocodile => Make("Crocodile Navy", Tactic.Ambush, new Color(0.16f, 0.24f, 0.12f), new Color(0.55f, 0.6f, 0.25f), new Color(0.6f, 0.66f, 0.45f),
                new Color(0.35f, 0.6f, 0.15f), "Crocodile", new Color(0.12f, 0.25f, 0.08f), hp: 1.1f, speed: 0.95f, length: 1.15f, beam: 0.9f, mast: 0.85f, swivel: 0.5f),
            Navy.Bear => Make("Bear Navy", Tactic.Duel, new Color(0.24f, 0.14f, 0.08f), new Color(0.6f, 0.4f, 0.2f), new Color(0.78f, 0.66f, 0.5f),
                new Color(0.5f, 0.28f, 0.12f), "Bear", new Color(0.3f, 0.16f, 0.07f), hp: 1.5f, speed: 0.82f, turn: 0.85f, beam: 1.15f, mortar: 0.15f, chase: 0.2f),
            Navy.Deer => Make("Deer Navy", Tactic.Stern, new Color(0.5f, 0.36f, 0.22f), new Color(0.95f, 0.9f, 0.8f), new Color(0.98f, 0.94f, 0.86f),
                new Color(0.85f, 0.6f, 0.3f), "Deer", new Color(0.55f, 0.35f, 0.18f), hp: 0.8f, speed: 1.12f, turn: 1.2f, length: 0.95f, beam: 0.9f, mast: 1.1f, swivel: 0.4f),
            Navy.Tortoise => Make("Tortoise Navy", Tactic.Snipe, new Color(0.15f, 0.3f, 0.28f), new Color(0.6f, 0.55f, 0.3f), new Color(0.55f, 0.62f, 0.5f),
                new Color(0.2f, 0.55f, 0.45f), "Tortoise", new Color(0.12f, 0.28f, 0.22f), hp: 1.8f, speed: 0.62f, turn: 0.75f, beam: 1.25f, mast: 0.8f, mortar: 0.9f, swivel: 0.2f),
            Navy.Cat => Make("Cat Navy", Tactic.Circle, new Color(0.08f, 0.07f, 0.1f), new Color(0.55f, 0.35f, 0.7f), new Color(0.35f, 0.3f, 0.42f),
                new Color(0.6f, 0.35f, 0.85f), "Cat", new Color(0.9f, 0.85f, 0.95f), hp: 0.95f, speed: 1.05f, turn: 1.35f, swivel: 0.85f, mortar: 0.1f),
            Navy.Crane => Make("Crane Navy", Tactic.Snipe, new Color(0.85f, 0.85f, 0.82f), new Color(0.75f, 0.12f, 0.1f), new Color(0.97f, 0.97f, 0.95f),
                new Color(0.85f, 0.15f, 0.12f), "Crane", new Color(0.12f, 0.12f, 0.14f), hp: 0.9f, speed: 0.95f, length: 1.1f, beam: 0.85f, mast: 1.15f, mortar: 0.7f, chase: 0.8f),
            Navy.Leopard => Make("Leopard Navy", Tactic.Stern, new Color(0.65f, 0.45f, 0.12f), new Color(0.12f, 0.1f, 0.08f), new Color(0.95f, 0.8f, 0.45f),
                new Color(0.95f, 0.7f, 0.15f), "Leopard", new Color(0.15f, 0.1f, 0.05f), hp: 0.9f, speed: 1.1f, turn: 1.15f, swivel: 0.6f, chase: 0.5f),
            Navy.Spider => Make("Spider Navy", Tactic.Trap, new Color(0.1f, 0.06f, 0.12f), new Color(0.7f, 0.1f, 0.15f), new Color(0.25f, 0.2f, 0.28f),
                new Color(0.75f, 0.1f, 0.2f), "Spider", new Color(0.85f, 0.12f, 0.18f), hp: 0.95f, speed: 1.05f, barrel: 1f, swivel: 0.3f),
            Navy.Elephant => Make("Elephant Navy", Tactic.Ram, new Color(0.38f, 0.38f, 0.4f), new Color(0.75f, 0.7f, 0.6f), new Color(0.7f, 0.7f, 0.72f),
                new Color(0.55f, 0.55f, 0.6f), "Elephant", new Color(0.25f, 0.25f, 0.28f), hp: 1.4f, speed: 0.9f, turn: 0.8f, length: 1.15f, beam: 1.2f, chase: 0.1f),
            Navy.Giraffe => Make("Giraffe Navy", Tactic.Snipe, new Color(0.55f, 0.3f, 0.1f), new Color(0.95f, 0.75f, 0.35f), new Color(0.98f, 0.85f, 0.55f),
                new Color(0.9f, 0.55f, 0.15f), "Giraffe", new Color(0.45f, 0.22f, 0.06f), hp: 1f, speed: 0.95f, mast: 1.4f, chase: 0.95f, mortar: 0.3f),
            Navy.Eagle => new NavyStyle
            {
                name = "Eagle Navy",
                hull = new Color(0.12f, 0.14f, 0.18f), trim = new Color(0.55f, 0.6f, 0.68f),
                deck = new Color(0.38f, 0.33f, 0.28f), sail = new Color(0.62f, 0.64f, 0.66f), flag = new Color(0.2f, 0.45f, 0.85f),
                figurehead = "Eagle", emblem = "Eagle", emblemColor = new Color(0.15f, 0.3f, 0.65f),
            },
            Navy.Lion => new NavyStyle
            {
                name = "Lion Navy",
                hull = new Color(0.25f, 0.08f, 0.06f), trim = new Color(0.85f, 0.65f, 0.2f),
                deck = new Color(0.45f, 0.35f, 0.24f), sail = new Color(0.92f, 0.86f, 0.7f), flag = new Color(0.95f, 0.75f, 0.1f),
                figurehead = "Lion", emblem = "Lion", emblemColor = new Color(0.62f, 0.12f, 0.08f),
            },
            Navy.Rhino => new NavyStyle
            {
                name = "Rhino Navy",
                hull = new Color(0.22f, 0.22f, 0.2f), trim = new Color(0.35f, 0.42f, 0.25f),
                deck = new Color(0.4f, 0.36f, 0.3f), sail = new Color(0.55f, 0.52f, 0.45f), flag = new Color(0.25f, 0.6f, 0.2f),
                figurehead = "", emblem = "Rhino", emblemColor = new Color(0.14f, 0.3f, 0.12f),
            },
            _ => new NavyStyle
            {
                name = "Merchant",
                hull = new Color(0.42f, 0.3f, 0.18f), trim = new Color(0.6f, 0.5f, 0.35f),
                deck = new Color(0.55f, 0.45f, 0.32f), sail = new Color(0.97f, 0.95f, 0.9f), flag = new Color(0.95f, 0.95f, 0.95f),
                figurehead = "Scroll", emblem = "Coin", emblemColor = new Color(0.78f, 0.48f, 0.14f),
            },
        };
    }
}
