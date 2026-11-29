
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(BoostFuel))]

public class AIBoostController : MonoBehaviour
{
    [Header("AI Boost References")]
    public BoostFuel Fuel;
    public Rigidbody KartRigidbody;
    public KartFireTrail BoostFireTrail;

    [Header("Boost Settings")]
    public bool AllowBoosting = true;

    public float BoostMultiplier = 1.5f;
    public float BoostAcceleration = 18f;
    public float MaxBoostSpeed = 35f;

    [Header("Random Boost Timing")]
    public float MinFirstBoostDelay = 1f;
    public float MaxFirstBoostDelay = 3f;

    public float MinTimeBetweenBoosts = 4f;
    public float MaxTimeBetweenBoosts = 8f;

    [Header("Boost Duration")]
    public float MinBoostDuration = 2f;
    public float MaxBoostDuration = 6f;

    [Header("Movement")]
    public bool ApplyExtraForce = true;

    public bool IsBoosting { get; private set; }

    public float SpeedMultiplier =>
        IsBoosting ? BoostMultiplier : 1f;

    private float nextBoostTime;
    private float boostTimeRemaining;
    private bool boostScheduled;

    // ==================================
    // INITIALIZATION
    // ==================================

    void Awake()
    {
        // IMPORTANT:
        // Every AI uses ONLY its own BoostFuel.
        // Never use another kart's fuel component.
        Fuel = GetComponent<BoostFuel>();

        KartRigidbody = GetComponent<Rigidbody>();

        // Find this AI's own fire effect.
        BoostFireTrail =
            GetComponentInChildren<KartFireTrail>(true);

        if (Fuel == null)
        {
            Debug.LogError(
                gameObject.name +
                " is missing its own BoostFuel!"
            );

            enabled = false;
            return;
        }

        SetBoostEffects(false);
    }

    // ==================================
    // AI BOOST DECISION
    // ==================================

    void Update()
    {
        if (!AllowBoosting || Fuel == null)
        {
            if (IsBoosting)
                StopBoost();

            return;
        }

        // This AI cannot boost without fuel.
        if (!Fuel.HasFuel)
        {
            if (IsBoosting)
                StopBoost();

            boostScheduled = false;
            return;
        }

        // Currently boosting.
        if (IsBoosting)
        {
            boostTimeRemaining -= Time.deltaTime;

            Fuel.SpendFuelWhileBoosting(
                Time.deltaTime
            );

            if (!Fuel.HasFuel ||
                boostTimeRemaining <= 0f)
            {
                StopBoost();
            }

            return;
        }

        // AI collected fuel and can now
        // schedule its own random boost.
        if (!boostScheduled)
        {
            ScheduleBoost(
                MinFirstBoostDelay,
                MaxFirstBoostDelay
            );
        }

        if (Time.time >= nextBoostTime)
        {
            StartBoost();
        }
    }

    // ==================================
    // BOOST MOVEMENT
    // ==================================

    void FixedUpdate()
    {
        if (!IsBoosting ||
            !ApplyExtraForce ||
            KartRigidbody == null ||
            KartRigidbody.isKinematic)
        {
            return;
        }

        Vector3 horizontalVelocity =
            Vector3.ProjectOnPlane(
                KartRigidbody.velocity,
                Vector3.up
            );

        if (horizontalVelocity.magnitude >=
            MaxBoostSpeed)
        {
            return;
        }

        Vector3 forward =
            Vector3.ProjectOnPlane(
                transform.forward,
                Vector3.up
            ).normalized;

        KartRigidbody.AddForce(
            forward * BoostAcceleration,
            ForceMode.Acceleration
        );
    }

    // ==================================
    // RANDOM BOOST TIMER
    // ==================================

    void ScheduleBoost(float minDelay, float maxDelay)
    {
        float delay = Random.Range(
            Mathf.Max(0f, minDelay),
            Mathf.Max(minDelay, maxDelay)
        );

        nextBoostTime = Time.time + delay;
        boostScheduled = true;
    }

    // ==================================
    // START BOOST
    // ==================================

    void StartBoost()
    {
        // Only this AI's fuel is checked.
        if (Fuel == null || !Fuel.HasFuel)
            return;

        IsBoosting = true;
        boostScheduled = false;

        boostTimeRemaining = Random.Range(
            Mathf.Max(0.1f, MinBoostDuration),
            Mathf.Max(MinBoostDuration, MaxBoostDuration)
        );

        SetBoostEffects(true);

        Debug.Log(
            gameObject.name +
            " started boosting! Fuel: " +
            Fuel.CurrentFuel
        );
    }

    // ==================================
    // STOP BOOST
    // ==================================

    void StopBoost()
    {
        IsBoosting = false;

        SetBoostEffects(false);

        // Schedule another boost only
        // if THIS AI still has fuel.
        if (Fuel != null &&
            Fuel.HasFuel &&
            AllowBoosting)
        {
            ScheduleBoost(
                MinTimeBetweenBoosts,
                MaxTimeBetweenBoosts
            );
        }
        else
        {
            boostScheduled = false;
        }
    }

    // ==================================
    // FIRE EFFECTS
    // ==================================

    void SetBoostEffects(bool active)
    {
        if (BoostFireTrail == null)
            return;

        if (active)
        {
            BoostFireTrail.gameObject.SetActive(true);
            BoostFireTrail.boosting = true;
        }
        else
        {
            BoostFireTrail.boosting = false;
        }

        ParticleSystem[] particles =
            BoostFireTrail.GetComponentsInChildren<
                ParticleSystem>(true);

        foreach (ParticleSystem particle in particles)
        {
            if (active)
            {
                particle.Play(true);
            }
            else
            {
                particle.Stop(
                    true,
                    ParticleSystemStopBehavior.StopEmittingAndClear
                );
            }
        }

        if (!active)
        {
            BoostFireTrail.gameObject.SetActive(false);
        }
    }

    // ==================================
    // DISABLE
    // ==================================

    void OnDisable()
    {
        IsBoosting = false;
        boostScheduled = false;

        SetBoostEffects(false);
    }
}
