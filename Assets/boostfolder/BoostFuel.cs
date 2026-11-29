using UnityEngine;

public class BoostFuel : MonoBehaviour
{
    [Header("Fuel Settings")]
    [Min(1f)] public float MaxFuel = 100f;
    [Min(0f)] public float StartingFuel = 0f;
    [Min(0f)] public float FuelPerDuck = 25f;
    [Min(0f)] public float FuelUsedPerSecond = 5f;

    [Header("Debug Settings")]
    public bool ShowDebugLogs = true;

    // Independent fuel storage for each kart.
    public float CurrentFuel { get; private set; }

    public bool HasFuel => CurrentFuel > 0.001f;

    public float FuelPercent =>
        MaxFuel > 0f
        ? Mathf.Clamp01(CurrentFuel / MaxFuel)
        : 0f;

    // ==================================
    // INITIALIZATION
    // ==================================

    void Awake()
    {
        MaxFuel = Mathf.Max(1f, MaxFuel);

        CurrentFuel = Mathf.Clamp(
            StartingFuel,
            0f,
            MaxFuel
        );

        if (ShowDebugLogs)
        {
            Debug.Log(
                gameObject.name +
                " initialized with fuel: " +
                CurrentFuel +
                " | Kart ID: " +
                gameObject.GetInstanceID(),
                this
            );
        }
    }

    // ==================================
    // COLLECT RUBBER DUCK
    // ==================================

    public bool AddDuckFuel()
    {
        // Prevent collection when fuel is full.
        if (CurrentFuel >= MaxFuel || FuelPerDuck <= 0f)
            return false;

        // Only add fuel to this specific kart.
        CurrentFuel = Mathf.Min(
            MaxFuel,
            CurrentFuel + FuelPerDuck
        );

        if (ShowDebugLogs)
        {
            Debug.Log(
                gameObject.name +
                " collected a rubber duck!" +
                " | Fuel: " +
                CurrentFuel + "/" + MaxFuel +
                " | Kart ID: " +
                gameObject.GetInstanceID(),
                this
            );
        }

        return true;
    }

    // ==================================
    // CONSUME BOOST FUEL
    // ==================================

    public bool SpendFuelWhileBoosting(float deltaTime)
    {
        if (!HasFuel)
            return false;

        CurrentFuel = Mathf.Max(
            0f,
            CurrentFuel -
            Mathf.Max(0f, FuelUsedPerSecond) *
            Mathf.Max(0f, deltaTime)
        );

        return HasFuel;
    }

    // ==================================
    // CHECK BOOST AVAILABILITY
    // ==================================

    public bool CanBoost()
    {
        return HasFuel;
    }

    // ==================================
    // REFILL FUEL
    // ==================================

    public void RefillFuel()
    {
        CurrentFuel = MaxFuel;

        if (ShowDebugLogs)
        {
            Debug.Log(
                gameObject.name +
                " refilled its boost fuel." +
                " | Kart ID: " +
                gameObject.GetInstanceID(),
                this
            );
        }
    }

    // ==================================
    // RESET FUEL
    // ==================================

    public void ResetFuel()
    {
        CurrentFuel = 0f;

        if (ShowDebugLogs)
        {
            Debug.Log(
                gameObject.name +
                " boost fuel reset." +
                " | Kart ID: " +
                gameObject.GetInstanceID(),
                this
            );
        }
    }
}