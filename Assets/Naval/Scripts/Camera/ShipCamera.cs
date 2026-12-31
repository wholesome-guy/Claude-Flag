using UnityEngine;
using UnityEngine.InputSystem;

namespace Naval
{
    /// <summary>
    /// Smooth third-person orbit camera that follows the captain at the helm (or the ship if it has
    /// no captain). Mouse orbits, scroll zooms, and aiming pulls in tighter over the shoulder.
    /// The camera never dips below the waves. Once you've sunk (or escaped) it can follow a crewmate
    /// instead (<see cref="spectating"/>): then it shows exactly what that player's camera shows (their
    /// view arrives over the network, see Captain.ViewOffset) and the mouse does nothing.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ShipCamera : MonoBehaviour
    {
        [Tooltip("The ship. If it has a captain, the camera follows the captain instead.")]
        public Transform target;
        public bool followCaptain = true;

        [Header("Orbit")]
        public float distance = 15f;
        public float minDistance = 6f, maxDistance = 55f;
        [Tooltip("Look-at point height above the captain's feet (or the ship's waterline).")]
        public float height = 2.4f;
        public float mouseSensitivity = 0.09f;
        public float minPitch = -12f, maxPitch = 65f;
        public float followSmoothTime = 0.18f;
        public float rotationSmoothing = 18f;

        [Header("Aiming")]
        public float aimDistance = 10f;
        public float aimHeight = 2.2f;
        public float aimFov = 48f;
        public float normalFov = 60f;
        public float aimSensitivityScale = 0.6f;

        [HideInInspector] public bool aiming;
        /// <summary>Mortar aiming: the view rises to a lookout's height and zooms in like a spyglass to
        /// <see cref="spyglassFov"/>, with the mouse slowed to match.</summary>
        [HideInInspector] public bool spyglass;
        [HideInInspector] public float spyglassFov = 20f;
        float baseNear = -1f;
        float spyBlend;
        /// <summary>0..1: how far into the spyglass view (for the HUD's lens overlay).</summary>
        public float Spyglass01 => Mathf.SmoothStep(0f, 1f, spyBlend);
        /// <summary>A crewmate to watch instead of our own ship (set by RunHUD once we've sunk).</summary>
        [HideInInspector] public Captain spectating;
        public static Captain Spectating { get; private set; }

        // ---------- camera shake: one shared, capped shake ----------
        // Explosions add trauma; it decays quickly, never goes above 1, and the shake grows with its
        // square, so one nearby blast is a punch and a full bombardment is a rumble, never a blur.
        static float trauma;
        public const float MaxShakeMetres = 0.32f, MaxShakeDegrees = 1.4f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetShake() => trauma = 0f;

        /// <summary>A jolt from something at <paramref name="at"/>: fades out with distance from the camera.</summary>
        public static void Shake(Vector3 at, float amount, float range = 110f)
        {
            var cam = Camera.main;
            if (cam == null) return;
            float d = Vector3.Distance(cam.transform.position, at);
            float k = 1f - Mathf.Clamp01((d - 12f) / Mathf.Max(1f, range - 12f));
            // Each hit adds less the more shaken we already are, so a barrage saturates instead of stacking.
            trauma = Mathf.Min(1f, trauma + amount * k * (1f - trauma * 0.6f));
        }

        public float Yaw => yaw;
        /// <summary>Where the mouse has the camera heading, before smoothing catches up.</summary>
        public float TargetYaw => targetYaw;
        public float Pitch => pitch;

        Camera cam;
        float yaw, pitch = 12f, targetYaw, targetPitch = 12f;
        float zoom, currentDistance, aimBlend;
        /// <summary>A phone's own distance: further back, since the picture is small. Pinched to taste and kept.</summary>
        const float TouchDistance = 30f;
        const string TouchZoomKey = "Naval.TouchZoom";
        float savedZoom;
        Vector3 focus, focusVel;
        Transform follow;
        bool hasAimView;
        Vector3 aimViewOffset; // relative to the ship, in its yaw frame, so it keeps up after release
        float aimViewDistance = 9f, viewBlend;
        bool wasBlocking;
        ShipBuilder builder;
        bool hasYawLimit;
        float yawLimitCenter, yawLimitHalf; // degrees, relative to the ship's heading

        /// <summary>While aiming a battery, keep the camera's heading within +-halfRange of
        /// centerDeg (relative to the bow), so you can't swing round behind the guns.</summary>
        public void SetYawLimit(float centerDeg, float halfRange)
        {
            hasYawLimit = true;
            yawLimitCenter = centerDeg;
            yawLimitHalf = halfRange;
        }

        public void ClearYawLimit() => hasYawLimit = false;

        /// <summary>What the camera actually orbits: the captain if there is one, else the ship.</summary>
        public Transform FollowTarget => follow ? follow : target;

        /// <summary>Temporarily orbit a different point (the bow or a side rail) while aiming.</summary>
        public void SetAimView(Vector3 worldPoint, float viewDistance)
        {
            hasAimView = true;
            if (target) aimViewOffset = Quaternion.Inverse(ShipYaw) * (worldPoint - target.position);
            aimViewDistance = viewDistance;
        }

        public void ClearAimView() => hasAimView = false;

        Quaternion ShipYaw => Quaternion.Euler(0f, target ? target.eulerAngles.y : 0f, 0f);

        void Start()
        {
            cam = GetComponent<Camera>();
            zoom = currentDistance = savedZoom = TouchControls.On ? Mathf.Clamp(PlayerPrefs.GetFloat(TouchZoomKey, TouchDistance), minDistance, maxDistance) : distance;
            if (target)
            {
                var b = builder = target.GetComponent<ShipBuilder>();
                if (followCaptain && b)
                {
                    b.EnsureBuilt();
                    follow = b.Captain;
                }
                yaw = targetYaw = target.eulerAngles.y;
                focus = FollowTarget.position + Vector3.up * height;
            }
            if (TouchControls.On) return;   // a finger has no cursor to lock
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Update()
        {
            if (TouchControls.On) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            // Menus (card picks, haven, results) need the mouse: free it while one is open,
            // and grab it again when it closes.
            if (GameUI.Blocking)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                wasBlocking = true;
                return;
            }
            if (wasBlocking)
            {
                wasBlocking = false;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                // The Esc that just closed the menu mustn't also free the mouse again below.
                return;
            }
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        // The player's own view this frame, before any cinematic hit is blended over it.
        Vector3 basePos; Quaternion baseRot = Quaternion.identity; float baseFov; bool hasBase;
        // The cinematic hit's camera this frame, and how far we are towards it (0 = the player's view).
        Vector3 shotPos, shotLook; float shotWeight;
        const float ShotArc = 8f;   // metres the glide lifts at its midpoint, so it reads as a crane move

        /// <summary>Show the player's view (pos, rot, fov), blended towards a cinematic hit's camera by its weight.</summary>
        void Place(Vector3 pos, Quaternion rot, float fov)
        {
            basePos = pos; baseRot = rot; baseFov = fov; hasBase = true;
            float w = shotWeight;
            if (w > 0f)
            {
                Vector3 p = Vector3.Lerp(pos, shotPos, w) + Vector3.up * (Mathf.Sin(w * Mathf.PI) * ShotArc);
                float water = OceanWaves.HeightAt(p) + 2f;
                if (p.y < water) p.y = water;
                Vector3 look = shotLook - p;
                Quaternion shotRot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look, Vector3.up) : rot;
                pos = p;
                rot = Quaternion.Slerp(rot, shotRot, w);
                fov = Mathf.Lerp(fov, normalFov, w);
            }
            transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = fov;
        }

        void LateUpdate()
        {
            if (!target) return;
            // A cinematic hit glides the camera out to its shot and back; the player's own view keeps running
            // underneath (and is what we blend from), so the glide back lands exactly on it.
            shotWeight = HitCam.Pose(out shotPos, out shotLook, out float w) ? w : 0f;
            // A hull upgrade rebuilds the ship, captain included: pick the new captain up.
            if (followCaptain && follow == null && builder && builder.Captain) follow = builder.Captain;
            if (spectating != null && spectating.IsSunk) spectating = null;
            Spectating = spectating;
            // What we orbit: our own ship and captain, or the crewmate we're watching.
            Transform ship = spectating ? spectating.transform : target;
            Transform focusOn = spectating
                ? (spectating.Builder && spectating.Builder.Captain ? spectating.Builder.Captain : spectating.transform)
                : FollowTarget;
            bool watching = spectating != null;

            // Watching someone with a known view: copy their camera, smoothed against network jitter.
            if (watching && spectating.HasView)
            {
                Vector3 wantPos = spectating.transform.position + spectating.ViewOffset;
                Quaternion wantRot = Quaternion.Euler(spectating.ViewPitch, spectating.ViewYaw, 0f);
                float s = 1f - Mathf.Exp(-12f * Time.deltaTime);
                Vector3 p = Vector3.Lerp(hasBase ? basePos : transform.position, wantPos, s);
                Quaternion q = Quaternion.Slerp(hasBase ? baseRot : transform.rotation, wantRot, s);
                float fov = Mathf.Lerp(hasBase ? baseFov : cam.fieldOfView, spectating.ViewFov, s);
                Place(p, q, fov);
                // Pick up from here smoothly when spectating ends.
                yaw = targetYaw = q.eulerAngles.y;
                pitch = targetPitch = Mathf.Clamp(Mathf.DeltaAngle(0f, q.eulerAngles.x), minPitch, maxPitch);
                focus = p + q * Vector3.forward * currentDistance;
                // This branch skips the aim and spyglass easing below: drop them, or a spyglass held while
                // escaping stays drawn (with its 6 m near clip) over the crewmate's view all voyage.
                spyBlend = viewBlend = aimBlend = 0f;
                if (baseNear >= 0f) cam.nearClipPlane = baseNear;
                return;
            }
            float dt = Time.deltaTime;
            var mouse = Mouse.current;

            // While the ammunition wheel is up the mouse points at that instead of turning the view.
            // While a cinematic hit has the camera the mouse doesn't steer the view hidden underneath it.
            // The tutorial's first steps keep the view behind the ship: the mouse isn't taught yet.
            bool lookLocked = !Tutorial.Allows(Tutorial.Control.Look) && target != null;
            if (lookLocked)
            {
                targetYaw = Mathf.MoveTowardsAngle(targetYaw, target.eulerAngles.y, 120f * dt);
                targetPitch = Mathf.MoveTowards(targetPitch, 12f, 30f * dt);
            }
            else if ((TouchControls.On || (mouse != null && Cursor.lockState == CursorLockMode.Locked)) && !(spectating && spectating.HasView) && !HitCam.Active && !AmmoWheel.IsOpen)
            {
                // A drag on the phone comes in degrees; the settings and aiming below scale both alike.
                Vector2 d = TouchControls.On ? TouchControls.Look / mouseSensitivity : mouse.delta.ReadValue();
                float sens = mouseSensitivity * GameSettings.MouseScale * (aiming ? aimSensitivityScale : 1f);
                sens *= Mathf.Lerp(1f, Mathf.Clamp01(cam.fieldOfView / normalFov) * 1.2f, Spyglass01);
                targetYaw += d.x * sens;
                targetPitch = Mathf.Clamp(targetPitch - d.y * sens, minPitch, maxPitch);
                float scroll = TouchControls.On ? 0f : mouse.scroll.ReadValue().y;
                if (TouchControls.Pinch != 1f) zoom = Mathf.Clamp(zoom * TouchControls.Pinch, minDistance, maxDistance);
                else if (TouchControls.On && zoom != savedZoom && !TouchControls.Pinching)
                {
                    PlayerPrefs.SetFloat(TouchZoomKey, savedZoom = zoom);
                    PlayerPrefs.Save();
                }
                if (Mathf.Abs(scroll) > 0.01f) zoom = Mathf.Clamp(zoom - Mathf.Sign(scroll) * 3f, minDistance, maxDistance);
            }

            if (hasYawLimit && !watching)
            {
                // Clamp in the ship's frame, so the view also swings round with the ship as it turns.
                float shipYaw = target.eulerAngles.y;
                float rel = Mathf.DeltaAngle(shipYaw + yawLimitCenter, targetYaw);
                targetYaw = shipYaw + yawLimitCenter + Mathf.Clamp(rel, -yawLimitHalf, yawLimitHalf);
            }

            float k = 1f - Mathf.Exp(-rotationSmoothing * dt);
            yaw = Mathf.LerpAngle(yaw, targetYaw, k);
            pitch = Mathf.Lerp(pitch, targetPitch, k);

            aimBlend = Mathf.MoveTowards(aimBlend, aiming && !watching ? 1f : 0f, dt * 4f);
            float blend = Mathf.SmoothStep(0f, 1f, aimBlend);
            // Glide between the captain and the bow/side viewpoint used for cannon aiming.
            viewBlend = Mathf.MoveTowards(viewBlend, hasAimView && !watching ? 1f : 0f, dt * 2.5f);
            float vb = Mathf.SmoothStep(0f, 1f, viewBlend);

            spyBlend = Mathf.MoveTowards(spyBlend, spyglass && !watching ? 1f : 0f, dt * 4f);
            float sb = Spyglass01;
            float wantDist = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(zoom, aimDistance, blend), aimViewDistance, vb), 3f, sb);
            currentDistance = Mathf.Lerp(currentDistance, wantDist, 1f - Mathf.Exp(-6f * dt));
            // Up above the masthead with the glass, so your own sails never block the view.
            float spyH = builder ? builder.mastHeight * builder.transform.lossyScale.y + 5f : 30f;
            float h = Mathf.Lerp(Mathf.Lerp(height, aimHeight, blend), spyH, sb);

