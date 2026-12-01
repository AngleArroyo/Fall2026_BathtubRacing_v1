using GONet;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(BoostFuel))]
public class PlayerKartController : MonoBehaviour
{
    [Header("Kart Stats")]
    public float acceleration = 30f;
    public float handling = 90f;
    public float speed = 20f;

    public enum WeightClass { Light, Medium, Heavy }
    public WeightClass weightClass = WeightClass.Medium;

    [Header("Driving State")]
    public bool canDrive = false;

    private float weightFactor;
    private float slopeFactor;
    private float handlingFactor;

    [Header("Drift & Boost")]
    public float driftMultiplier = 1.5f;
    public float boostMultiplier = 1.5f;
    public float boostDuration = 8f;

    [Header("Boost Fuel")]
    [SerializeField] private BoostFuel boostFuel;

    [Header("Legacy Boost Display")]
    public float maxBoost = 100f;
    public float currentBoost = 0f;

    public float BoostNormalized =>
        boostFuel != null
            ? boostFuel.FuelPercent
            : (maxBoost > 0f
                ? Mathf.Clamp01(currentBoost / maxBoost)
                : 0f);

    public void AddBoost(float amount)
    {
        if (amount <= 0f)
            return;

        currentBoost = Mathf.Clamp(
            currentBoost + amount,
            0f,
            maxBoost
        );
    }

    [Header("Camera Settings")]
    public Transform playerCamera;
    public float tiltAmount = 5f;
    public float tiltSpeed = 5f;
    public float bobAmount = 0.05f;
    public float bobSpeed = 4f;
    private bool firstPerson = false;

    [Header("Camera View Switching (Left/Right Alt)")]
    //[Tooltip("Use the camera's original prefab position as first person when enabled.")]
    //public bool startInFirstPerson = true;

    [Tooltip("Position relative to the camera's parent. Adjust to frame the whole kart.")]
    public Vector3 thirdPersonLocalPosition =
        new Vector3(0f, 2.4f, -6.2f);

    [Tooltip("How far the third-person camera looks downward, in degrees.")]
    public float thirdPersonPitch = 10f;

    public float cameraPositionSpeed = 10f;

    [Header("Camera Shake")]
    public float collisionShakeIntensity = 0.05f;
    public float collisionShakeDuration = 0.25f;

    [Header("Engine & Drift Audio")]
    public AudioSource idleEngineAudio;
    public AudioSource engineAudio;
    public float engineMinPitch = 0.8f;
    public float engineMaxPitch = 2.0f;
    public float engineBoostPitch = 0.3f;

    [Header("Collision Effects")]
    public AudioSource collisionSound;
    public ParticleSystem collisionParticles;
    public float collisionSlowdownFactor = 0.6f;
    public float bounceForceMultiplier = 0.8f;

    // These settings can be tuned on the kart in the Inspector without editing the movement code.
    // Retention controls how much sideways speed survives an impact; max rebound limits outward speed.
    // Player recovery is intentionally gentler than AI recovery. The automatic turn is limited separately
    // from normal handling, so changing it no longer makes ordinary steering slower.
    [Header("SPSU Wall Assist")]
    public bool wallAssistEnabled = true;
    [Range(0f, 1f)] public float wallImpactRetention = 0.85f;
    public float wallMaxRebound = 0.25f;
    [Range(0f, 45f)] public float wallRecoveryTurnRate = 25f;
    [Range(0f, 0.5f)] public float wallOutwardBias = 0.02f;
    [Tooltip("Time spent against the wall before the gentle assist reaches full strength.")]
    [Range(0.1f, 0.8f)] public float wallAssistRampSeconds = 0.35f;
    [Tooltip("Small amount of forward drive redirected along the wall when almost head-on.")]
    [Range(0f, 0.3f)] public float wallHeadOnDriveFraction = 0.15f;
    [Tooltip("Blend back into ordinary velocity alignment instead of snapping to the kart heading.")]
    [Range(0.1f, 0.8f)] public float wallExitBlendSeconds = 0.35f;
    readonly SPSUWallContactAssist wallAssist = new SPSUWallContactAssist();
    private float wallContactSeconds;
    private float lastWallMovementTime = -100f;
    private Vector3 recoveryTangent;

    [Header("Boost Effects")]
    public ParticleSystem boostParticles;
    public KartFireTrail boostFireTrail;

