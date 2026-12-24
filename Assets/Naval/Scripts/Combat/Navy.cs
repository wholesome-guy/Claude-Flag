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
    }

    public enum ShipSize { Small, Medium, Large }

    public struct NavyStyle
    {
        public string name;
        public Color hull, trim, deck, sail, flag;
    }

    public static class Navies
    {
        public static readonly Navy[] Warlike = { Navy.Eagle, Navy.Lion, Navy.Rhino };

        public static NavyStyle Style(Navy n) => n switch
        {
            Navy.Eagle => new NavyStyle
            {
                name = "Eagle Navy",
                hull = new Color(0.12f, 0.14f, 0.18f), trim = new Color(0.55f, 0.6f, 0.68f),
                deck = new Color(0.38f, 0.33f, 0.28f), sail = new Color(0.62f, 0.64f, 0.66f), flag = new Color(0.2f, 0.45f, 0.85f),
            },
            Navy.Lion => new NavyStyle
            {
                name = "Lion Navy",
                hull = new Color(0.25f, 0.08f, 0.06f), trim = new Color(0.85f, 0.65f, 0.2f),
                deck = new Color(0.45f, 0.35f, 0.24f), sail = new Color(0.92f, 0.86f, 0.7f), flag = new Color(0.95f, 0.75f, 0.1f),
            },
            Navy.Rhino => new NavyStyle
            {
                name = "Rhino Navy",
                hull = new Color(0.22f, 0.22f, 0.2f), trim = new Color(0.35f, 0.42f, 0.25f),
                deck = new Color(0.4f, 0.36f, 0.3f), sail = new Color(0.55f, 0.52f, 0.45f), flag = new Color(0.25f, 0.6f, 0.2f),
            },
            _ => new NavyStyle
            {
                name = "Merchant",
                hull = new Color(0.42f, 0.3f, 0.18f), trim = new Color(0.6f, 0.5f, 0.35f),
                deck = new Color(0.55f, 0.45f, 0.32f), sail = new Color(0.97f, 0.95f, 0.9f), flag = new Color(0.95f, 0.95f, 0.95f),
            },
        };
    }
}
