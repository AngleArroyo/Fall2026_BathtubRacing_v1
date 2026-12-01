// Small shared storage class for the selected course. PlayerPrefs keeps the most recently saved choice between sessions.
// The index identifies the menu entry; the scene name is available for a scene loader to read.
using UnityEngine;

public static class TrackSelectionState
{
    // Use constant preference keys so reading and writing use the same names.
    public const string SelectedTrackIndexKey = "SelectedTrackIndex";
    public const string SelectedTrackSceneKey = "SelectedTrackScene";

    // Default to the first course when the player has not saved a selection yet.
    public static int SelectedTrackIndex =>
        PlayerPrefs.GetInt(SelectedTrackIndexKey, 0);

    // Use Racetrack as the default scene name for existing installations.
    public static string SelectedTrackSceneName =>
        PlayerPrefs.GetString(SelectedTrackSceneKey, "Racetrack");

    // Save both the menu index and scene name together, then write the preferences to disk. This stores the selection; it does
    // not itself start the race or synchronize the choice over the network.
    public static void SaveSelectedTrack(int trackIndex, string sceneName)
    {
        PlayerPrefs.SetInt(SelectedTrackIndexKey, trackIndex);
        PlayerPrefs.SetString(SelectedTrackSceneKey, sceneName);
        PlayerPrefs.Save();
    }
}
