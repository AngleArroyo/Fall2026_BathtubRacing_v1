
using UnityEngine;
using UnityEngine.InputSystem;

public class KartBoostFuelFire : MonoBehaviour
{
    [Header("References")]
    public BoostFuel Fuel;
    public Rigidbody KartRigidbody;

    [Header("Boost Movement")]
    [Min(0f)] public float BoostAcceleration = 18f;
    [Min(1f)] public float MaxBoostSpeed = 35f;
    [Min(0f)] public float BoostCooldown = 0.5f;

    [Header("Input")]
    public bool UseKeyboardInput = true;

    [Header("Fire Trail")]
    public GameObject FireTrailObject;
    public GameObject FireTrailPrefab;

    public Vector3 FireTrailLocalPosition =
        new Vector3(0f, 0.3f, -1.2f);

    public Vector3 FireTrailLocalRotation = Vector3.zero;

    private KartFireTrail fireTrail;
    private ParticleSystem[] fireParticles;

    private bool boostPressed;
    private bool isBoosting;
    private float cooldownRemaining;

    public bool IsBoosting => isBoosting;

    void Awake()
    {
        if (Fuel == null)
            Fuel = GetComponent<BoostFuel>();

        if (Fuel == null)
            Fuel = GetComponentInParent<BoostFuel>();

        if (KartRigidbody == null)
            KartRigidbody = GetComponent<Rigidbody>();

        if (KartRigidbody == null)
            KartRigidbody = GetComponentInParent<Rigidbody>();

        SetupFireTrail();
    }

    void Start()
    {
        SetFireActive(false);

        if (Fuel == null)
            Debug.LogError("KartBoostFuelFire: BoostFuel is missing!", this);

        if (KartRigidbody == null)
            Debug.LogWarning("KartBoostFuelFire: Kart Rigidbody missing!", this);
    }

    void Update()
    {
        if (UseKeyboardInput)
        {
            boostPressed = Keyboard.current != null &&
                           Keyboard.current.spaceKey.isPressed;
        }

        if (cooldownRemaining > 0f)
        {
            cooldownRemaining -= Time.deltaTime;
        }

        bool canBoost =
            boostPressed &&
            Fuel != null &&
            Fuel.HasFuel &&
            cooldownRemaining <= 0f;

        if (canBoost)
        {
            if (!isBoosting)
            {
                SetBoosting(true);
            }

            if (!Fuel.SpendFuelWhileBoosting(Time.deltaTime))
            {
                SetBoosting(false);
            }
        }
        else if (isBoosting)
        {
            SetBoosting(false);
        }
    }

    void FixedUpdate()
    {
        if (!isBoosting || KartRigidbody == null)
            return;

        if (KartRigidbody.isKinematic)
            return;

        Vector3 horizontalVelocity = KartRigidbody.velocity;
        horizontalVelocity.y = 0f;

        if (horizontalVelocity.sqrMagnitude >=
            MaxBoostSpeed * MaxBoostSpeed)
            return;

        Vector3 forward = transform.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude < 0.001f)
            return;

        KartRigidbody.AddForce(
            forward.normalized * BoostAcceleration,
            ForceMode.Acceleration
        );
    }

    public void SetBoostPressed(bool pressed)
    {
        boostPressed = pressed;
    }

    private void SetBoosting(bool active)
    {
        if (isBoosting == active)
            return;

        isBoosting = active;

        SetFireActive(active);

        if (!active)
        {
            cooldownRemaining = BoostCooldown;
        }
    }

    private void SetupFireTrail()
    {
        if (FireTrailObject == null)
        {
            KartFireTrail existing =
                GetComponentInChildren<KartFireTrail>(true);

            if (existing != null &&
                existing.gameObject != gameObject)
            {
                FireTrailObject = existing.gameObject;
            }
        }

        if (FireTrailObject == null && FireTrailPrefab != null)
        {
            FireTrailObject = Instantiate(
                FireTrailPrefab,
                transform
            );

            FireTrailObject.name = "BoostFireTrail";

            FireTrailObject.transform.localPosition =
                FireTrailLocalPosition;

            FireTrailObject.transform.localRotation =
                Quaternion.Euler(FireTrailLocalRotation);

            FireTrailObject.transform.localScale = Vector3.one;
        }

        if (FireTrailObject == null)
        {
            Debug.LogWarning(
                "KartBoostFuelFire: No FireTrail assigned.",
                this
            );
            return;
        }

        if (FireTrailObject == gameObject)
        {
            Debug.LogError(
                "FireTrailObject must be a child, not the kart itself!",
                this
            );

            FireTrailObject = null;
            return;
        }

        fireTrail =
            FireTrailObject.GetComponent<KartFireTrail>();

        if (fireTrail == null)
        {
            fireTrail =
                FireTrailObject.GetComponentInChildren<KartFireTrail>(true);
        }

        fireParticles =
            FireTrailObject.GetComponentsInChildren<ParticleSystem>(true);

        SetFireActive(false);
    }

    private void SetFireActive(bool active)
    {
        if (fireTrail != null)
        {
            fireTrail.boosting = active;
        }

        if (FireTrailObject == null)
            return;

        if (active && !FireTrailObject.activeSelf)
        {
            FireTrailObject.SetActive(true);
        }

        if (fireParticles != null)
        {
            foreach (ParticleSystem particle in fireParticles)
            {
                if (particle == null)
                    continue;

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
        }

        if (!active)
        {
            FireTrailObject.SetActive(false);
        }
    }

    void OnDisable()
    {
        isBoosting = false;
        boostPressed = false;
        SetFireActive(false);
    }
}
