// Stores the information needed to display one selectable course.
// Each track is a ScriptableObject asset, so a new entry can be configured in the Inspector rather than hard-coded into the menu.
// This is course data only; it does not load a scene or change race settings by itself.
using UnityEngine;

[CreateAssetMenu(
    fileName = "Track_",
    menuName = "Bathtub Racing/Track Definition"
)]
public class TrackDefinition : ScriptableObject
{
    // Text displayed on the selection screen. The description is meant for a short overview of the course.
    [Header("Track Information")]
    public string trackName = "New Track";

    public string subtitle = "";

    [TextArea(3, 8)]
    public string description = "";

    // The thumbnail previews the course, while the map image shows its layout.
    [Header("Track Images")]
    public Texture thumbnail;
    public Texture mapImage;

    // Keep the scene name consistent with the scene-loading system and Build Settings. A placeholder track still needs a real
    // scene and loader support before it can be played.
    [Header("Scene")]
    [Tooltip("The Unity scene name that should be loaded for this track.")]
    public string sceneName = "Racetrack";
}
