// Controls the four visual states of the start/finish arch: GET READY, RACE!, FINAL LAP, and FINISHED.
// This script reads the race manager and existing HUD rather than changing how laps or the countdown work.
// Both banner faces can share the same state material so they show matching messages.
using System;
using System.Reflection;
using UnityEngine;

public class RaceBannerStateController : MonoBehaviour
{
    // Assign the banner mesh renderers and four materials in the Inspector. The script swaps shared materials, not geometry.
    public Renderer[] bannerRenderers;
    public Material preRaceMaterial;
    public Material racingMaterial;
    public Material finalLapMaterial;
    public Material finishMaterial;

    // These serialized values are useful for inspecting the state during a race. The code updates them automatically.
    [Header("Read-only diagnostics")]
    [SerializeField] private string currentBannerState = "GET READY";
    [SerializeField] private string countdownTextDebug = "";
    [SerializeField] private bool countdownHasBeenSeen = false;
    [SerializeField] private bool raceHasLatched = false;

    private MonoBehaviour raceManager;
    private Component countdownTextComponent;
    private Component lapTextComponent;
    private Material currentMaterial;
    private float nextRefresh;
    private bool raceHasBeenActive;
    private bool finishLatched;
    private float raceLatchedAt;

    // Set the initial banner before the race manager or countdown has finished initializing.
    private void Awake()
    {
        // Force the first visible state before any race-manager polling can happen.
        Apply(preRaceMaterial, "GET READY");
    }

    // Reapply the starting state and locate the race/HUD references once the scene has started.
    private void Start()
    {
        Apply(preRaceMaterial, "GET READY");
        CacheReferences();
    }

    // Check the display about every 0.05 seconds using unscaled time. Retry missing references as the HUD becomes available.
    private void Update()
    {
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.05f;

        if (raceManager == null || countdownTextComponent == null || lapTextComponent == null)
            CacheReferences();

        UpdateBannerState();
    }

    // Find the existing objects instead of creating a second race manager or HUD. Reflection reads members by name, so this
    // controller does not need a direct dependency on the specific race manager or TextMeshPro class.
    private void CacheReferences()
    {
        // Bind specifically to the component that owns RaceActive. This avoids grabbing
        // an unrelated component on the RaceManager GameObject.
        GameObject rm = GameObject.Find("RaceManager");
        if (rm != null)
        {
            foreach (MonoBehaviour mb in rm.GetComponents<MonoBehaviour>())
            {
                if (mb == null) continue;
                Type t = mb.GetType();
                if (FindBoolMember(t, "RaceActive") != null)
                {
                    raceManager = mb;
                    break;
                }
            }
        }

        // Find the TextMeshPro component that belongs to the existing "Countdown Text" object.
        if (countdownTextComponent == null)
        {
            MonoBehaviour[] all = FindObjectsOfType<MonoBehaviour>(true);
            foreach (MonoBehaviour mb in all)
            {
                if (mb == null || mb.gameObject == null) continue;
                if (!string.Equals(mb.gameObject.name, "Countdown Text", StringComparison.OrdinalIgnoreCase))
                    continue;

                PropertyInfo p = mb.GetType().GetProperty("text", BindingFlags.Instance | BindingFlags.Public);
                if (p != null && p.PropertyType == typeof(string))
                {
                    countdownTextComponent = mb;
                    break;
                }
            }
        }

        // Find the existing HUD text that reads "Lap: X/Y".
        if (lapTextComponent == null)
        {
            MonoBehaviour[] all = FindObjectsOfType<MonoBehaviour>(true);
            foreach (MonoBehaviour mb in all)
            {
                if (mb == null) continue;
                PropertyInfo p = mb.GetType().GetProperty("text", BindingFlags.Instance | BindingFlags.Public);
                if (p == null || p.PropertyType != typeof(string)) continue;

                try
                {
                    string s = p.GetValue(mb) as string;
                    if (!string.IsNullOrEmpty(s) && s.TrimStart().StartsWith("Lap:", StringComparison.OrdinalIgnoreCase))
                    {
                        lapTextComponent = mb;
                        break;
                    }
                }
                catch { }
            }
        }
    }

    // Decide which banner to show, in order of priority. Before the race begins, trust the displayed countdown rather than RaceActive.
    // Once the race is latched, the finish state takes priority over final lap, and final lap takes priority over normal racing.
    private void UpdateBannerState()
    {
        string countdown = ReadText(countdownTextComponent);
        countdownTextDebug = countdown ?? "";
        string normalizedCountdown = Normalize(countdown);

        // -------------------------
        // PRE-RACE / COUNTDOWN
        // -------------------------
        // Do NOT use RaceActive to leave GET READY. In this project RaceActive can become
        // true before the visible countdown has finished. Instead, use the actual existing
        // Countdown Text object so the banner matches what the player sees.
        if (!raceHasLatched)
        {
            if (IsGoText(normalizedCountdown))
            {
                countdownHasBeenSeen = true;
                LatchRace();
            }
            else if (!string.IsNullOrEmpty(normalizedCountdown))
            {
                // 3 / 2 / 1 (or any other countdown message) keeps GET READY visible.
                countdownHasBeenSeen = true;
                Apply(preRaceMaterial, "GET READY");
                return;
            }
            else if (countdownHasBeenSeen)
            {
                // The countdown text was visible and has now cleared/hidden: race has begun.
                LatchRace();
            }
            else
            {
                // Countdown has not begun yet.
                Apply(preRaceMaterial, "GET READY");
                return;
            }
        }

        // -------------------------
        // ACTIVE RACE
        // -------------------------
        bool active = ReadBool("RaceActive", true);

        int currentLap;
        int totalLaps;
        ReadLapText(out currentLap, out totalLaps);

        if (active)
            raceHasBeenActive = true;

        // A lap display beyond the configured total is a strong finish signal.
        if (totalLaps > 0 && currentLap > totalLaps)
            finishLatched = true;

        // Once the banner has genuinely entered RACE!, RaceActive going false later is
        // treated as race completion. The short delay prevents a same-frame transition.
        if (raceHasLatched && raceHasBeenActive && !active && Time.unscaledTime - raceLatchedAt > 0.75f)
            finishLatched = true;

        if (finishLatched)
        {
            Apply(finishMaterial, "FINISHED");
            return;
        }

        if (totalLaps > 0 && currentLap >= totalLaps)
        {
            Apply(finalLapMaterial, "FINAL LAP");
            return;
        }

        Apply(racingMaterial, "RACE!");
    }

