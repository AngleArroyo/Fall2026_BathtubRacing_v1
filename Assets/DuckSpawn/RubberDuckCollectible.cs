using UnityEngine;

[DisallowMultipleComponent]
public class RubberDuckCollectible : MonoBehaviour
{
    [Header("Duck Animation")]
    public Transform VisualRoot;

    public float FloatHeight = 0.2f;
    public float FloatSpeed = 2f;
    public float RotationSpeed = 90f;

    [Header("Pickup Settings")]
    public float PickupRadius = 0.6f;

    [Header("Debug Settings")]
    public bool ShowDebugLogs = true;

    private Vector3 startLocalPosition;
    private Quaternion startLocalRotation;

    private float animationTime;
    private float rotationAngle;

    private RandomDuckSpawner spawner;
    private string collectorTag = "";

    private bool collected = false;

    public Transform SpawnRow { get; private set; }

    // ==================================================
    // SET UP DUCK PHYSICS
    // ==================================================

    void Awake()
    {
        Collider[] colliders =
            GetComponentsInChildren<Collider>(true);

        bool hasTrigger = false;

        foreach (Collider col in colliders)
        {
            if (col is MeshCollider mesh && !mesh.convex)
            {
                mesh.enabled = false;
                continue;
            }

            col.isTrigger = true;

            if (col.enabled)
                hasTrigger = true;
        }

        if (!hasTrigger)
        {
            SphereCollider sphere =
                gameObject.AddComponent<SphereCollider>();

            sphere.radius = PickupRadius;
            sphere.center = new Vector3(0f, 0.55f, 0f);
            sphere.isTrigger = true;
        }

        Rigidbody rb = GetComponent<Rigidbody>();

        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
        }

        rb.isKinematic = true;
        rb.useGravity = false;
    }

    // ==================================================
    // SET UP ANIMATION
    // ==================================================

    void Start()
    {
        if (VisualRoot == null)
        {
            VisualRoot = transform.Find("DuckVisual");
        }

        if (VisualRoot == null)
        {
            Renderer model =
                GetComponentInChildren<Renderer>(true);

            if (model != null &&
                model.transform != transform)
            {
                VisualRoot = model.transform;
            }
        }

        if (VisualRoot != null)
        {
            startLocalPosition = VisualRoot.localPosition;
            startLocalRotation = VisualRoot.localRotation;
        }
        else
        {
            Debug.LogWarning(
                "RubberDuck: No visual model found!",
                this
            );
        }

        animationTime =
            Random.Range(0f, Mathf.PI * 2f);
    }

    // ==================================================
    // FLOATING AND ROTATING ANIMATION
    // ==================================================

    void Update()
    {
        if (collected || VisualRoot == null)
            return;

        animationTime += Time.deltaTime * FloatSpeed;

        rotationAngle += Time.deltaTime * RotationSpeed;

        float height =
            Mathf.Sin(animationTime) * FloatHeight;

        VisualRoot.localPosition =
            startLocalPosition +
            Vector3.up * height;

        VisualRoot.localRotation =
            startLocalRotation *
            Quaternion.Euler(0f, rotationAngle, 0f);
    }

    // ==================================================
    // CONNECT TO RANDOM DUCK SPAWNER
    // ==================================================

    public void Setup(
        RandomDuckSpawner duckSpawner,
        Transform row,
        string requiredTag)
    {
        spawner = duckSpawner;
        SpawnRow = row;
        collectorTag = requiredTag;

        collected = false;
    }

    // ==================================================
    // DETECT KART COLLISION
    // ==================================================

    void OnTriggerEnter(Collider other)
    {
        TryCollect(other);
    }

    private void TryCollect(Collider other)
    {
        // Prevent duplicate collection.
        if (collected || other == null)
            return;

        // Identify the exact Rigidbody that hit the duck.
        Rigidbody kartRigidbody =
            other.attachedRigidbody;

        if (kartRigidbody == null)
            return;

        // ONLY retrieve fuel from this kart.
        // Do not search other karts or shared parents.
        BoostFuel fuel =
            kartRigidbody.GetComponent<BoostFuel>();

        // Ignore objects that are not valid karts.
        if (fuel == null)
            return;

        // Make sure the fuel belongs to this exact kart.
        if (fuel.gameObject != kartRigidbody.gameObject)
            return;

        // ==================================================
        // CHECK COLLECTOR TAG
        // ==================================================

        if (!string.IsNullOrEmpty(collectorTag))
        {
            bool validCollector = false;

            Transform current = other.transform;

            // Only search within the collecting kart.
            while (current != null)
            {
                if (current.CompareTag(collectorTag))
                {
                    validCollector = true;
                    break;
                }

                if (current == kartRigidbody.transform)
                    break;

                current = current.parent;
            }

            if (!validCollector)
                return;
        }

        // Lock this duck to prevent duplicate collection.
        collected = true;

        // ==================================================
        // GIVE FUEL TO ONLY THE COLLECTING KART
        // ==================================================

        bool fuelAdded = fuel.AddDuckFuel();

        // If the kart is full, leave the duck available.
        if (!fuelAdded)
        {
            collected = false;
            return;
        }

        if (ShowDebugLogs)
        {
            Debug.Log(
                "Rubber duck collected by: " +
                fuel.gameObject.name +
                " | Kart ID: " +
                fuel.gameObject.GetInstanceID() +
                " | Current Fuel: " +
                fuel.CurrentFuel + "/" + fuel.MaxFuel,
                fuel
            );
        }

        // ==================================================
        // REMOVE DUCK IMMEDIATELY
        // ==================================================

        gameObject.SetActive(false);

        // ==================================================
        // START RESPAWN TIMER
        // ==================================================

        if (spawner != null && SpawnRow != null)
        {
            spawner.DuckCollected(
                this,
                fuel.gameObject
            );
        }
        else
        {
            Destroy(gameObject);
        }
    }
}