            // Follow the captain's position but not the deck's rocking, so the view stays steady.
            Vector3 captainFocus = focusOn.position + Vector3.up * h;
            Vector3 aimViewPoint = ship.position + ShipYaw * aimViewOffset;
            Vector3 wantFocus = Vector3.Lerp(captainFocus, aimViewPoint, vb);
            focus = Vector3.SmoothDamp(focus, wantFocus, ref focusVel, followSmoothTime);

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pos = focus - rot * Vector3.forward * currentDistance;
            pos += rot * Vector3.right * (blend * (1f - vb) * (1f - sb) * 1.5f); // over-the-shoulder offset while aiming

            float water = OceanWaves.HeightAt(pos) + 1.5f;
            if (pos.y < water) pos.y = water;

            Place(pos, rot, Mathf.Lerp(Mathf.Lerp(normalFov, aimFov, blend), spyglassFov, sb));
            if (trauma > 0f)
            {
                trauma = Mathf.Max(0f, trauma - Time.unscaledDeltaTime * 1.6f);
                float shake = trauma * trauma, tt = Time.unscaledTime * 22f;
                Quaternion shown = transform.rotation;
                Vector3 off = new Vector3(Mathf.PerlinNoise(tt, 1.3f) - 0.5f, Mathf.PerlinNoise(2.1f, tt) - 0.5f, 0f) * 2f * MaxShakeMetres * shake;
                transform.position += shown * off;
                transform.rotation = shown * Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(tt * 0.7f, 5.5f) - 0.5f) * 2f * MaxShakeDegrees * shake);
            }
            // In the glass, clip away the nearest rigging (anything within a few metres of the lens).
            if (baseNear < 0f) baseNear = cam.nearClipPlane;
            cam.nearClipPlane = Mathf.Lerp(Mathf.Lerp(baseNear, 6f, sb), baseNear, shotWeight);

            // Publish what we see, for crewmates spectating us.
            if (!watching && builder)
            {
                var me = builder.GetComponent<Captain>();
                if (me)
                {
                    me.ViewOffset = pos - target.position;
                    me.ViewYaw = rot.eulerAngles.y;
                    me.ViewPitch = rot.eulerAngles.x;
                    me.ViewFov = cam.fieldOfView;
                    me.HasView = true;
                }
            }
        }
    }
}