    // Remember that the race has started. The timestamp supports the short delay before a RaceActive=false finish transition.
    private void LatchRace()
    {
        raceHasLatched = true;
        raceHasBeenActive = true;
        raceLatchedAt = Time.unscaledTime;
        Apply(racingMaterial, "RACE!");
    }

    // Read a public text property from the cached component. An unavailable or unreadable reference returns an empty string.
    private string ReadText(Component component)
    {
        if (component == null) return "";
        try
        {
            PropertyInfo p = component.GetType().GetProperty("text", BindingFlags.Instance | BindingFlags.Public);
            if (p != null && p.PropertyType == typeof(string))
                return p.GetValue(component) as string ?? "";
        }
        catch { }
        return "";
    }

    // Remove spaces and line breaks and use uppercase so GO! can be recognized regardless of formatting.
    private string Normalize(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        return value.Trim().Replace(" ", "").Replace("\n", "").Replace("\r", "").ToUpperInvariant();
    }

    // Recognize the visible start message; numeric countdown values should not trigger this check.
    private bool IsGoText(string normalized)
    {
        if (string.IsNullOrEmpty(normalized)) return false;
        return normalized == "GO" || normalized == "GO!" || normalized.Contains("GO!");
    }

    // Read RaceActive (or another named boolean) whether it is implemented as a field or readable property. Use the caller's
    // fallback value if the member is absent or cannot be read.
    private bool ReadBool(string name, bool fallback)
    {
        if (raceManager == null) return fallback;
        Type t = raceManager.GetType();
        BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        FieldInfo field = t.GetField(name, f);
        if (field != null && field.FieldType == typeof(bool))
        {
            try { return (bool)field.GetValue(raceManager); } catch { }
        }

        PropertyInfo prop = t.GetProperty(name, f);
        if (prop != null && prop.PropertyType == typeof(bool) && prop.CanRead)
        {
            try { return (bool)prop.GetValue(raceManager); } catch { }
        }
        return fallback;
    }

    // Check that a candidate race manager component actually exposes the expected boolean before caching it.
    private MemberInfo FindBoolMember(Type t, string name)
    {
        BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        FieldInfo field = t.GetField(name, f);
        if (field != null && field.FieldType == typeof(bool)) return field;
        PropertyInfo prop = t.GetProperty(name, f);
        if (prop != null && prop.PropertyType == typeof(bool)) return prop;
        return null;
    }

    // Extract both lap numbers from the HUD format, such as Lap: 2/3. Missing or invalid numbers remain zero.
    private void ReadLapText(out int current, out int total)
    {
        current = 0;
        total = 0;
        string s = ReadText(lapTextComponent);
        if (string.IsNullOrEmpty(s)) return;

        try
        {
            int colon = s.IndexOf(':');
            int slash = s.IndexOf('/');
            if (colon < 0 || slash < 0 || slash <= colon) return;

            int.TryParse(s.Substring(colon + 1, slash - colon - 1).Trim(), out current);
            int end = slash + 1;
            while (end < s.Length && char.IsWhiteSpace(s[end])) end++;
            int start = end;
            while (end < s.Length && char.IsDigit(s[end])) end++;
            if (end > start)
                int.TryParse(s.Substring(start, end - start), out total);
        }
        catch { }
    }

    // Store the diagnostic state and swap the material only when it changes. This avoids unnecessary renderer assignments
    // and does not alter the lap collider or race progress.
    private void Apply(Material material, string state)
    {
        currentBannerState = state;
        if (material == null || currentMaterial == material) return;

        currentMaterial = material;
        if (bannerRenderers == null) return;

        foreach (Renderer r in bannerRenderers)
        {
            if (r != null) r.sharedMaterial = material;
        }
    }

    // Optional manual test methods.
    // Reset the remembered race state for a manual banner test. These public display methods are not a replacement for RaceManager.
    public void ShowGetReady()
    {
        finishLatched = false;
        raceHasBeenActive = false;
        raceHasLatched = false;
        countdownHasBeenSeen = false;
        Apply(preRaceMaterial, "GET READY");
    }

    // Manually request a racing display using the same latch as the countdown.
    public void ShowRacing() { LatchRace(); }
    // Manually request the final lap display for visual testing.
    public void ShowFinalLap() { raceHasLatched = true; raceHasBeenActive = true; Apply(finalLapMaterial, "FINAL LAP"); }
    // Manually latch the finish display for visual testing.
    public void ShowFinished() { finishLatched = true; Apply(finishMaterial, "FINISHED"); }
}