    private ParticleSystem[] fireTrailParticles;

    [Header("Stabilization Settings")]
    public float groundForce = 50f;

    [System.NonSerialized] public Rigidbody rb;

    private GONetParticipant gonetParticipant;
    private Collider col;

    private float moveInput;
    private float turnInput;

    private Vector3 camDefaultLocalPos;
    private bool isFirstPerson = false;
    private Vector3 cameraShakeOffset;

    private bool isBoosting = false;
    private bool isShaking = false;

    private float retainedSpeed = 0f;
    private float retainedSpeedDirection = 1f;
    private float reverseEngageSpeed = 0.5f;

    private RawImage HelmetOverlay;

    private float bounceTimer;

    private Coroutine boostCoroutine;

    private bool IsLocallyControlled =>
        gonetParticipant == null ||
        gonetParticipant.IsLocallyControlled;

    public bool IsLocalPlayer => IsLocallyControlled;

    public bool IsBoosting => isBoosting;

    // ==================================
    // INITIALIZATION
    // ==================================

    void Awake()
    {

        gonetParticipant = GetComponent<GONetParticipant>();
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();

        // Always use this player's own fuel.
        boostFuel = GetComponent<BoostFuel>();

        // Find this kart's fire effect,
        // including inactive child objects.
        if (boostFireTrail == null)
        {
            boostFireTrail =
                GetComponentInChildren<KartFireTrail>(true);
        }

        if (boostFuel == null)
        {
            Debug.LogWarning(
                "PlayerKartController: BoostFuel missing!",
                this
            );
        }

        // ==================================
        // INITIALIZE BOOST PARTICLES
        // ==================================

        if (boostFireTrail != null)
        {
            fireTrailParticles =
                boostFireTrail.GetComponentsInChildren
                    <ParticleSystem>(true);

            foreach (ParticleSystem particle in fireTrailParticles)
            {
                var main = particle.main;

                main.playOnAwake = false;

                particle.Stop(
                    false,
                    ParticleSystemStopBehavior.StopEmittingAndClear
                );
            }
        }

        if (boostParticles != null)
        {
            var main = boostParticles.main;
            main.playOnAwake = false;
        }

        // IMPORTANT:
        // Completely disable fire when the game starts.
        StopBoostEffects();

        // ==================================
        // RIGIDBODY SETTINGS
        // ==================================

        rb.centerOfMass = new Vector3(0, -0.6f, 0);

        rb.constraints =
            RigidbodyConstraints.FreezeRotationX |
            RigidbodyConstraints.FreezeRotationZ;

        rb.interpolation = RigidbodyInterpolation.Interpolate;

        rb.collisionDetectionMode =
            CollisionDetectionMode.Continuous;

        // ==================================
        // KART WEIGHT SETTINGS
        // ==================================

        switch (weightClass)
        {
            case WeightClass.Light:
                rb.mass = 0.8f;
                weightFactor = 0.8f;
                slopeFactor = 0.8f;
                handlingFactor = 0.8f;
                break;

            case WeightClass.Medium:
                rb.mass = 1.5f;
                weightFactor = 1f;
                slopeFactor = 1f;
                handlingFactor = 1f;
                break;

            case WeightClass.Heavy:
                rb.mass = 2.5f;
                weightFactor = 1.3f;
                slopeFactor = 1.2f;
                handlingFactor = 1.3f;
                break;
        }

        // ==================================
        // INITIALIZE CAMERA
        // ==================================

        // Set the starting camera perspective.


        if (playerCamera != null)
        {
            // Save original first-person position.
            camDefaultLocalPos = playerCamera.localPosition;

            playerCamera.localRotation = Quaternion.identity;

            // Start in third person if selected.
            if (!isFirstPerson)
            {
                playerCamera.localPosition =
                    thirdPersonLocalPosition;

                playerCamera.localRotation =
                    Quaternion.Euler(thirdPersonPitch, 0f, 0f);
            }
        }
    }

    // Only the locally controlled kart
    // should receive player input.
    //private bool IsLocallyControlled =>
    //    gonetParticipant == null ||
    //    gonetParticipant.IsLocallyControlled;
    //public bool IsLocalPlayer => IsLocallyControlled;

    void Start()
    {
        // Additional safety check to prevent
        // fire effects from playing at startup.
        StopBoostEffects();
    }

