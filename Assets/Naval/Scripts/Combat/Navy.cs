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
        // Added in patch 6: more animal nations, each with its own ship design (ShipDesign, ShipOrnaments)
        // and trick (NavyTraits). New navies go last: the number is sent over the network.
        /// <summary>Keeps its stern to you and stings with a tail mortar; pincers bite up close.</summary>
        Scorpion,
        /// <summary>Fragile show-offs that dazzle: when hit, the fan flares and swivels fire all round.</summary>
        Peacock,
        /// <summary>Wide armoured hulls that come alongside and pinch with their claws.</summary>
        Crab,
        /// <summary>Hunters that go for the weakest pirate, circling closer, and ram when you're bleeding.</summary>
        Shark,
        /// <summary>Fire-shot broadsides and fire breathed from the bow at close range.</summary>
        Dragon,
        /// <summary>Little ships in big flocks that fire together.</summary>
        Penguin,
        /// <summary>Huge, slow and tough; rams, and blasts you aside with its spout.</summary>
        Whale,
        /// <summary>Very fast skirmishers that zigzag at swivel range.</summary>
        Dolphin,
        /// <summary>Charges from far off with a huge tusk at a sprint.</summary>
        Narwhal,
        /// <summary>Lurks unseen, then pounces on you from behind.</summary>
        Sabertooth,
        /// <summary>Squirts ink clouds when hurt and slips away; drops barrels.</summary>
        Octopus,
        /// <summary>Puffs up when hurt: tougher, slower, and its spikes hurt anyone who rams it.</summary>
        Pufferfish,
        /// <summary>A target, not a nation: drowned crews that sail at night and can only be seen up close or in lightning.</summary>
        Ghost,
        /// <summary>A boss, not a nation: a sea serpent that can only be hurt when it surfaces.</summary>
        Leviathan,
        /// <summary>A boss, not a nation: a giant whale that spouts, sounds and breaches onto you.</summary>
        GiantWhale,
        /// <summary>A boss, not a nation: a kraken whose tentacles grab ships; only the head can be hurt.</summary>
        Kraken,
        /// <summary>Not a nation and not a foe: the giant turtle with a castle on its back (an escort target).</summary>
        Tortuga,
        /// <summary>The pirates' own: NPC pirate ships that fight beside the captains (the Great War, Fleet Support).</summary>
        Pirate,
    }

    /// <summary>How a navy fights (see EnemyShipAI).</summary>
    public enum Tactic { Stern, Duel, Ram, Flee, Ambush, Snipe, Circle, Trap, Sting, Dazzle, Pinch, Hunt, Burn, Pack, Breach, Skirmish, Lance, Pounce, Ink, Puff }

    /// <summary>Flagship: each nation's massive galleon, a rare elite in later voyages.</summary>
    public enum ShipSize { Small, Medium, Large, Flagship }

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
            Navy.Scorpion, Navy.Peacock, Navy.Crab, Navy.Shark, Navy.Dragon, Navy.Penguin, Navy.Whale,
            Navy.Dolphin, Navy.Narwhal, Navy.Sabertooth, Navy.Octopus, Navy.Pufferfish,
        };

        /// <summary>The animal a navy is named for ("Merchant" for merchants).</summary>
        public static string Animal(Navy n) => n.ToString();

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
            Navy.Scorpion => Make("Scorpion Navy", Tactic.Sting, new Color(0.2f, 0.13f, 0.08f), new Color(0.85f, 0.55f, 0.15f), new Color(0.86f, 0.74f, 0.52f),
                new Color(0.75f, 0.35f, 0.05f), "Scorpion", new Color(0.35f, 0.12f, 0.05f), hp: 1.1f, speed: 1f, turn: 1.05f, mortar: 1f, swivel: 0.3f),
            Navy.Peacock => Make("Peacock Navy", Tactic.Dazzle, new Color(0.06f, 0.2f, 0.45f), new Color(0.9f, 0.72f, 0.25f), new Color(0.88f, 0.96f, 0.93f),
                new Color(0.1f, 0.6f, 0.55f), "Peacock", new Color(0.08f, 0.35f, 0.55f), hp: 0.85f, speed: 1.05f, turn: 1.1f, swivel: 1f, chase: 0.4f),
            Navy.Crab => Make("Crab Navy", Tactic.Pinch, new Color(0.62f, 0.16f, 0.08f), new Color(0.95f, 0.85f, 0.7f), new Color(0.9f, 0.8f, 0.65f),
                new Color(0.85f, 0.2f, 0.1f), "Crab", new Color(0.6f, 0.1f, 0.05f), hp: 1.6f, speed: 0.8f, turn: 1.25f, length: 0.85f, beam: 1.4f, mast: 0.85f, mortar: 0.1f),
            Navy.Shark => Make("Shark Navy", Tactic.Hunt, new Color(0.3f, 0.36f, 0.42f), new Color(0.92f, 0.92f, 0.9f), new Color(0.55f, 0.6f, 0.65f),
                new Color(0.75f, 0.1f, 0.1f), "Shark", new Color(0.18f, 0.22f, 0.27f), hp: 1f, speed: 1.18f, turn: 1.1f, length: 1.15f, beam: 0.85f, swivel: 0.4f, mortar: 0.05f),
            Navy.Dragon => Make("Dragon Navy", Tactic.Burn, new Color(0.22f, 0.05f, 0.05f), new Color(0.85f, 0.6f, 0.15f), new Color(0.55f, 0.1f, 0.08f),
                new Color(0.95f, 0.45f, 0.05f), "Dragon", new Color(0.95f, 0.75f, 0.2f), hp: 1.3f, speed: 0.95f, chase: 0.8f, mortar: 0.3f),
            Navy.Penguin => Make("Penguin Navy", Tactic.Pack, new Color(0.06f, 0.07f, 0.09f), new Color(0.95f, 0.95f, 0.97f), new Color(0.95f, 0.96f, 0.98f),
                new Color(0.95f, 0.55f, 0.1f), "Penguin", new Color(0.06f, 0.07f, 0.09f), hp: 0.7f, speed: 1.08f, turn: 1.15f, length: 0.75f, beam: 1.05f, mast: 0.85f, mortar: 0f, swivel: 0.3f),
            Navy.Whale => Make("Whale Navy", Tactic.Breach, new Color(0.2f, 0.26f, 0.34f), new Color(0.75f, 0.78f, 0.8f), new Color(0.7f, 0.75f, 0.8f),
                new Color(0.25f, 0.45f, 0.75f), "Whale", new Color(0.15f, 0.2f, 0.3f), hp: 2.2f, speed: 0.75f, turn: 0.7f, length: 1.35f, beam: 1.3f, chase: 0.1f, mortar: 0.15f),
            Navy.Dolphin => Make("Dolphin Navy", Tactic.Skirmish, new Color(0.42f, 0.55f, 0.66f), new Color(0.9f, 0.93f, 0.95f), new Color(0.85f, 0.92f, 0.97f),
                new Color(0.2f, 0.7f, 0.85f), "Dolphin", new Color(0.25f, 0.4f, 0.55f), hp: 0.75f, speed: 1.3f, turn: 1.4f, length: 1.05f, beam: 0.8f, swivel: 0.9f, mortar: 0f),
            Navy.Narwhal => Make("Narwhal Navy", Tactic.Lance, new Color(0.36f, 0.38f, 0.42f), new Color(0.2f, 0.22f, 0.26f), new Color(0.8f, 0.82f, 0.85f),
                new Color(0.4f, 0.6f, 0.8f), "Narwhal", new Color(0.22f, 0.25f, 0.3f), hp: 1.15f, speed: 1.05f, turn: 0.95f, chase: 0.3f),
            Navy.Sabertooth => Make("Sabertooth Navy", Tactic.Pounce, new Color(0.3f, 0.2f, 0.12f), new Color(0.9f, 0.85f, 0.72f), new Color(0.55f, 0.48f, 0.38f),
                new Color(0.6f, 0.4f, 0.15f), "Sabertooth", new Color(0.25f, 0.15f, 0.08f), hp: 1.2f, speed: 1.1f, turn: 1.1f, swivel: 0.6f),
            Navy.Octopus => Make("Octopus Navy", Tactic.Ink, new Color(0.32f, 0.12f, 0.35f), new Color(0.85f, 0.45f, 0.6f), new Color(0.45f, 0.3f, 0.5f),
                new Color(0.7f, 0.25f, 0.75f), "Octopus", new Color(0.9f, 0.6f, 0.85f), hp: 1.1f, turn: 1.1f, barrel: 0.7f, swivel: 0.4f),
            Navy.Pufferfish => Make("Pufferfish Navy", Tactic.Puff, new Color(0.85f, 0.7f, 0.25f), new Color(0.4f, 0.3f, 0.15f), new Color(0.95f, 0.9f, 0.7f),
                new Color(0.9f, 0.65f, 0.1f), "Pufferfish", new Color(0.45f, 0.32f, 0.1f), hp: 1.3f, speed: 0.85f, length: 0.8f, beam: 1.3f, swivel: 0.6f),
            Navy.Ghost => Make("Ghost Fleet", Tactic.Circle, new Color(0.28f, 0.36f, 0.34f), new Color(0.55f, 0.95f, 0.75f), new Color(0.6f, 0.75f, 0.7f),
                new Color(0.35f, 0.95f, 0.65f), "Skull", new Color(0.2f, 0.9f, 0.6f), hp: 1.3f, speed: 1.05f, turn: 1.1f, swivel: 0.5f, mortar: 0f, barrel: 0f),
            Navy.Leviathan => Make("The Leviathan", Tactic.Ram, new Color(0.08f, 0.36f, 0.38f), new Color(0.75f, 0.68f, 0.42f), new Color(0.1f, 0.3f, 0.3f),
                new Color(0.85f, 0.3f, 0.18f), "Skull", new Color(0.85f, 0.3f, 0.18f), hp: 4.5f, speed: 1.3f, turn: 1.25f, swivel: 0f, mortar: 0f, chase: 0f, barrel: 0f),
            Navy.GiantWhale => Make("The Giant Whale", Tactic.Ram, new Color(0.2f, 0.25f, 0.31f), new Color(0.72f, 0.7f, 0.66f), new Color(0.2f, 0.25f, 0.31f),
                new Color(0.75f, 0.85f, 0.95f), "Skull", new Color(0.75f, 0.85f, 0.95f), hp: 6f, speed: 1.05f, turn: 0.8f, swivel: 0f, mortar: 0f, chase: 0f, barrel: 0f),
            Navy.Kraken => Make("The Kraken", Tactic.Ram, new Color(0.48f, 0.12f, 0.14f), new Color(0.86f, 0.55f, 0.5f), new Color(0.48f, 0.12f, 0.14f),
                new Color(0.95f, 0.75f, 0.15f), "Skull", new Color(0.95f, 0.75f, 0.15f), hp: 4f, speed: 0.6f, turn: 0.9f, swivel: 0f, mortar: 0f, chase: 0f, barrel: 0f, length: 0.55f, beam: 1.6f),
            Navy.Tortuga => Make("Tortuga", Tactic.Flee, new Color(0.27f, 0.29f, 0.19f), new Color(0.63f, 0.6f, 0.54f), new Color(0.27f, 0.29f, 0.19f),
                new Color(0.55f, 0.2f, 0.15f), "Skull", new Color(0.55f, 0.2f, 0.15f), hp: 8f, speed: 0.5f, turn: 0.5f, swivel: 0f, mortar: 0f, chase: 0f, barrel: 0f, length: 0.9f, beam: 2.2f),
            Navy.Pirate => Make("Pirate Brotherhood", Tactic.Duel, new Color(0.09f, 0.08f, 0.08f), new Color(0.72f, 0.14f, 0.12f), new Color(0.13f, 0.12f, 0.12f),
                new Color(0.08f, 0.08f, 0.08f), "Skull", new Color(0.95f, 0.93f, 0.88f), hp: 1.3f, speed: 1.05f, turn: 1.05f, swivel: 0.6f, mortar: 0.3f, chase: 0.5f, barrel: 0.2f),
            Navy.Eagle => new NavyStyle
            {
                name = "Eagle Navy",
                hull = new Color(0.12f, 0.14f, 0.18f), trim = new Color(0.55f, 0.6f, 0.68f),
                deck = new Color(0.38f, 0.33f, 0.28f), sail = new Color(0.62f, 0.64f, 0.66f), flag = new Color(0.2f, 0.45f, 0.85f),
                figurehead = "", emblem = "Eagle", emblemColor = new Color(0.15f, 0.3f, 0.65f),
            },
            Navy.Lion => new NavyStyle
            {
                name = "Lion Navy",
                hull = new Color(0.25f, 0.08f, 0.06f), trim = new Color(0.85f, 0.65f, 0.2f),
                deck = new Color(0.45f, 0.35f, 0.24f), sail = new Color(0.92f, 0.86f, 0.7f), flag = new Color(0.95f, 0.75f, 0.1f),
                figurehead = "", emblem = "Lion", emblemColor = new Color(0.62f, 0.12f, 0.08f),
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
