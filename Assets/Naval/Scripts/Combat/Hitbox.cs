using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A collider that stands in for a Health it is not parented to, such as the Leviathan's serpent body,
    /// which swims along its own path apart from the hidden ship that carries its Health. Shots, blasts and
    /// lock-on find the owner through <see cref="Health.Of"/>. Hitboxes sit on <see cref="Layer"/>, which
    /// collides with nothing, so they take hits without pushing ships around.
    /// </summary>
    public class Hitbox : MonoBehaviour
    {
        public Health owner;

        /// <summary>An unnamed layer kept free for hitboxes: queries see it, physics ignores it.</summary>
        public const int Layer = 8;

        static bool layerReady;

        public static void PrepareLayer()
        {
            if (layerReady) return;
            layerReady = true;
            for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(Layer, i, true);
        }
    }
}
