using UnityEngine;

namespace Naval
{
    /// <summary>
    /// A coopered barrel (the Barrel piece of the world kit, 1 m tall along local Y): grooved staves, riveted hoops, set-in
    /// lids and a painted band round the middle in the barrel's type colour (fire red, oil black, nails grey).
    /// </summary>
    public static class BarrelModel
    {
        public static Color BandColor(Projectile.Kind k) => k switch
        {
            Projectile.Kind.BarrelFire => new Color(0.85f, 0.2f, 0.07f),
            Projectile.Kind.BarrelOil => new Color(0.06f, 0.06f, 0.06f),
            Projectile.Kind.BarrelFireShip => new Color(0.95f, 0.55f, 0.1f),
            Projectile.Kind.BarrelSmoke => new Color(0.85f, 0.85f, 0.82f),
            _ => new Color(0.62f, 0.64f, 0.66f),
        };

        /// <summary>A barrel of <paramref name="kind"/>, <paramref name="height"/> metres tall. <paramref name="plain"/>: all wood, no painted band (the kegs on deck).</summary>
        public static GameObject Create(Projectile.Kind kind, float height, string name = "Barrel", bool plain = false)
        {
            Material Slot(string slot) => slot switch
            {
                "iron" => ShipMaterials.Lit(new Color(0.12f, 0.12f, 0.14f), 0.5f),
                "woodLight" => ShipMaterials.Lit(new Color(0.58f, 0.38f, 0.19f), 0.18f),
                "band" when !plain => ShipMaterials.Lit(BandColor(kind), 0.3f),
                _ => ShipMaterials.Lit(new Color(0.46f, 0.28f, 0.13f), 0.2f),
            };
            var go = ShipKit.Spawn("Barrel", null, Vector3.zero, Quaternion.identity, Vector3.one, Slot, name);
            if (go == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = name;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.GetComponent<MeshRenderer>().sharedMaterial = Slot("wood");
                go.transform.localScale = new Vector3(0.7f, 0.5f, 0.7f) * height;
                return go;
            }
            go.transform.localScale = Vector3.one * height;
            return go;
        }
    }
}
