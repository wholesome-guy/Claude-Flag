using UnityEngine;

namespace Naval
{
    /// <summary>
    /// How numbers are shown. The game runs on small numbers (a cannonball does 9), but a game about
    /// blowing ships up wants big ones: every hull, damage and XP figure on screen is shown ten times
    /// larger, so a broadside reads 450 instead of 45. Only the display changes, never the balance.
    /// </summary>
    public static class Num
    {
        public const float Scale = 10f;

        public static int Of(float v) => Mathf.RoundToInt(v * Scale);

        /// <summary>"1,250" style.</summary>
        public static string Show(float v) => Of(v).ToString("N0");
    }
}
