using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MinimapInfo : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private RectTransform Track;
    [SerializeField] private RawImage PlayerMarker;

    [Header("Marker Size")]
    [SerializeField] private Vector2 markerSize = new Vector2(2f, 5f);

    [Header("Map Area")]
    [SerializeField] private Vector2 mapMinXZ;
    [SerializeField] private Vector2 mapMaxXZ;

    [Header("Player Direction")]
    [SerializeField] private float playerDirection = 0f;

    [Header("Player Marker Colors")]
    [SerializeField] private Color32 ClientPlayerColor = new Color32(109, 179, 63, 255);

    //if this comment is still here, its because i didn't go through and make it so every other racer is a different transparent color, if you are intrested in doing that, you can start here by defining a list of colors and then down in the UpdateMarker function, just make it select one of those colors and set its alpha to around 60%
    //also i only used Color32 because i had taken a look at KurtJacobson github repo on SPSU's offical colors and it had tradtional RGB values listed (0-255), but they should work interchangeably -LAA\
    //https://github.com/KurtJacobson/SPSU-Visual-Identity Kurt's repo here
    [SerializeField] private Color32 OpponentPlayerColor = new Color32(147, 155, 161, 153);

    private readonly Dictionary<Transform, RawImage> markers = new();

    private readonly HashSet<Transform> activeMarkers = new();
    private readonly List<Transform> removeMarkers = new();

    private void LateUpdate()
    {
        if (RaceManager.Instance == null || Track == null || PlayerMarker == null)
            return;

        activeMarkers.Clear();

        foreach (NetworkedKart kart in RaceManager.Instance.NetworkedKarts)
        {
            if (kart == null)
                continue;
            UpdateMarker(kart.transform);
        }

        foreach (OpponentKartAI kart in RaceManager.Instance.KartAIs)
        {
            if (kart == null)
                continue;
            UpdateMarker(kart.transform);
        }

        RemoveOldMarkers();
    }

    private void UpdateMarker(Transform pMarker)
    {
        activeMarkers.Add(pMarker);

        if (!markers.TryGetValue(pMarker, out RawImage markerObj))
        {
            markerObj = Instantiate(PlayerMarker, Track);

            markerObj.gameObject.name = $"Map Marker for: {pMarker.name}";
            markerObj.gameObject.SetActive(true);
            markerObj.raycastTarget = false;

            RectTransform cMarker = markerObj.rectTransform;
            cMarker.anchorMin = new Vector2(0.5f, 0.5f);
            cMarker.anchorMax = new Vector2(0.5f, 0.5f);
            cMarker.pivot = new Vector2(0.5f, 0.5f);
            cMarker.localScale = Vector3.one;
            cMarker.localRotation = Quaternion.identity;
            cMarker.sizeDelta = markerSize;
            cMarker.anchoredPosition = Vector2.zero;

            markers.Add(pMarker, markerObj);
        }

        bool isClient = RaceManager.Instance.ClientKart != null && pMarker == RaceManager.Instance.ClientKart.transform;
        if (isClient)
            markerObj.color = ClientPlayerColor;
        else
            markerObj.color = OpponentPlayerColor;

        Vector3 worldPos = pMarker.position;

        float normalizedX = Mathf.InverseLerp(mapMinXZ.x, mapMaxXZ.x, worldPos.x);
        float normalizedY = Mathf.InverseLerp(mapMinXZ.y, mapMaxXZ.y, worldPos.z);

        float trueX = (normalizedX - 0.5f) * Track.rect.width;
        float trueY = (normalizedY - 0.5f) * Track.rect.height;

        markerObj.rectTransform.anchoredPosition = new Vector2(trueX, trueY);

        Vector3 forward = pMarker.forward;

        float angle = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        markerObj.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -angle + playerDirection);
    }

    private void RemoveOldMarkers()
    {
        removeMarkers.Clear();

        foreach (var pair in markers)
        {
            if (pair.Key == null || !activeMarkers.Contains(pair.Key))
            {
                if (pair.Value != null)
                    Destroy(pair.Value.gameObject);
                removeMarkers.Add(pair.Key);
            }
        }
        foreach (Transform pMarker in removeMarkers)
        {
            markers.Remove(pMarker);
        }
    }
    // Start is called before the first frame update
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {
        if (RaceManager.Instance == null)
            return;

        /* foreach (NetworkedKart kart in RaceManager.Instance.NetworkedKarts)
         {
             if (kart == null)
                 continue;
             Debug.Log($"Player: {kart.name} | Place: {kart.transform.position}");
         }

         foreach (OpponentKartAI kart in RaceManager.Instance.KartAIs)
         {
             if (kart == null)
                 continue;
             Debug.Log($"CPU: {kart.name} | Place: {kart.transform.position}");
         } */
    }
}
