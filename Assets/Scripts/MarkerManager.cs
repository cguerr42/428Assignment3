using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class MarkerManager : MonoBehaviour
{
    [Header("AR")]
    public ARTrackedImageManager trackedImageManager;

    [Header("Station Prefabs")]
    public GameObject homeStationPrefab;
    public GameObject lampStationPrefab;
    public GameObject treeStationPrefab;

    public bool homeSeen { get; private set; }
    public bool lampSeen { get; private set; }
    public bool treeSeen { get; private set; }

    public bool AllMarkersSeen => homeSeen && lampSeen && treeSeen;
    public bool AnyMarkerSeen => homeSeen || lampSeen || treeSeen;

    // Public flag: true when at least one marker is being tracked
    public bool AnyMarkerDetected => spawnedStations.Count > 0;

    // internal: spawned station per marker name
    private readonly Dictionary<string, GameObject> spawnedStations =
        new Dictionary<string, GameObject>();

    void Awake()
    {
        if (trackedImageManager == null)
            trackedImageManager = FindObjectOfType<ARTrackedImageManager>();
    }

    void OnEnable()
    {
        trackedImageManager.trackedImagesChanged += OnTrackedImagesChanged;
    }

    void OnDisable()
    {
        trackedImageManager.trackedImagesChanged -= OnTrackedImagesChanged;
    }

    void OnTrackedImagesChanged(ARTrackedImagesChangedEventArgs args)
    {
        foreach (var img in args.added)
            HandleImage(img);

        foreach (var img in args.updated)
            HandleImage(img);

        foreach (var img in args.removed)
        {
            string key = img.referenceImage.name;
            if (spawnedStations.TryGetValue(key, out var go))
            {
                Destroy(go);
                spawnedStations.Remove(key);
            }
        }
    }

    void HandleImage(ARTrackedImage img)
    {
        string key = img.referenceImage.name;

        GameObject prefab = null;

        switch (key)
        {
            case "HomeMarker":
                prefab = homeStationPrefab;
                break;
            case "LampMarker":
                prefab = lampStationPrefab;
                break;
            case "TreeMarker":
                prefab = treeStationPrefab;
                break;
            default:
                return; // unknown marker
        }

        if (prefab == null)
        {
            Debug.LogWarning($"[MarkerManager] No prefab assigned for {key}");
            return;
        }

        // Spawn or reuse existing
        if (!spawnedStations.TryGetValue(key, out var station) || station == null)
        {
            station = Instantiate(prefab, img.transform.position, img.transform.rotation);
            // Parent to marker so it follows automatically
            station.transform.SetParent(img.transform, worldPositionStays: false);
            spawnedStations[key] = station;
        }

        // Small offset above marker so it isn't clipping
        float yOffset = 0.02f;
        station.transform.localPosition = new Vector3(0, yOffset, 0);
        station.transform.localRotation = Quaternion.identity;
    }
}
