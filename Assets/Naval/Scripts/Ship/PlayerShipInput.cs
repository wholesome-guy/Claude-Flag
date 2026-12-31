using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>W/S raise and lower sail (hold to keep going), A/D steer. Also respawns the player after sinking.</summary>
    [RequireComponent(typeof(ShipController), typeof(Health))]
    public class PlayerShipInput : MonoBehaviour
    {
        public float respawnDelay = 6f;
        [Tooltip("While W or S is held, the sails step again after this many seconds.")]
        public float sailRepeatDelay = 0.45f;

        float nextRepeat;

        ShipController ship;
        Health health;
        ShipBuoyancy buoyancy;

        void Start()
        {
            ship = GetComponent<ShipController>();
            health = GetComponent<Health>();
            buoyancy = GetComponent<ShipBuoyancy>();
            health.Died += _ => StartCoroutine(SinkAndRespawn());
        }

        /// <summary>In a run a sunk captain stays sunk (the run decides what happens next).</summary>
        bool CanRespawn => RunDirector.Instance == null;

        void Sunk()
        {
            ship.controlsEnabled = false;
            ship.sailLevel = 0;
            ship.steerInput = 0f;
            if (buoyancy) buoyancy.Sink();
            FX.Explosion(transform.position + Vector3.up * 3f, 2f);
            var b = GetComponent<ShipBuilder>();
            FX.ShipSinks(transform.position, b ? b.length : 30f, b ? b.beam : 8f);
        }

        void Update()
        {
            var kb = Keyboard.current;
            bool touch = TouchControls.On;
            if ((kb == null && !touch) || !ship.controlsEnabled) return;
            // Typing a name, or the solo Esc menu (the game is paused): the keys aren't for the ship.
            // Not GameUI.Blocking: co-op crews keep sailing while they pick cards.
            if (RunHUD.Typing || (PauseMenu.Open && !Net.Online)) { ship.steerInput = 0f; return; }

            // Tap W/S to step the sails; hold to keep stepping until full sail / furled.
            // The tutorial lets through only the keys its current step teaches.
            bool canUp = Tutorial.Allows(Tutorial.Control.SailUp), canDown = Tutorial.Allows(Tutorial.Control.SailDown);
            // By touch the joystick is the keys: up is W, down is S.
            bool up = canUp && (touch ? TouchControls.SailUp : kb.wKey.isPressed || kb.upArrowKey.isPressed);
            bool down = canDown && (touch ? TouchControls.SailDown : kb.sKey.isPressed || kb.downArrowKey.isPressed);
            if (canUp && (touch ? TouchControls.SailUpPressed : kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)) { StepSail(1); nextRepeat = Time.time + sailRepeatDelay; }
            else if (canDown && (touch ? TouchControls.SailDownPressed : kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)) { StepSail(-1); nextRepeat = Time.time + sailRepeatDelay; }
            else if ((up ^ down) && Time.time >= nextRepeat) { StepSail(up ? 1 : -1); nextRepeat = Time.time + sailRepeatDelay; }

            float steer = 0f;
            if (touch)
            {
                steer = TouchControls.Stick.x;
                if (!Tutorial.Allows(steer < 0f ? Tutorial.Control.SteerLeft : Tutorial.Control.SteerRight)) steer = 0f;
                ship.steerInput = steer;
                return;
            }
            if ((kb.aKey.isPressed || kb.leftArrowKey.isPressed) && Tutorial.Allows(Tutorial.Control.SteerLeft)) steer -= 1f;
            if ((kb.dKey.isPressed || kb.rightArrowKey.isPressed) && Tutorial.Allows(Tutorial.Control.SteerRight)) steer += 1f;
            ship.steerInput = steer;
        }

        void StepSail(int dir) => ship.sailLevel = Mathf.Clamp(ship.sailLevel + dir, 0, ship.MaxSailLevel);

        IEnumerator SinkAndRespawn()
        {
            Sunk();
            if (!CanRespawn) yield break;
            yield return new WaitForSeconds(respawnDelay);

            var rb = ship.Body;
            Vector3 p = transform.position;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = new Vector3(p.x, OceanWaves.SeaLevel, p.z);
            rb.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            if (buoyancy) buoyancy.Restore();
            health.ResetHealth();
            ship.controlsEnabled = true;
        }
    }
}
