using UnityEngine;

namespace Naval
{
    /// <summary>
    /// On every enemy ship: shows its broadsides, chase guns and ram runs on the water before they come
    /// (see <see cref="Telegraph"/>). The host's AI calls <see cref="Warn"/>; the warning is sent on to
    /// every crewmate as a boss event, so all machines paint the same lane.
    /// </summary>
    public class ShipTelegraph : MonoBehaviour, IBossEvents
    {
        public const byte EvBroadsideRight = 220, EvBroadsideLeft = 221, EvChase = 222, EvRam = 223, EvRamEnd = 224;
        /// <summary>The attack director put the ship in standby (amber pennant over it) or let it attack again.</summary>
        public const byte EvStandby = 225, EvActive = 226;
        public const byte First = EvBroadsideRight, Last = EvActive;

        /// <summary>Seconds between the warning and the guns going off.</summary>
        public const float BroadsideWindup = 1.0f, ChaseWindup = 0.7f;

        ShipBuilder builder;
        Health health;
        Telegraph ram;
        Transform pennant;
        static Material pennantMat;

        void Awake()
        {
            builder = GetComponent<ShipBuilder>();
            health = GetComponent<Health>();
        }

        float Length => builder ? builder.length : 30f;
        float Beam => builder ? builder.beam : 8f;

        /// <summary>Host: warn about an attack on <paramref name="target"/> here and on every machine.</summary>
        public void Warn(byte kind, Health target)
        {
            if (health == null) health = GetComponent<Health>();
            BossEvents.Send(this, health, kind, target, target ? target.transform.position : transform.position);
        }

        public void OnBossEvent(byte kind, Health target, Vector3 pos)
        {
            if (this == null || (health && health.IsDead)) return;
            Transform tt = target ? target.transform : null;
            float dist = Ballistics.FlatDistance(transform.position, pos);
            switch (kind)
            {
                case EvBroadsideRight:
                case EvBroadsideLeft:
                {
                    float s = kind == EvBroadsideRight ? 1f : -1f;
                    Telegraph.Lane(transform, new Vector3(s * Beam * 0.5f, 0f, 0f), tt, transform.right * s,
                        dist + 25f, Mathf.Max(10f, Length * 0.75f), BroadsideWindup);
                    break;
                }
                case EvChase:
                    Telegraph.Lane(transform, new Vector3(0f, 0f, Length * 0.5f), tt, transform.forward,
                        dist + 20f, 7f, ChaseWindup + 0.3f);
                    break;
                case EvRam:
                    if (ram) ram.Stop();
                    ram = Telegraph.Path(transform, new Vector3(0f, 0f, Length * 0.5f), Mathf.Clamp(dist + 15f, 30f, 180f), Beam * 1.5f, 7f);
                    break;
                case EvRamEnd:
                    if (ram) ram.Stop();
                    ram = null;
                    break;
                case EvStandby:
                    ShowPennant(true);
                    break;
                case EvActive:
                    ShowPennant(false);
                    break;
            }
        }

        void Update()
        {
            // A ram run shows the path ahead; it ends when the ship sinks.
            if (ram && health && health.IsDead) { ram.Stop(); ram = null; }
            if (pennant)
            {
                if (health && health.IsDead) { Destroy(pennant.gameObject); pennant = null; return; }
                // A slow spin and bob, so it reads as a marker and not part of the rig.
                pennant.localRotation = Quaternion.Euler(0f, Time.time * 90f, 45f);
                pennant.localPosition = new Vector3(0f, PennantHeight + Mathf.Sin(Time.time * 2f) * 0.6f, 0f);
            }
        }

        float PennantHeight => (builder ? builder.mastHeight + builder.freeboard : 26f) + 5f;

        /// <summary>Standby tell: an amber diamond floating over the mast. Holding off, not attacking.</summary>
        void ShowPennant(bool on)
        {
            if (!on) { if (pennant) pennant.gameObject.SetActive(false); return; }
            if (!pennant)
            {
                if (!pennantMat) pennantMat = ShipMaterials.Emissive(new Color(1f, 0.68f, 0.12f), 2.2f);
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(go.GetComponent<Collider>());
                go.name = "Standby Pennant";
                go.GetComponent<MeshRenderer>().sharedMaterial = pennantMat;
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pennant = go.transform;
                pennant.SetParent(transform, false);
                pennant.localScale = Vector3.one * 2.6f;
            }
            pennant.gameObject.SetActive(true);
        }
    }
}