    // ==================================
    // UPDATE
    // ==================================
    void Update()
    {
        if (!IsLocallyControlled)
        {
            if (isBoosting)
                EndBoost();

            return;
        }

        if (HelmetOverlay == null)
            findHelmet();

        if (!IsLocallyControlled)
            return;

        // ALT KEY CAMERA SWITCHING
        if (Keyboard.current != null &&
            (Keyboard.current.leftAltKey.wasPressedThisFrame ||
             Keyboard.current.rightAltKey.wasPressedThisFrame))
        {
            isFirstPerson = !isFirstPerson;

              if (HelmetOverlay != null)
                HelmetOverlay.enabled = isFirstPerson;

            Debug.Log(
                "Camera switched to: " +
                (isFirstPerson
                    ? "First Person"
                    : "Third Person")
            );
        }       

        ApplyInput();
        UpdateEngineSound();

        // Update the boost display.
        if (boostFuel != null)
        {
            maxBoost = boostFuel.MaxFuel;
            currentBoost = boostFuel.CurrentFuel;
        }

        // Stop boost when fuel runs out
        // or the player cannot drive.
        if (isBoosting &&
            (boostFuel == null ||
             !boostFuel.HasFuel ||
             !canDrive))
        {
            EndBoost();
        }

        // Safety check:
        // Fire should never remain active
        // when the player is not boosting.
        if (!isBoosting &&
            boostFireTrail != null &&
            boostFireTrail.gameObject.activeSelf)
        {
            StopBoostEffects();
        }
    }

    void FixedUpdate()
    {
        if (!IsLocallyControlled || rb.isKinematic)
        {
            wallAssist.Clear();
            wallContactSeconds = 0f;
            lastWallMovementTime = -100f;
            recoveryTangent = Vector3.zero;
            return;
        }

        if (rb.collisionDetectionMode != CollisionDetectionMode.ContinuousDynamic)
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        UpdatePosition();
        StabilizeKart();
    }

    void LateUpdate()
    {
        if (!IsLocallyControlled)
            return;

        HandleCamera();
    }

    // ==================================
    // PLAYER INPUT
    // ==================================

    void ApplyInput()
    {
        moveInput = InputManager.PlayerMoveInput.y;
        turnInput = InputManager.PlayerMoveInput.x;

        // Drifting
        if (InputManager.DriftAction.IsPressed())
            turnInput *= driftMultiplier;

        // Boosting
        if (InputManager.BoostAction.WasPressedThisFrame() &&
            canDrive &&
            !isBoosting &&
            boostFuel != null &&
            boostFuel.CanBoost())
        {
           boostCoroutine = StartCoroutine(BoostCoroutine());
        }
    }

    // ==================================
    // BOOST SYSTEM
    // ==================================

    IEnumerator BoostCoroutine()
    {
        if (boostFuel == null ||
            !boostFuel.CanBoost() ||
            !canDrive)
        {
            yield break;
        }

        isBoosting = true;

        // Activate the fire effect.
        StartBoostEffects();

        Debug.Log(
            gameObject.name +
            " started boosting! Fuel: " +
            boostFuel.CurrentFuel,
            this
        );

        float timeBoosting = 0f;

        while (timeBoosting < boostDuration &&
               canDrive &&
               IsLocallyControlled &&
               boostFuel != null &&
               boostFuel.HasFuel)
        {
            float elapsed = Time.deltaTime;

            if (elapsed > 0f)
            {
                boostFuel.SpendFuelWhileBoosting(
                    elapsed
                );

                timeBoosting += elapsed;
            }

            // Stop immediately when fuel runs out.
            if (!boostFuel.HasFuel)
                break;

            yield return null;
        }

        StopBoostEffects();

        boostCoroutine = null;

        Debug.Log(
            gameObject.name + " stopped boosting!",
            this
        );
    }

    // ==================================
    // START BOOST FIRE EFFECT
    // ==================================

    private void StartBoostEffects()
    {
        if (boostFireTrail != null)
        {
            // Activate the entire fire effect.
            boostFireTrail.boosting = true;

            boostFireTrail.gameObject.SetActive(true);

            boostFireTrail.boosting = true;

            // Find particles if necessary.
            if (fireTrailParticles == null)
            {
                fireTrailParticles =
                    boostFireTrail.GetComponentsInChildren
                        <ParticleSystem>(true);
            }

            // Play all fire particles.
            foreach (ParticleSystem particle in fireTrailParticles)
            {
                if (particle == null)
                    continue;

                particle.Clear(false);
                particle.Play(false);
            }
        }

        // Play optional additional boost particles.
        if (boostParticles != null)
        {
            boostParticles.Play(true);
        }
    }

