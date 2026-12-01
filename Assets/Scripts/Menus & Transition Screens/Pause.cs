/*
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class Pause : MonoBehaviour
{
    /// <summary>True while the local player has the pause menu open.</summary>
    public static bool IsPaused { get; private set; }
    static Pause current;

    private bool _isPaused;
    //True only when this script set Time.timeScale to 0 (singleplayer), so we only restore what we changed.
    private bool _frozeTime;

    public GameObject PauseMenu;

    [Header("Settings")]
    public Button SettingsBtn;
    public SettingsMenuUI SettingsMenu;

    /// <summary>Time is only frozen when playing alone. In a Steam lobby other players keep racing.
    /// (Singleplayer also runs a local GONet host, so NetworkManager.IsConnectedGONet is true in both modes.)</summary>
    static bool IsSingleplayer => !SteamManager.InSteamLobby;

    void Awake()
    {
        current = this;

        if (SettingsBtn != null)
            SettingsBtn.onClick.AddListener(OpenSettings);

        //Keep button animations working while time is frozen.
        SettingsMenuUI.UseUnscaledAnimators(PauseMenu);
    }

    void Start()
    {
        _isPaused = false;
        IsPaused = false;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        if (InputManager.InputActions == null || !InputManager.InputActions.UI.Menu.WasPressedThisFrame())
            return;

        //While Settings is open, Esc/Start means "Back" and is handled by the settings menu.
        if (SettingsMenuUI.IsOpen || SettingsMenuUI.ClosedThisFrame)
            return;

        if (IsRaceEndScreenShowing())
            return;

        TogglePause();
    }

    static bool IsRaceEndScreenShowing()
    {
        var raceManager = RaceManager.Instance;
        return raceManager != null && raceManager.GameUI != null && raceManager.GameUI.RaceEndPanel != null
            && raceManager.GameUI.RaceEndPanel.gameObject.activeInHierarchy;
    }

    /// <summary>Called by the Resume button (persistent OnClick on the Game Menu prefab) and the pause input.</summary>
    public void TogglePause()
    {
        SetPaused(!_isPaused);
    }

    public void SetPaused(bool paused)
    {
        _isPaused = paused;
        IsPaused = paused;

        if (paused)
        {
            //Only affect time scale in singleplayer.
            if (IsSingleplayer)
            {
                Time.timeScale = 0;
                _frozeTime = true;
            }
            SetDrivingInputEnabled(false);

            PauseMenu.SetActive(true);
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
        else
        {
            var settings = GetSettingsMenu();
            if (settings != null && settings.IsMenuOpen)
                settings.Close();

            RestoreTime();
            SetDrivingInputEnabled(true);

            PauseMenu.SetActive(false);
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
        }
    }

    void OpenSettings()
    {
        var settings = GetSettingsMenu();
        if (settings == null)
        {
            Debug.LogWarning("Pause: no SettingsMenuUI found in the scene. Run Tools > Bathtub Racing > Install Settings Menu.");
            return;
        }

        //Hide the pause buttons while settings are open; the game stays paused.
        PauseMenu.SetActive(false);
        settings.Open(OnSettingsClosed);
    }

    void OnSettingsClosed()
    {
        if (!_isPaused)
            return;

        //Back from settings returns to the pause menu.
        PauseMenu.SetActive(true);
        if (InputManager.IsUsingController && SettingsBtn != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(SettingsBtn.gameObject);
    }

    SettingsMenuUI GetSettingsMenu()
    {
        return SettingsMenu != null ? SettingsMenu : SettingsMenuUI.Instance;
    }

    void RestoreTime()
    {
        if (_frozeTime)
        {
            Time.timeScale = 1;
            _frozeTime = false;
        }
    }

    /// <summary>Stops the kart from reading drive/boost/drift input while the menus are open. UI input keeps working.</summary>
    static void SetDrivingInputEnabled(bool enabled)
    {
        var actions = InputManager.InputActions;
        if (actions == null)
            return;

        if (enabled)
            actions.Player.Enable();
        else
            actions.Player.Disable();
    }

    /// <summary>
    /// Call before leaving the race (Main Menu / Quit). Restores normal game time and input
    /// so the main menu and the next race are not stuck paused.
    /// </summary>
    public static void RestoreForSceneExit()
    {
        if (current != null)
        {
            current._isPaused = false;
            current.RestoreTime();
        }
        IsPaused = false;
        Time.timeScale = 1;
        SetDrivingInputEnabled(true);
    }

    void OnDestroy()
    {
        if (current != this)
            return;

        //Safety net if the scene unloads while paused.
        RestoreForSceneExit();
        current = null;
    }
} */

