using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class Assignment3Controller : MonoBehaviour
{
    public enum GameState
    {
        SelectingPlane,
        WaitingForItemSelection,
        PlacingItem
    }

    [Header("AR References")]
    public ARRaycastManager raycastManager;
    public ARPlaneManager planeManager;
    public Camera arCamera;
    public MarkerManager markerManager;

    [Header("Placement Settings")]
    public float floatDistance = 0.5f;
    public float missYThreshold = -0.3f;

    [Header("Proxy Plane")]
    public GameObject proxyPlanePrefab;

    private GameState state = GameState.SelectingPlane;

    // Selected AR plane
    private ARPlane selectedPlane;
    private TrackableId selectedPlaneId;

    // Proxy plane
    private GameObject proxyPlaneInstance;
    private Collider proxyPlaneCollider;
    private Vector2 proxyHalfSize; // not heavily used now, but kept if you want bounds later

    // Current item
    private GameObject currentItem;
    private bool hasValidPlacementOnPlane;
    private float currentItemHalfHeight;

    static readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();

    private bool justStartedPlacing = false;

    void Start()
    {
        if (raycastManager == null) raycastManager = FindObjectOfType<ARRaycastManager>();
        if (planeManager == null) planeManager = FindObjectOfType<ARPlaneManager>();
        if (arCamera == null) arCamera = Camera.main;
        if (markerManager == null) markerManager = FindObjectOfType<MarkerManager>();

        state = GameState.SelectingPlane;
        Debug.Log("[A3] State: SelectingPlane – tap a plane to select build area.");
    }

    void Update()
    {
        bool tapHandledThisFrame = false;

        if (Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);

            if (touch.phase == TouchPhase.Began)
            {
                switch (state)
                {
                    case GameState.SelectingPlane:
                        TrySelectPlane(touch);
                        break;

                    case GameState.WaitingForItemSelection:
                        TrySelectPlacementSource(touch);
                        break;

                    case GameState.PlacingItem:
                        ConfirmPlacementOrMiss();
                        break;
                }

                // We reacted to this tap in this frame
                tapHandledThisFrame = true;
            }
        }

        // Only update floating/snap when we are NOT processing the tap
        // -> avoids instant snap on the same frame the item is spawned
        if (!tapHandledThisFrame && state == GameState.PlacingItem && currentItem != null)
        {
            UpdateFloatingOrOnPlane();
        }
    }

    // 1) SELECT PLANE
    void TrySelectPlane(Touch touch)
    {
        Vector2 screenPos = touch.position;

        if (raycastManager.Raycast(screenPos, hits, TrackableType.PlaneWithinPolygon))
        {
            var hit = hits[0];

            selectedPlaneId = hit.trackableId;
            selectedPlane = planeManager.GetPlane(selectedPlaneId);

            planeManager.requestedDetectionMode = PlaneDetectionMode.None;

            if (selectedPlane != null)
            {
                Debug.Log("[A3] Plane selected: " + selectedPlane.trackableId);

                HighlightSelectedPlane();
                CreateProxyPlane(hit.pose);

                HideAllARPlanes();

                state = GameState.WaitingForItemSelection;
                Debug.Log("[A3] State: WaitingForItemSelection – look at a marker and tap a station item.");
            }
        }
    }

    void HighlightSelectedPlane()
    {
        foreach (var plane in planeManager.trackables)
        {
            bool isSelected = plane == selectedPlane;
            plane.gameObject.SetActive(isSelected);

            if (isSelected)
            {
                var renderer = plane.GetComponentInChildren<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.enabled = true;
                    renderer.material.color = new Color(0f, 1f, 0f, 0.25f);
                }
            }
        }
    }

    void HideAllARPlanes()
    {
        foreach (var plane in planeManager.trackables)
            plane.gameObject.SetActive(false);
    }

    // 2) PICK A SOURCE ITEM (from station)
    void TrySelectPlacementSource(Touch touch)
    {
        if (markerManager != null && !markerManager.AnyMarkerDetected)
        {
            Debug.Log("[A3] No marker tracked – cannot pick items yet.");
            return;
        }

        Ray ray = arCamera.ScreenPointToRay(touch.position);
        if (Physics.Raycast(ray, out RaycastHit hit, 20f))
        {
            // Try on hit object, then on its parents
            var source =
                hit.collider.GetComponent<PlacementSource>() ??
                hit.collider.GetComponentInParent<PlacementSource>();

            Debug.Log("[A3] Raycast hit: " + hit.collider.name +
                    "  source? " + (source != null));

            if (source != null && source.placeablePrefab != null)
            {
                Debug.Log("[A3] Selected source " + source.name);
                StartPlacingItem(source.placeablePrefab);
            }
        }
        else
        {
            Debug.Log("[A3] Raycast hit nothing.");
        }
    }

    void StartPlacingItem(GameObject prefab)
    {
        if (prefab == null)
        {
            Debug.LogWarning("[A3] StartPlacingItem called with null prefab.");
            return;
        }

        // Spawn IN FRONT OF CAMERA
        Vector3 startPos = arCamera.transform.position + arCamera.transform.forward * floatDistance;
        Quaternion startRot = Quaternion.LookRotation(arCamera.transform.forward, Vector3.up);

        currentItem = Instantiate(prefab, startPos, startRot);

        Rigidbody rb = currentItem.GetComponent<Rigidbody>();
        if (rb == null) rb = currentItem.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;

        Renderer rend = currentItem.GetComponentInChildren<Renderer>();
        currentItemHalfHeight = rend != null ? rend.bounds.extents.y : 0.05f;

        hasValidPlacementOnPlane = false;
        state = GameState.PlacingItem;
    }

    // 3) UPDATE PLACEMENT
    void UpdateFloatingOrOnPlane()
    {
        if (proxyPlaneInstance == null || proxyPlaneCollider == null)
        {
            hasValidPlacementOnPlane = false;
            Vector3 floatFallback = arCamera.transform.position + arCamera.transform.forward * floatDistance;
            currentItem.transform.position = floatFallback;
            return;
        }

        // First frame after selecting an item: always float in front of camera
        if (justStartedPlacing)
        {
            justStartedPlacing = false;

            hasValidPlacementOnPlane = false;
            Vector3 floatPos = arCamera.transform.position + arCamera.transform.forward * floatDistance;
            currentItem.transform.position = floatPos;
            currentItem.transform.rotation =
                Quaternion.LookRotation(arCamera.transform.forward, Vector3.up);
            return;
        }

        // 🔽 existing snapping logic below this
        Vector2 center = new Vector2(Screen.width / 2f, Screen.height / 2f);
        Ray ray = arCamera.ScreenPointToRay(center);
        if (proxyPlaneCollider.Raycast(ray, out RaycastHit hitInfo, 20f))
        {
            hasValidPlacementOnPlane = true;

            Vector3 hitPos = hitInfo.point;
            float lift = currentItemHalfHeight > 0 ? currentItemHalfHeight : 0.05f;
            Vector3 finalPos = hitPos + proxyPlaneInstance.transform.up * lift;

            currentItem.transform.position = finalPos;
            currentItem.transform.rotation =
                Quaternion.LookRotation(proxyPlaneInstance.transform.forward,
                                        proxyPlaneInstance.transform.up);
        }
        else
        {
            hasValidPlacementOnPlane = false;
            Vector3 floatPos = arCamera.transform.position + arCamera.transform.forward * floatDistance;
            currentItem.transform.position = floatPos;
            currentItem.transform.rotation =
                Quaternion.LookRotation(arCamera.transform.forward, Vector3.up);
        }
    }


    // 4) CONFIRM / MISS
    void ConfirmPlacementOrMiss()
    {
        if (currentItem == null) return;

        if (hasValidPlacementOnPlane)
        {
            Debug.Log("[A3] Item placed on plane.");
            Rigidbody rb = currentItem.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.useGravity = false;
                rb.isKinematic = true;
            }
            currentItem = null;
            state = GameState.WaitingForItemSelection;
        }
        else
        {
            Debug.Log("[A3] Off-plane – item will fall and be removed.");
            StartCoroutine(FallAndRespawn(currentItem));
            currentItem = null;
            state = GameState.WaitingForItemSelection;
        }
    }

    System.Collections.IEnumerator FallAndRespawn(GameObject item)
    {
        if (item == null) yield break;

        Rigidbody rb = item.GetComponent<Rigidbody>();
        if (rb == null) yield break;

        rb.isKinematic = false;
        rb.useGravity = true;

        float startTime = Time.time;

        while (item != null && item.transform.position.y > missYThreshold && Time.time - startTime < 3f)
        {
            yield return null;
        }

        Debug.Log("[A3] Miss registered. (Later: respawn at marker source).");
        Destroy(item);
    }

    void CreateProxyPlane(Pose pose)
    {
        if (proxyPlanePrefab == null)
        {
            Debug.LogWarning("[A3] No proxyPlanePrefab assigned!");
            return;
        }

        if (proxyPlaneInstance != null)
        {
            Destroy(proxyPlaneInstance);
            proxyPlaneInstance = null;
            proxyPlaneCollider = null;
        }

        proxyPlaneInstance = Instantiate(proxyPlanePrefab, pose.position, pose.rotation);

        proxyPlaneCollider = proxyPlaneInstance.GetComponent<Collider>();
        if (proxyPlaneCollider == null)
        {
            Debug.LogWarning("[A3] Proxy plane has no collider – add BoxCollider or MeshCollider.");
        }

        // Optional: set half size using ARPlane size if you want bounds later
        if (selectedPlane != null)
        {
            Vector2 size = selectedPlane.size;
            proxyHalfSize = size * 0.5f;
            proxyPlaneInstance.transform.localScale =
                new Vector3(size.x / 10f, 1f, size.y / 10f);
        }
    }
}
