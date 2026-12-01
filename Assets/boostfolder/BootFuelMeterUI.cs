
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class BoostFuelMeterUI : MonoBehaviour
{
    [Header("Boost Meter UI")]
    public Image BoostFillImage;
    public TMP_Text FuelText;

    [Header("Player Fuel")]
    public BoostFuel PlayerFuel;

    void Start()
    {
        if (BoostFillImage != null)
        {
            BoostFillImage.type = Image.Type.Filled;
            BoostFillImage.fillMethod = Image.FillMethod.Horizontal;
            BoostFillImage.fillOrigin = 0;
        }
    }

    void Update()
    {
        if (PlayerFuel == null)
        {
            FindPlayerFuel();
        }

        float percent = PlayerFuel != null
            ? PlayerFuel.FuelPercent
            : 0f;

        if (BoostFillImage != null)
        {
            BoostFillImage.fillAmount = percent;
        }

        if (FuelText != null)
        {
            FuelText.text =
                Mathf.RoundToInt(percent * 100f) + "%";
        }
    }

    void FindPlayerFuel()
    {
        BoostFuel[] fuels =
            FindObjectsByType<BoostFuel>(
                FindObjectsSortMode.None
            );

        if (fuels.Length == 1)
        {
            PlayerFuel = fuels[0];
        }
    }

    public void SetPlayerFuel(BoostFuel fuel)
    {
        PlayerFuel = fuel;
    }
}
