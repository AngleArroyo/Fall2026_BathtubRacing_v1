
using UnityEngine;

public class BoostFillScaler : MonoBehaviour
{
    [Header("Boost Meter References")]
    [SerializeField] private BoostFuel playerFuel;
    [SerializeField] private RectTransform boostFill;

    [Header("Vertical Fill Settings")]
    [SerializeField] private float minScaleY = 0f;
    [SerializeField] private float maxScaleY = 1f;
    [SerializeField] private float smoothSpeed = 14f;

    [Header("Player Detection")]
    [SerializeField] private float searchInterval = 0.5f;

    private float nextSearchTime;

    // ==================================
    // INITIALIZATION
    // ==================================

    void Awake()
    {
        // Automatically find the BoostFill child.
        if (boostFill == null)
        {
            boostFill = transform.Find("BoostFill")
                as RectTransform;
        }

        if (boostFill == null)
        {
            Debug.LogWarning(
                "BoostFillScaler: BoostFill is not assigned!",
                this
            );
        }
    }

    void Start()
    {
        FindPlayerFuel();

        // Update the meter immediately when the scene starts.
        UpdateBoostMeter(true);
    }

    // ==================================
    // UPDATE
    // ==================================

    void Update()
    {
        // PlayerKart may spawn after the HUD.
        // Keep searching until the local player is found.
        if (playerFuel == null &&
            Time.unscaledTime >= nextSearchTime)
        {
            nextSearchTime =
                Time.unscaledTime + Mathf.Max(0.1f, searchInterval);

            FindPlayerFuel();
        }

        UpdateBoostMeter(false);
    }

    // ==================================
    // FIND LOCAL PLAYER
    // ==================================

    void FindPlayerFuel()
    {
        PlayerKartController[] players =
            FindObjectsByType<PlayerKartController>(
                FindObjectsSortMode.None
            );

        foreach (PlayerKartController player in players)
        {
            if (player == null)
                continue;

            // Ignore AI and remote players.
            if (!player.IsLocalPlayer)
                continue;

            BoostFuel fuel =
                player.GetComponent<BoostFuel>();

            if (fuel == null)
            {
                fuel =
                    player.GetComponentInParent<BoostFuel>();
            }

            if (fuel == null)
            {
                fuel =
                    player.GetComponentInChildren<BoostFuel>();
            }

            if (fuel != null)
            {
                playerFuel = fuel;

                Debug.Log(
                    "BoostFillScaler connected to local player: " +
                    player.gameObject.name
                );

                return;
            }
        }
    }

    // ==================================
    // UPDATE BOOST METER
    // ==================================

    void UpdateBoostMeter(bool instant)
    {
        if (boostFill == null)
            return;

        float fuelPercent = 0f;

        if (playerFuel != null)
        {
            fuelPercent = Mathf.Clamp01(
                playerFuel.FuelPercent
            );
        }

        // Convert fuel percentage into vertical scale.
        float targetScaleY = Mathf.Lerp(
            minScaleY,
            maxScaleY,
            fuelPercent
        );

        Vector3 currentScale = boostFill.localScale;

        if (instant)
        {
            currentScale.y = targetScaleY;
        }
        else
        {
            // Smooth animation when collecting
            // ducks or consuming boost fuel.
            float smoothing =
                1f - Mathf.Exp(
                    -Mathf.Max(0f, smoothSpeed) *
                    Time.deltaTime
                );

            currentScale.y = Mathf.Lerp(
                currentScale.y,
                targetScaleY,
                smoothing
            );
        }

        boostFill.localScale = currentScale;
    }

    // ==================================
    // MANUALLY ASSIGN PLAYER
    // ==================================

    public void SetPlayerFuel(BoostFuel fuel)
    {
        playerFuel = fuel;

        if (playerFuel != null)
        {
            Debug.Log(
                "Boost meter assigned to: " +
                playerFuel.gameObject.name
            );
        }

        UpdateBoostMeter(true);
    }

    // ==================================
    // GET CURRENT BOOST PERCENTAGE
    // ==================================

    public float GetBoostPercentage()
    {
        if (playerFuel == null)
            return 0f;

        return playerFuel.FuelPercent * 100f;
    }
}