    // ==================================
    // END BOOST
    // ==================================

    public void EndBoost()
    {
        if (boostCoroutine != null)
        {
            StopCoroutine(boostCoroutine);

            boostCoroutine = null;
        }

        StopBoostEffects();
    }

    // ==================================
    // STOP BOOST FIRE EFFECT
    // ==================================

    private void StopBoostEffects()
    {
        isBoosting = false;

        if (boostFireTrail != null)
        {
            boostFireTrail.boosting = false;

            if (fireTrailParticles == null)
            {
                fireTrailParticles =
                    boostFireTrail.GetComponentsInChildren
                        <ParticleSystem>(true);
            }

            // Stop and remove every fire particle.
            foreach (ParticleSystem particle in fireTrailParticles)
            {
                if (particle == null)
                    continue;

                particle.Stop(
                    false,
                    ParticleSystemStopBehavior.StopEmittingAndClear
                );

                particle.Clear(false);
            }

            // Completely disable the fire object.
            boostFireTrail.gameObject.SetActive(false);
        }

        if (boostParticles != null)
        {
            boostParticles.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear
            );

            boostParticles.Clear(true);
        }
    }

    void OnDisable()
    {
        EndBoost();
    }

    // ==================================
    // ENGINE AUDIO
    // ==================================

    void UpdateEngineSound()
    {
        if (engineAudio == null || idleEngineAudio == null)
            return;

        float speedVal = rb.velocity.magnitude;
        bool isMoving = speedVal > 0.5f;

        float speedPercent = speedVal / Mathf.Max(speed * weightFactor, 0.01f);

        engineAudio.pitch = Mathf.Lerp(
            engineMinPitch,
            engineMaxPitch,
            speedPercent
        );

        engineAudio.volume = Mathf.Lerp(
            0.2f,
            0.5f,
            speedPercent
        );

        if (isBoosting)
            engineAudio.pitch += engineBoostPitch;

        if (isMoving)
        {
            engineAudio.volume = Mathf.MoveTowards(
                engineAudio.volume,
                1f,
                Time.deltaTime * 3f
            );

            idleEngineAudio.volume = Mathf.MoveTowards(
                idleEngineAudio.volume,
                0f,
                Time.deltaTime * 3f
            );
        }
        else
        {
            idleEngineAudio.volume = Mathf.MoveTowards(
                idleEngineAudio.volume,
                0.8f,
                Time.deltaTime * 3f
            );

            engineAudio.volume = Mathf.MoveTowards(
                engineAudio.volume,
                0f,
                Time.deltaTime * 3f
            );
        }
    }

    // ==================================
    // KART MOVEMENT
    // ==================================

    void UpdatePosition()
    {
        if (!canDrive)
        {
            wallAssist.Clear();
            wallContactSeconds = 0f;
            lastWallMovementTime = -100f;
            recoveryTangent = Vector3.zero;
            rb.velocity = Vector3.zero;
            return;
        }

        float currentAcceleration =
            acceleration *
            (1f / weightFactor);

        if (isBoosting)
            currentAcceleration *= boostMultiplier;

        float halfHeight =
            col != null
            ? col.bounds.extents.y
            : 1f;

        Vector3 rayStart =
            col != null
            ? col.bounds.center + Vector3.up * 0.1f
            : transform.position + Vector3.up * 0.1f;

        float rayLength =
            halfHeight + 0.5f;

        // The downward ray supplies a surface normal for slope-aware driving. If no surface is found, the air movement branch is used.
        bool grounded =
            Physics.Raycast(
                rayStart,
                Vector3.down,
                out RaycastHit hit,
                rayLength
            );

        // During bumper contact, bypass the normal coasting/velocity realignment.
        // This keeps PhysX tangential motion instead of forcing velocity into the wall.
        Vector3 travel = transform.forward * (moveInput < -0.1f ? -1f : 1f);
        if (wallAssistEnabled && wallAssist.TryNormal(travel, out Vector3 wallNormal))
        {
            UpdateWallMovement(currentAcceleration, grounded ? hit.normal : Vector3.up, wallNormal);
            return;
        }

        wallContactSeconds = 0f;
        recoveryTangent = Vector3.zero;
        // Preserve the slide briefly after contact ends. The old arcade movement normally aligns
        // velocity to the facing direction instantly, which can otherwise feel like a second jolt.
        float exitProgress = wallAssistEnabled ? Mathf.Clamp01((Time.fixedTime - lastWallMovementTime) /
            Mathf.Max(0.1f, wallExitBlendSeconds)) : 1f;
        bool blendingWallExit = exitProgress < 1f;

        // On the ground, tilt toward the surface and project forward motion onto the slope instead of accelerating directly through it.
        if (grounded)
        {
            Quaternion slopeRotation =
                Quaternion.FromToRotation(
                    transform.up,
                    hit.normal
                ) *
                transform.rotation;

            rb.MoveRotation(
                Quaternion.Slerp(
                    rb.rotation,
                    slopeRotation,
                    Time.fixedDeltaTime * 10f
                )
            );

            Vector3 slopeForward =
                Vector3.ProjectOnPlane(
                    transform.forward,
                    hit.normal
                ).normalized;


            // --------------------------
            //     FORWARD MOVEMENT
            // --------------------------

            // Forward throttle adds acceleration and records the current speed for the original coasting behavior.
            if (moveInput > 0.1f)
            {
                rb.AddForce(
                    slopeForward *
                    currentAcceleration *
                    slopeFactor,
                    ForceMode.Acceleration
                );

                retainedSpeed =
                    rb.velocity.magnitude;

                retainedSpeedDirection = 1f;
            }


            // --------------------------
            //     BRAKING / REVERSE
            // --------------------------

            // A reverse input first brakes if the kart is still moving forward. Once slow enough, it applies reverse acceleration.
            else if (moveInput < -0.1f)
            {
                if (Vector3.Dot(
                    rb.velocity,
                    transform.forward
                ) > reverseEngageSpeed)
                {
                    rb.velocity =
                        Vector3.MoveTowards(
                            rb.velocity,
                            Vector3.zero,
                            currentAcceleration *
                            Time.fixedDeltaTime
                        );

                    retainedSpeed =
                        rb.velocity.magnitude;

                    return;
                }

                rb.AddForce(
                    slopeForward *
                    moveInput *
                    currentAcceleration *
                    slopeFactor,
                    ForceMode.Acceleration
                );

                retainedSpeed =
                    rb.velocity.magnitude;

                retainedSpeedDirection = -1f;
            }

            else
            {
                // COASTING

                if (!blendingWallExit && rb.velocity.magnitude <
                    retainedSpeed)
                {
                    Vector3 dir =
                        retainedSpeedDirection < 0
                        ? -transform.forward
                        : transform.forward;

                    rb.velocity =
                        dir * retainedSpeed;
                }
            }
        }

        else
        {
            // ------------------
            // MID-AIR FORWARD
            // ------------------

            if (moveInput > 0.1f)
            {
                rb.AddForce(
                    transform.forward *
                    currentAcceleration,
                    ForceMode.Acceleration
                );

                retainedSpeed =
                    rb.velocity.magnitude;

                retainedSpeedDirection = 1f;
            }


            // ------------------
            // MID-AIR REVERSE
            // ------------------

            else if (moveInput < -0.1f)
            {
                if (Vector3.Dot(
                    rb.velocity,
                    transform.forward
                ) > reverseEngageSpeed)
                {
                    rb.velocity =
                        Vector3.MoveTowards(
                            rb.velocity,
                            Vector3.zero,
                            currentAcceleration *
                            Time.fixedDeltaTime
                        );

                    retainedSpeed =
                        rb.velocity.magnitude;

                    return;
                }

                rb.AddForce(
                    transform.forward *
                    moveInput *
                    currentAcceleration,
                    ForceMode.Acceleration
                );

                retainedSpeed =
                    rb.velocity.magnitude;

                retainedSpeedDirection = -1f;
            }

            else
            {
                if (!blendingWallExit && rb.velocity.magnitude <
                    retainedSpeed)
                {
                    Vector3 dir =
                        retainedSpeedDirection < 0
                        ? -transform.forward
                        : transform.forward;

                    rb.velocity =
                        dir * retainedSpeed;
                }
            }
        }


        // Clamp max speed

        // Cap the original driving speed according to the kart weight and whether boost is active.
        float currentMaxSpeed =
            speed *
            weightFactor *
            (isBoosting ? boostMultiplier : 1f);

        if (rb.velocity.magnitude >
            currentMaxSpeed)
        {
            rb.velocity =
                rb.velocity.normalized *
                currentMaxSpeed;
        }


        // Keep the team speed cap from allowing coasting to restore an over-limit speed.
        retainedSpeed = Mathf.Min(retainedSpeed, currentMaxSpeed);

        // Turning

        float adjustedHandling =
            handling *
            handlingFactor;

        // Convert the current steering input into a rotation for this physics step.
        float turnAngle =
            turnInput *
            adjustedHandling *
            Time.fixedDeltaTime;

        rb.MoveRotation(
            rb.rotation *
            Quaternion.Euler(
                0,
                turnAngle,
                0
            )
        );


        // Keep velocity aligned with direction

        // The normal driving path aligns velocity to the kart heading for an arcade feel. This is deliberately bypassed during wall contact
        // because otherwise it would repeatedly point the velocity back into the barrier.
        if (rb.velocity.magnitude > 0.1f)
        {
            Vector3 dir =
                retainedSpeedDirection < 0
                ? -transform.forward
                : transform.forward;

            if (blendingWallExit)
            {
                Vector3 velocity = rb.velocity;
                Vector3 horizontal = Vector3.ProjectOnPlane(velocity, Vector3.up);
                Vector3 heading = Vector3.ProjectOnPlane(dir, Vector3.up);
                if (horizontal.sqrMagnitude > .0001f && heading.sqrMagnitude > .0001f)
                {
                    // Increase alignment gradually while keeping the actual horizontal speed.
                    float blend = Mathf.SmoothStep(0f, 1f, exitProgress);
                    float angle = Vector3.SignedAngle(horizontal, heading, Vector3.up);
                    horizontal = Quaternion.AngleAxis(angle * blend, Vector3.up) * horizontal;
                    rb.velocity = horizontal + Vector3.up * velocity.y;
                }
            }
            else
            {
                rb.velocity = dir * rb.velocity.magnitude;
            }
        }
        if (blendingWallExit) retainedSpeed = rb.velocity.magnitude;
    }

    void UpdateWallMovement(float currentAcceleration, Vector3 groundNormal, Vector3 wallNormal)
    {
        float dt = Time.fixedDeltaTime;
        wallContactSeconds += dt;
        lastWallMovementTime = Time.fixedTime;
        float ramp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((wallContactSeconds - dt) /
            Mathf.Max(0.1f, wallAssistRampSeconds)));
        bool reverse = moveInput < -0.1f;
        bool forwardThrottle = moveInput > 0.1f;
        bool braking = reverse && Vector3.Dot(rb.velocity, transform.forward) > reverseEngageSpeed;
        bool throttle = Mathf.Abs(moveInput) > 0.1f && !braking;
        float steer = turnInput * handling * handlingFactor * dt;
        Vector3 heading = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 manualHeading = Quaternion.AngleAxis(steer, Vector3.up) * heading;
        float currentInward = Vector3.Dot(heading, wallNormal);
        float requestedInward = Vector3.Dot(manualHeading, wallNormal);
        bool steeringAway = Mathf.Abs(turnInput) > 0.01f && requestedInward > currentInward + 0.0001f;

        // If the player holds steering into the wall, gradually soften that input. Steering out
        // remains at the kart's normal rate. Reverse and braking never trigger automatic yaw.
        if (forwardThrottle && requestedInward < 0f && requestedInward < currentInward && !steeringAway)
        {
            steer *= Mathf.Lerp(1f, 0.10f, ramp);
            manualHeading = Quaternion.AngleAxis(steer, Vector3.up) * heading;
        }

        Vector3 facing = manualHeading;
        float intoWall = Mathf.Clamp01(-Vector3.Dot(facing, wallNormal));
        if (forwardThrottle && intoWall > 0.001f && !steeringAway)
        {
            // A near head-on crash has two possible recovery directions. Prefer the side already
            // chosen by the player or by existing motion, and keep it stable near a straight-on hit.
            Vector3 tangent = Vector3.Cross(Vector3.up, wallNormal).normalized;
            if (Mathf.Abs(Vector3.Dot(facing, tangent)) > 0.15f)
                recoveryTangent = Vector3.Dot(facing, tangent) >= 0f ? tangent : -tangent;
            else if (recoveryTangent.sqrMagnitude > .01f)
                recoveryTangent = Vector3.Dot(recoveryTangent, tangent) >= 0f ? tangent : -tangent;
            else
            {
                Vector3 preference = Vector3.ProjectOnPlane(rb.velocity, Vector3.up);
                if (Mathf.Abs(Vector3.Dot(preference, tangent)) < 0.15f) preference = manualHeading;
                recoveryTangent = Vector3.Dot(preference, tangent) >= 0f ? tangent : -tangent;
            }

            // Apply only a small independent amount of automatic rotation per physics step.
            // Do not use the normal handling rate as a minimum; it was the source of the strong snap.
            Vector3 safeHeading = (recoveryTangent + wallNormal * Mathf.Clamp(wallOutwardBias, 0f, 0.08f)).normalized;
            float angle = Vector3.SignedAngle(facing, safeHeading, Vector3.up);
            float autoTurn = Mathf.Clamp(wallRecoveryTurnRate, 0f, 45f) * ramp * intoWall * dt;
            facing = Quaternion.AngleAxis(Mathf.Clamp(angle, -autoTurn, autoTurn), Vector3.up) * facing;
        }

        Vector3 look = Vector3.ProjectOnPlane(facing, groundNormal);
        if (look.sqrMagnitude > .001f)
            rb.MoveRotation(Quaternion.LookRotation(look.normalized, groundNormal));

        wallAssist.RemoveInwardVelocity(rb);
        if (braking)
        {
            // Braking is still controlled by the player and does not activate recovery force.
            Vector3 v = rb.velocity;
            Vector3 flat = Vector3.MoveTowards(new Vector3(v.x, 0f, v.z), Vector3.zero, currentAcceleration * dt);
            rb.velocity = flat + Vector3.up * v.y;
        }
        else if (throttle)
        {
            Vector3 force = Vector3.ProjectOnPlane(facing * (reverse ? -1f : 1f), groundNormal).normalized;
            Vector3 slopeWallNormal = Vector3.ProjectOnPlane(wallNormal, groundNormal).normalized;
            if (slopeWallNormal.sqrMagnitude > .001f)
            {
                float into = Vector3.Dot(force, slopeWallNormal);
                if (into < 0f) force -= slopeWallNormal * into;
            }

            // Do not normalize after removing the inward force: a shallow scrape retains most
            // drive, while a head-on hit loses it. A small delayed tangent force helps only if
            // the player is still accelerating into the wall and almost no useful drive remains.
            if (forwardThrottle && !steeringAway && intoWall > .001f && recoveryTangent.sqrMagnitude > .01f)
            {
                float rescue = Mathf.Clamp(wallHeadOnDriveFraction, 0f, .3f) * ramp;
                Vector3 along = Vector3.ProjectOnPlane(recoveryTangent, groundNormal);
                if (slopeWallNormal.sqrMagnitude > .001f)
                    along = Vector3.ProjectOnPlane(along, slopeWallNormal);
                if (along.sqrMagnitude > .001f && force.magnitude < rescue)
                    force += along.normalized * (rescue - force.magnitude);
            }
            force = Vector3.ClampMagnitude(force, 1f);
            rb.AddForce(force * currentAcceleration * slopeFactor * (reverse ? Mathf.Abs(moveInput) : 1f), ForceMode.Acceleration);
            retainedSpeedDirection = reverse ? -1f : 1f;
        }

        // Keep the real speed after the collision instead of restoring the speed from before impact.
        float max = speed * weightFactor * (isBoosting ? boostMultiplier : 1f);
        Vector3 velocity = rb.velocity;
        Vector3 horizontal = Vector3.ClampMagnitude(new Vector3(velocity.x, 0f, velocity.z), max);
        rb.velocity = horizontal + Vector3.up * velocity.y;
        retainedSpeed = rb.velocity.magnitude;
    }

    void OnCollisionStay(Collision collision)
    {
        if (wallAssistEnabled && canDrive && IsLocallyControlled && rb && !rb.isKinematic)
            wallAssist.Observe(collision, rb, false, wallImpactRetention, wallMaxRebound);
    }

    // ==================================
    // FIRST / THIRD PERSON CAMERA
    // ==================================

    void HandleCamera()
    {
        if (playerCamera == null)
            return;

        // Apply steering and drift tilt.
        float driftTilt =
            InputManager.DriftAction.IsPressed()
                ? 1.5f
                : 1f;

        float sideTilt =
            -turnInput * tiltAmount * driftTilt;

        // First person looks straight ahead.
        // Third person looks slightly downward.
        float pitch = isFirstPerson
            ? 0f
            : thirdPersonPitch;

        Quaternion targetRotation =
            Quaternion.Euler(
                pitch,
                0f,
                sideTilt
            );

        // Smooth camera rotation.
        playerCamera.localRotation =
            Quaternion.Slerp(
                playerCamera.localRotation,
                targetRotation,
                Mathf.Clamp01(
                    Time.deltaTime * tiltSpeed
                )
            );

        // Camera bobbing.
        float speedVal = rb.velocity.magnitude;

        float bobOffset =
            Mathf.Sin(Time.time * bobSpeed) *
            bobAmount *
            Mathf.Clamp01(
                speedVal / Mathf.Max(speed, 0.01f)
            );

        // Select camera position.
        Vector3 viewPosition = isFirstPerson
            ? camDefaultLocalPos
            : thirdPersonLocalPosition;

        Vector3 targetPosition =
            viewPosition +
            new Vector3(0f, bobOffset, 0f) +
            cameraShakeOffset;

        // Smooth transition between camera views.
        playerCamera.localPosition =
            Vector3.Lerp(
                playerCamera.localPosition,
                targetPosition,
                Mathf.Clamp01(
                    Time.deltaTime * cameraPositionSpeed
                )
            );
    }

    // ==================================
    // KART STABILIZATION
    // ==================================

    void StabilizeKart()
    {
        float halfHeight = col != null
            ? col.bounds.extents.y
            : 1f;

        Vector3 rayStart = col != null
            ? col.bounds.center
            : transform.position;

        float rayLength = halfHeight + 0.2f;

        if (!Physics.Raycast(
            rayStart,
            Vector3.down,
            rayLength))
        {
            rb.AddForce(
                Vector3.down * groundForce,
                ForceMode.Acceleration
            );
        }
    }

    // ==================================
    // COLLISION HANDLING
    // ==================================

    void OnCollisionEnter(
        Collision collision
    )
    {
        if (!IsLocallyControlled || rb == null || rb.isKinematic)
            return;

        if (collision.collider.CompareTag("Road") ||
            collision.collider.CompareTag("Terrain"))
        {
            return;
        }

        // Only a recognized bumper with a useful side contact is handled by the assist. Other obstacles retain the existing response.
        bool assisted = wallAssistEnabled && canDrive && !rb.isKinematic &&
            wallAssist.Observe(collision, rb, true, wallImpactRetention, wallMaxRebound);
        if (assisted) retainedSpeed = rb.velocity.magnitude;

        float impactForce =
            collision.relativeVelocity.magnitude;

        if (impactForce > 2f)
        {
            if (collisionSound != null)
                collisionSound.Play();

            if (collisionParticles != null)
                collisionParticles.Play();

            if (!assisted)
                rb.velocity *= collisionSlowdownFactor;

            if (!isShaking &&
                playerCamera != null)
            {
                StartCoroutine(
                    CameraShake()
                );
            }
        }
    }

    // ==================================
    // CAMERA SHAKE
    // ==================================

    IEnumerator CameraShake()
    {
        isShaking = true;

        float time = 0f;

        while (time < collisionShakeDuration)
        {
            cameraShakeOffset = new Vector3(
                Random.Range(
                    -collisionShakeIntensity,
                    collisionShakeIntensity
                ),
                Random.Range(
                    -collisionShakeIntensity,
                    collisionShakeIntensity
                ),
                0f
            );

            time += Time.deltaTime;
            yield return null;
        }

        cameraShakeOffset = Vector3.zero;
        isShaking = false;
    }

    private void findHelmet()
    {
        if (HelmetOverlay != null)
            return;

        GameObject helmet = GameObject.FindGameObjectWithTag("HelmetOverlay");

        HelmetOverlay = helmet.GetComponent<RawImage>();
    }
} 