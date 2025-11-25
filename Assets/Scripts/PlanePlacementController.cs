using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
public class PlanePlacementController : MonoBehaviour
{
    [Header("Refs")]
    public ARRaycastManager raycastManager;
    public ARPlaneManager planeManager;
    public Camera arCamera;

    [Header("Placement")]
    public GameObject placeablePrefab;

    private static List<ARRaycastHit> hits = new List<ARRaycastHit>();
    private GameObject spawnedObject;
  
    void Update()
    {
        if (Input.touchCount == 0) return;
        var touch = Input.GetTouch(0);
        if (touch.phase != TouchPhase.Began) return;

        if (raycastManager.Raycast(touch.position, hits, TrackableType.PlaneWithinPolygon))
        {
            var pose = hits[0].pose;
            
            const float heightOffset = 0.05f;

            Vector3 spawnPos = pose.position + pose.up * heightOffset;

            if (spawnedObject == null)
            {
                spawnedObject = Instantiate(placeablePrefab, spawnPos, pose.rotation);
            }
            else
            {
                spawnedObject.transform.SetPositionAndRotation(spawnPos, pose.rotation);
            }
        }
    }
}
