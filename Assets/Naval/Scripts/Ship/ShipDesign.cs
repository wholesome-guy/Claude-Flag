using UnityEngine;

namespace Naval
{
    /// <summary>How a ship's sails are cut.</summary>
    public enum SailCut
    {
        /// <summary>Square sails on yards (the classic look).</summary>
        Square,
        /// <summary>Triangular sails hung from long slanted yards.</summary>
        Lateen,
        /// <summary>Junk sails: fanned, with battens across them.</summary>
        Junk,
        /// <summary>Bat or dragon wings: ribbed, with a scalloped lower edge.</summary>
        Wing,
        /// <summary>Tall triangles that stand up like a shark's dorsal fin.</summary>
        Fin,
        /// <summary>Rounded tops, like feathers.</summary>
        Feather,
        /// <summary>Ragged and torn along the bottom.</summary>
        Tattered,
    }

    /// <summary>
    /// The shape of a nation's ships, on top of its colours: hull lines, castles, rig and the animal
    /// carvings (see <see cref="ShipOrnaments"/>). Everything here is fixed per nation, so every machine
    /// in a co-op game builds the same ship without needing a random seed.
    /// </summary>
    public struct ShipDesign
    {
        /// <summary>Bow fullness: high is round and blunt, low is a sharp cutwater.</summary>
        public float bowPow;
        /// <summary>How much the stern narrows (0 = square and wide, 1 = very pinched).</summary>
        public float sternTaper;
        /// <summary>Sheer curve (rise of the deck towards the ends) and the extra kick at the bow.</summary>
        public float sheer, bowKick;
        /// <summary>Stern castle and forecastle heights (1 = normal).</summary>
        public float castle, forecastle;
        /// <summary>Masts (0 = the hull size decides), how far they lean back (degrees) and the sail cut.</summary>
        public int masts;
        public float rake;
        public SailCut sails;
        /// <summary>Sail width and height multipliers.</summary>
        public float sailWidth, sailHeight;
        /// <summary>Carvings to add (an animal name ShipOrnaments knows; empty for none).</summary>
        public string ornament;

        public static ShipDesign Default => new ShipDesign
        {
            bowPow = 2.9f, sternTaper = 0.35f, sheer = 1f, bowKick = 1f, castle = 1f, forecastle = 1f,
            masts = 0, rake = 0f, sails = SailCut.Square, sailWidth = 1f, sailHeight = 1f, ornament = "",
        };
    }

    public static class ShipDesigns
    {
        static ShipDesign D(string ornament, float bow = 2.9f, float stern = 0.35f, float sheer = 1f, float kick = 1f,
            float castle = 1f, float fore = 1f, int masts = 0, float rake = 0f, SailCut sails = SailCut.Square,
            float sailW = 1f, float sailH = 1f) => new ShipDesign
        {
            ornament = ornament, bowPow = bow, sternTaper = stern, sheer = sheer, bowKick = kick, castle = castle,
            forecastle = fore, masts = masts, rake = rake, sails = sails, sailWidth = sailW, sailHeight = sailH,
        };

