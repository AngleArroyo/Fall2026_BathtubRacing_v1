using UnityEngine;

[DisallowMultipleComponent]
public class KartFireTrail : MonoBehaviour
{
    [Header("Speed Response")]
    public float minSpeed = 1f;
    public float maxSpeed = 25f;

    [Header("Flames")]
    public float idleRate = 40f;
    public float maxRate = 160f;

    public float idleStartSpeed = 2.5f;
    public float maxStartSpeed = 7f;

    public float idleSize = 0.8f;
    public float maxSize = 1.3f;

    [Header("Boost")]
    public bool boosting = false;
    public float boostMultiplier = 2f;

    [Header("Optional Glow")]
    public Light flameLight;
    public float lightIntensity = 2.5f;

    private ParticleSystem[] systems;

    private float[] baseSizeMin;
    private float[] baseSizeMax;

    private Vector3 lastPos;
    private float speed;

    private bool effectsActive = false;
    private bool initialized = false;

    // ==========================================
    // INITIALIZATION
    // ==========================================

    void Awake()
    {
        Initialize();
        StopFire();
    }

    private void Initialize()
    {
        if (initialized)
            return;

        // Find all particle systems belonging
        // to this specific kart's fire effect.

        systems =
            GetComponentsInChildren<ParticleSystem>(true);

        baseSizeMin = new float[systems.Length];
        baseSizeMax = new float[systems.Length];

        for (int i = 0; i < systems.Length; i++)
        {
            var main = systems[i].main;

            // Save original particle sizes.
            baseSizeMin[i] = main.startSize.constantMin;
            baseSizeMax[i] = main.startSize.constantMax;

            // Prevent automatic playback.
            main.playOnAwake = false;
            main.prewarm = false;
            main.loop = true;

            main.stopAction =
                ParticleSystemStopAction.None;

            systems[i].Stop(
                false,
                ParticleSystemStopBehavior.StopEmittingAndClear
            );
        }

        // Find this kart's own glow light.
        if (flameLight == null)
        {
            flameLight =
                GetComponentInChildren<Light>(true);
        }

        if (flameLight != null)
        {
            flameLight.enabled = false;
            flameLight.intensity = 0f;
        }

        lastPos = transform.position;
        speed = 0f;

        initialized = true;
    }

    // ==========================================
    // ENABLE FIRE TRAIL OBJECT
    // ==========================================

    void OnEnable()
    {
        Initialize();

        lastPos = transform.position;
        speed = 0f;

        if (boosting)
        {
            StartFire();
        }
        else
        {
            StopFire();
        }
    }

    // ==========================================
    // PUBLIC BOOST CONTROL
    // ==========================================

    public void SetBoost(bool on)
    {
        boosting = on;

        if (boosting)
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            Initialize();
            StartFire();
        }
        else
        {
            StopFire();
        }
    }

    // ==========================================
    // UPDATE FIRE EFFECT
    // ==========================================

    void Update()
    {
        Initialize();

        float dt = Mathf.Max(
            Time.deltaTime,
            0.00001f
        );

        float rawSpeed =
            (transform.position - lastPos).magnitude / dt;

        lastPos = transform.position;

        speed = Mathf.Lerp(
            speed,
            rawSpeed,
            1f - Mathf.Exp(-8f * dt)
        );

        // ======================================
        // NO BOOST = NO FIRE
        // ======================================

        if (!boosting)
        {
            if (effectsActive)
            {
                StopFire();
            }

            return;
        }

        // Start the effect if boost was activated.
        if (!effectsActive)
        {
            StartFire();
        }

        // ======================================
        // SPEED-BASED BOOST INTENSITY
        // ======================================

        float t = Mathf.InverseLerp(
            minSpeed,
            maxSpeed,
            speed
        );

        float rate =
            Mathf.Lerp(idleRate, maxRate, t) *
            boostMultiplier;

        float startSpeed =
            Mathf.Lerp(
                idleStartSpeed,
                maxStartSpeed,
                t
            ) * 1.4f;

        float size =
            Mathf.Lerp(
                idleSize,
                maxSize,
                t
            ) * 1.25f;

        // ======================================
        // UPDATE PARTICLE SYSTEMS
        // ======================================

        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem ps = systems[i];

            if (ps == null)
                continue;

            var emission = ps.emission;

            emission.enabled = true;

            // Embers use a lower emission rate.
            float k =
                ps.name == "Embers" ? 0.25f : 1f;

            emission.rateOverTime = rate * k;

            var main = ps.main;

            main.startSpeed =
                new ParticleSystem.MinMaxCurve(
                    startSpeed * 0.7f,
                    startSpeed * 1.2f
                );

            main.startSize =
                new ParticleSystem.MinMaxCurve(
                    baseSizeMin[i] * size,
                    baseSizeMax[i] * size
                );

            // Keep particles playing during boost.
            if (!ps.isPlaying)
            {
                ps.Play(false);
            }
        }

        // ======================================
        // UPDATE GLOW LIGHT
        // ======================================

        if (flameLight != null)
        {
            flameLight.enabled = true;

            float flicker =
                0.8f +
                0.4f *
                Mathf.PerlinNoise(
                    Time.time * 18f,
                    0.37f
                );

            flameLight.intensity =
                lightIntensity *
                flicker *
                Mathf.Lerp(0.4f, 1f, t) *
                1.6f;
        }
    }

    // ==========================================
    // START FIRE
    // ==========================================

    private void StartFire()
    {
        Initialize();

        if (effectsActive || !boosting ||
            !gameObject.activeInHierarchy)
            return;

        effectsActive = true;

        foreach (ParticleSystem ps in systems)
        {
            if (ps == null)
                continue;

            var emission = ps.emission;

            emission.enabled = true;

            // Initial emission before speed updates.
            float k =
                ps.name == "Embers" ? 0.25f : 1f;

            emission.rateOverTime =
                idleRate * boostMultiplier * k;

            ps.Clear(false);
            ps.Play(false);
        }

        if (flameLight != null)
        {
            flameLight.enabled = true;

            flameLight.intensity = lightIntensity;
        }
    }

    // ==========================================
    // STOP FIRE
    // ==========================================

    private void StopFire()
    {
        effectsActive = false;

        if (systems != null)
        {
            foreach (ParticleSystem ps in systems)
            {
                if (ps == null)
                    continue;

                // Completely stop particle emission.
                var emission = ps.emission;

                emission.enabled = false;
                emission.rateOverTime = 0f;

                // Remove all existing fire particles.
                ps.Stop(
                    false,
                    ParticleSystemStopBehavior.StopEmittingAndClear
                );

                ps.Clear(false);
            }
        }

        // Completely disable the glow.
        if (flameLight != null)
        {
            flameLight.intensity = 0f;
            flameLight.enabled = false;
        }
    }

    // ==========================================
    // DISABLE FIRE TRAIL
    // ==========================================

    void OnDisable()
    {
        boosting = false;

        StopFire();
    }
}