using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class Pause : MonoBehaviour
{
    private bool _isPaused;
    private bool pausedGameTime;
    private float previousTimeScale = 1f;

    [Header("Pause Menu")]
    public GameObject PauseMenu;

    [Header("Pause Settings")]
    public bool FreezeGameWhenPaused = true;

    [Header("Settings Menu")]
    public Button SettingsBtn;
    public SettingsMenuUI SettingsMenu;

    [Header("Debug Settings")]
    public bool ShowDebugLogs = true;

    public bool IsPaused => _isPaused;

    // ==================================
    // INITIALIZATION
    // ==================================

    void Start()
    {
        _isPaused = false;

        FindMissingReferences();

        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;

        // Connect the settings button.
        if (SettingsBtn != null)
        {
            SettingsBtn.onClick.RemoveListener(
                OpenSettings
            );

            SettingsBtn.onClick.AddListener(
                OpenSettings
            );

            SettingsBtn.interactable = true;

            Log("Settings button connected.");
        }
        else
        {
            Debug.LogWarning(
                "Pause: Settings button not found!",
                this
            );
        }

        // Keep the settings controller active.
        if (SettingsMenu != null)
        {
            SettingsMenu.gameObject.SetActive(true);

            if (SettingsMenu.Root != null)
            {
                SettingsMenu.Root.SetActive(false);
            }

            Log("Settings Menu connected.");
        }

        // Hide the pause menu at startup.
        if (PauseMenu != null)
        {
            PauseMenu.SetActive(false);

            SettingsMenuUI.UseUnscaledAnimators(
                PauseMenu
            );
        }

        Log("Pause system initialized.");
    }

    // ==================================
    // FIND MISSING REFERENCES
    // ==================================

    private void FindMissingReferences()
    {
        // Find the pause menu.
        if (PauseMenu == null)
        {
            Transform[] objects =
                FindObjectsByType<Transform>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None
                );

            foreach (Transform obj in objects)
            {
                if (obj.gameObject.scene != gameObject.scene)
                    continue;

                if (obj.name == "Pause Menu")
                {
                    PauseMenu = obj.gameObject;
                    break;
                }
            }
        }

        // Find the settings menu, including inactive objects.
        if (SettingsMenu == null)
        {
            SettingsMenuUI[] menus =
                FindObjectsByType<SettingsMenuUI>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None
                );

            foreach (SettingsMenuUI menu in menus)
            {
                if (menu.gameObject.scene == gameObject.scene)
                {
                    SettingsMenu = menu;
                    break;
                }
            }
        }

        // Automatically find the Settings button.
        if (SettingsBtn == null && PauseMenu != null)
        {
            Button[] buttons =
                PauseMenu.GetComponentsInChildren<Button>(
                    true
                );

            foreach (Button button in buttons)
            {
                if (button.gameObject.name
                    .ToLowerInvariant()
                    .Contains("settings"))
                {
                    SettingsBtn = button;
                    break;
                }
            }
        }

        if (PauseMenu == null)
        {
            Debug.LogWarning(
                "Pause: Pause Menu not found!",
                this
            );
        }

        if (SettingsMenu == null)
        {
            Debug.LogWarning(
                "Pause: Settings Menu not found!",
                this
            );
        }

        if (PauseMenu != null &&
            transform.IsChildOf(PauseMenu.transform))
        {
            Debug.LogError(
                "Pause: This script must be attached " +
                "outside the Pause Menu panel!",
                this
            );
        }
    }

    // ==================================
    // PAUSE INPUT
    // ==================================

    void Update()
    {
        if (InputManager.InputActions == null)
            return;

        if (!InputManager.InputActions.UI.Menu
            .WasPressedThisFrame())
        {
            return;
        }

        // Prevent closing Settings and resuming
        // the race on the same frame.
        if (SettingsMenuUI.ClosedThisFrame)
            return;

        // Close Settings before resuming the race.
        if (SettingsMenu != null &&
            SettingsMenu.IsMenuOpen)
        {
            CloseSettings();
            return;
        }

        // Prevent pausing after the race ends.
        if (RaceManager.Instance != null &&
            RaceManager.Instance.GameUI != null &&
            RaceManager.Instance.GameUI.RaceEndPanel != null &&
            RaceManager.Instance.GameUI.RaceEndPanel
                .gameObject.activeInHierarchy)
        {
            return;
        }

        TogglePause();
    }

    // ==================================
    // TOGGLE PAUSE
    // ==================================

    public void TogglePause()
    {
        if (_isPaused)
        {
            ResumeGame();
        }
        else
        {
            PauseGame();
        }
    }

    // ==================================
    // PAUSE GAME
    // ==================================

    public void PauseGame()
    {
        if (_isPaused)
            return;

        _isPaused = true;

        if (FreezeGameWhenPaused)
        {
            previousTimeScale = Time.timeScale;

            Time.timeScale = 0f;

            pausedGameTime = true;
        }

        if (PauseMenu != null)
        {
            PauseMenu.SetActive(true);

            SettingsMenuUI.UseUnscaledAnimators(
                PauseMenu
            );
        }

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        Log(
            "Game paused. Time Scale: " +
            Time.timeScale
        );
    }

    // ==================================
    // RESUME GAME
    // ==================================

    public void ResumeGame()
    {
        _isPaused = false;

        RestoreGameTime();

        CloseSettings();

        if (PauseMenu != null)
        {
            PauseMenu.SetActive(false);
        }

        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;

        Log(
            "Game resumed. Time Scale: " +
            Time.timeScale
        );
    }

    // ==================================
    // RESTORE TIME SCALE
    // ==================================

    private void RestoreGameTime()
    {
        if (pausedGameTime)
        {
            Time.timeScale = previousTimeScale;

            pausedGameTime = false;
        }
    }

    // ==================================
    // OPEN SETTINGS
    // ==================================

    public void OpenSettings()
    {
        Log("Settings button pressed!");

        if (!_isPaused)
        {
            Log("Settings ignored: game is not paused.");
            return;
        }

        // Find missing references again if necessary.
        if (SettingsMenu == null)
        {
            FindMissingReferences();
        }

        if (SettingsMenu == null)
        {
            Debug.LogError(
                "Pause: Cannot find Settings Menu " +
                "in the Racetrack scene!",
                this
            );

            return;
        }

        // Activate the settings controller itself.
        SettingsMenu.gameObject.SetActive(true);

        if (SettingsMenu.Root == null)
        {
            Transform root =
                SettingsMenu.transform.Find("Root");

            if (root != null)
            {
                SettingsMenu.Root = root.gameObject;
            }
        }

        if (SettingsMenu.Root == null)
        {
            Debug.LogError(
                "Pause: Settings Menu Root is missing!",
                this
            );

            return;
        }

        if (!SettingsMenu.gameObject.activeInHierarchy)
        {
            Debug.LogError(
                "Pause: Settings Menu has an inactive parent!",
                this
            );

            return;
        }

        if (SettingsMenu.IsMenuOpen)
            return;

        // Keep UI animations running while paused.
        SettingsMenuUI.UseUnscaledAnimators(
            SettingsMenu.gameObject
        );

        // Open Settings using its own controller.
        SettingsMenu.Open(ReturnToPauseMenu);

        // Confirm Settings actually became visible
        // before hiding the pause menu.
        if (!SettingsMenu.Root.activeInHierarchy)
        {
            Debug.LogError(
                "Pause: Settings Menu failed to open!",
                this
            );

            return;
        }

        // Hide the pause panel only if it is not
        // a parent of the Settings Menu.
        if (PauseMenu != null &&
            !SettingsMenu.transform.IsChildOf(
                PauseMenu.transform))
        {
            PauseMenu.SetActive(false);
        }

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        Log("Settings Menu successfully opened!");
    }

    // ==================================
    // CLOSE SETTINGS
    // ==================================

    public void CloseSettings()
    {
        if (SettingsMenu != null &&
            SettingsMenu.IsMenuOpen)
        {
            SettingsMenu.Close();

            Log("Settings Menu closed.");
        }
    }

    // ==================================
    // RETURN TO PAUSE MENU
    // ==================================

    private void ReturnToPauseMenu()
    {
        if (!_isPaused)
            return;

        if (PauseMenu != null)
        {
            PauseMenu.SetActive(true);
        }

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        Log("Returned to Pause Menu.");
    }

    // ==================================
    // SINGLEPLAYER / MULTIPLAYER
    // ==================================

    public void SetSingleplayerMode(bool isSingleplayer)
    {
        FreezeGameWhenPaused = isSingleplayer;
    }

    // ==================================
    // DEBUG LOGGING
    // ==================================

    private void Log(string message)
    {
        if (ShowDebugLogs)
        {
            Debug.Log(
                "[Pause] " + message,
                this
            );
        }
    }

    // ==================================
    // CLEANUP
    // ==================================

    void OnDestroy()
    {
        if (SettingsBtn != null)
        {
            SettingsBtn.onClick.RemoveListener(
                OpenSettings
            );
        }

        RestoreGameTime();
    }
}
