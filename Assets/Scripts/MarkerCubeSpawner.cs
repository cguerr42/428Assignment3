using UnityEngine;
using UnityEngine.XR.ARFoundation;

public class MarkerCubeSpawner : MonoBehaviour
{
    public ARTrackedImageManager trackedImageManager;
    public GameObject cubePrefab;

    void OnEnable()
    {
        trackedImageManager.trackedImagesChanged += OnChanged;
    }

    void OnDisable()
    {
        trackedImageManager.trackedImagesChanged -= OnChanged;
    }

    void OnChanged(ARTrackedImagesChangedEventArgs args)
    {
        foreach (var added in args.added)
        {
            SpawnCubeAtMarker(added);
        }

        foreach (var updated in args.updated)
        {
            UpdateCubeOnMarker(updated);
        }
    }

    void SpawnCubeAtMarker(ARTrackedImage trackedImage)
    {
        GameObject cube = Instantiate(cubePrefab, trackedImage.transform.position, trackedImage.transform.rotation);
        cube.transform.localScale = Vector3.one * 0.1f; // small cube
        trackedImage.gameObject.name = "MarkerCube_" + trackedImage.referenceImage.name;
        trackedImage.gameObject.AddComponent<MarkerObjectHolder>().spawnedCube = cube;
    }

    void UpdateCubeOnMarker(ARTrackedImage trackedImage)
    {
        var holder = trackedImage.GetComponent<MarkerObjectHolder>();
        if (holder != null && holder.spawnedCube != null)
        {
            // Follow marker
            holder.spawnedCube.transform.SetPositionAndRotation(
                trackedImage.transform.position,
                trackedImage.transform.rotation
            );
        }
    }
}

public class MarkerObjectHolder : MonoBehaviour
{
    public GameObject spawnedCube;
}