        public static ShipDesign For(Navy n) => n switch
        {
            Navy.Eagle => D("Eagle", bow: 2.2f, stern: 0.5f, rake: 6f, sails: SailCut.Feather, sailW: 1.05f),
            Navy.Lion => D("Lion", bow: 3.4f, castle: 1.25f, fore: 1.2f, sailW: 1.1f),
            Navy.Rhino => D("Rhino", bow: 4.5f, stern: 0.15f, sheer: 0.5f, kick: 0.3f, castle: 0.7f, fore: 1.4f, masts: 2, sailW: 0.9f),
            Navy.Merchant => D("Merchant", bow: 3.6f, stern: 0.2f, castle: 1.1f, fore: 0.8f, sailW: 1.1f),
            Navy.Crocodile => D("Crocodile", bow: 1.6f, stern: 0.6f, sheer: 0.35f, kick: 0.1f, castle: 0.45f, fore: 0.4f, sails: SailCut.Junk, sailH: 0.85f),
            Navy.Bear => D("Bear", bow: 4f, stern: 0.2f, sheer: 1.3f, castle: 1.35f, fore: 1.3f, sailW: 1.15f),
            Navy.Deer => D("Deer", bow: 1.9f, stern: 0.55f, sheer: 1.4f, kick: 1.6f, castle: 0.8f, rake: 9f, sails: SailCut.Lateen, sailW: 0.9f),
            Navy.Tortoise => D("Tortoise", bow: 5f, stern: 0.1f, sheer: 0.4f, kick: 0.2f, castle: 0.5f, fore: 0.5f, masts: 2, sails: SailCut.Junk, sailH: 0.8f),
            Navy.Cat => D("Cat", bow: 2.4f, stern: 0.45f, sheer: 1.2f, kick: 1.4f, rake: 8f, sails: SailCut.Lateen),
            Navy.Crane => D("Crane", bow: 1.8f, stern: 0.5f, sheer: 1.6f, kick: 2.2f, castle: 0.9f, fore: 0.6f, rake: 4f, sails: SailCut.Feather, sailH: 1.15f),
            Navy.Leopard => D("Leopard", bow: 2f, stern: 0.5f, rake: 10f, sails: SailCut.Lateen, sailW: 0.95f),
            Navy.Spider => D("Spider", bow: 3f, stern: 0.6f, sheer: 0.7f, castle: 0.6f, fore: 0.6f, rake: -6f, sails: SailCut.Tattered),
            Navy.Elephant => D("Elephant", bow: 4.6f, stern: 0.15f, sheer: 0.8f, castle: 1.4f, fore: 1.5f, sailW: 1.2f),
            Navy.Giraffe => D("Giraffe", bow: 2.6f, stern: 0.4f, sheer: 1.2f, masts: 3, sailW: 0.8f, sailH: 1.25f),
            Navy.Scorpion => D("Scorpion", bow: 2.4f, stern: 0.3f, sheer: 0.6f, kick: 0.5f, castle: 0.6f, fore: 0.7f, masts: 2, rake: -4f, sails: SailCut.Lateen, sailW: 0.95f),
            Navy.Peacock => D("Peacock", bow: 2.3f, stern: 0.45f, sheer: 1.5f, kick: 1.5f, castle: 1.2f, masts: 3, sails: SailCut.Feather, sailW: 1.1f, sailH: 1.1f),
            Navy.Crab => D("Crab", bow: 5.5f, stern: 0.05f, sheer: 0.3f, kick: 0.1f, castle: 0.6f, fore: 0.5f, masts: 2, sails: SailCut.Junk, sailW: 1.15f, sailH: 0.85f),
            Navy.Shark => D("Shark", bow: 1.5f, stern: 0.7f, sheer: 0.5f, kick: 0.6f, castle: 0.5f, fore: 0.4f, masts: 2, rake: 12f, sails: SailCut.Fin, sailW: 1.1f),
            Navy.Dragon => D("Dragon", bow: 2.1f, stern: 0.55f, sheer: 1.6f, kick: 2f, castle: 1.1f, fore: 0.8f, rake: 5f, sails: SailCut.Wing, sailW: 1.2f),
            Navy.Penguin => D("Penguin", bow: 4.2f, stern: 0.3f, sheer: 1.1f, kick: 0.6f, castle: 0.7f, fore: 0.7f, masts: 1, sailW: 0.9f, sailH: 0.9f),
            Navy.Whale => D("Whale", bow: 6f, stern: 0.55f, sheer: 0.6f, kick: 0.4f, castle: 0.6f, fore: 0.3f, sails: SailCut.Junk, sailW: 1.1f),
            Navy.Dolphin => D("Dolphin", bow: 1.7f, stern: 0.65f, sheer: 0.9f, kick: 1.2f, castle: 0.5f, fore: 0.5f, masts: 2, rake: 14f, sails: SailCut.Fin, sailW: 0.9f),
            Navy.Narwhal => D("Narwhal", bow: 2.6f, stern: 0.5f, sheer: 0.7f, kick: 0.8f, castle: 0.7f, fore: 0.8f, masts: 2, rake: 7f, sails: SailCut.Lateen, sailW: 1.05f),
            Navy.Sabertooth => D("Sabertooth", bow: 2.8f, stern: 0.4f, sheer: 1.1f, kick: 1.2f, castle: 1.1f, fore: 1f, rake: 3f, sails: SailCut.Tattered, sailW: 1.05f),
            Navy.Octopus => D("Octopus", bow: 3.8f, stern: 0.25f, sheer: 0.9f, castle: 1.3f, fore: 0.6f, masts: 2, rake: -3f, sails: SailCut.Wing, sailW: 1f),
            Navy.Ghost => D("Ghost", bow: 2.6f, stern: 0.3f, sheer: 1.5f, kick: 1.3f, castle: 1.5f, fore: 1.1f, masts: 3, rake: -2f, sails: SailCut.Tattered, sailW: 1.05f, sailH: 1.1f),
            Navy.Pirate => D("Pirate", bow: 2.4f, stern: 0.4f, sheer: 1.3f, kick: 1.2f, castle: 1.3f, fore: 1f, masts: 3, rake: 2f, sails: SailCut.Tattered, sailW: 1.05f, sailH: 1.05f),
            Navy.Pufferfish => D("Pufferfish", bow: 5.2f, stern: 0.2f, sheer: 0.9f, kick: 0.6f, castle: 0.7f, fore: 0.7f, masts: 1, sails: SailCut.Feather, sailW: 1.05f),
            _ => ShipDesign.Default,
        };
    }
}
