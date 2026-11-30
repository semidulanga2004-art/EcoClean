using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Temporary Play Mode testing helpers. Scripts under Assets/Editor are excluded from player builds.</summary>
[InitializeOnLoad]
internal static class EcoCleanPlayModeTesting
{
    private const string GateMenuPath = "Tools/EcoClean/Testing/Unlock Area 2 Gate";
    private const string WasteMenuPath = "Tools/EcoClean/Testing/Reveal All Waste";
    private const string MarkerNamePrefix = "__EcoCleanDebugWasteMarker_";

    private sealed class WasteMarker
    {
        public WasteItem Waste;
        public Transform MarkerTransform;
        public float HeightOffset;
    }

    private static readonly List<WasteMarker> Markers = new List<WasteMarker>();
    private static bool markersVisible;
    private static Camera cachedCamera;

    static EcoCleanPlayModeTesting()
    {
        EditorApplication.update -= Update;
        EditorApplication.update += Update;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void Update()
    {
        if (!EditorApplication.isPlaying)
        {
            return;
        }

        if (markersVisible)
        {
            UpdateWasteMarkers();
        }
    }

    private static void ToggleWasteMarkers()
    {
        if (markersVisible)
        {
            markersVisible = false;
            ClearMarkers(false);
            Debug.Log("EcoClean testing: waste markers hidden.");
            return;
        }

        WasteItem[] wasteItems = Object.FindObjectsByType<WasteItem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        if (wasteItems.Length == 0)
        {
            Debug.LogWarning("EcoClean testing: no active WasteItem objects were found to reveal.");
            return;
        }

        markersVisible = true;
        for (int i = 0; i < wasteItems.Length; i++)
        {
            if (wasteItems[i] != null)
            {
                AddMarker(wasteItems[i]);
            }
        }

        UpdateWasteMarkers();
        Debug.Log("EcoClean testing: showing markers for " + Markers.Count + " active waste objects. Select Tools/EcoClean/Testing/Reveal All Waste again to hide them.");
    }

    private static void AddMarker(WasteItem waste)
    {
        GameObject markerObject = new GameObject(MarkerNamePrefix + waste.GetInstanceID())
        {
            hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
        };

        TextMesh label = markerObject.AddComponent<TextMesh>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        if (font != null)
        {
            label.font = font;
        }

        label.text = waste.category.ToString().ToUpperInvariant();
        label.fontSize = 56;
        label.characterSize = 0.16f;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.richText = false;
        label.color = GetCategoryColor(waste.category);

        MeshRenderer renderer = markerObject.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            if (label.font != null && label.font.material != null)
            {
                renderer.sharedMaterial = label.font.material;
            }

            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        Markers.Add(new WasteMarker
        {
            Waste = waste,
            MarkerTransform = markerObject.transform,
            HeightOffset = GetMarkerHeightOffset(waste)
        });
    }

    private static float GetMarkerHeightOffset(WasteItem waste)
    {
        Renderer[] renderers = waste.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return 1.15f;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return Mathf.Max(0.65f, bounds.max.y - waste.transform.position.y + 0.25f);
    }

    private static Color GetCategoryColor(WasteCategory category)
    {
        switch (category)
        {
            case WasteCategory.Plastic:
                return new Color(0.45f, 0.85f, 1f, 1f);
            case WasteCategory.Paper:
                return new Color(1f, 0.88f, 0.4f, 1f);
            case WasteCategory.Organic:
                return new Color(0.55f, 1f, 0.58f, 1f);
            default:
                return Color.white;
        }
    }

    private static void UpdateWasteMarkers()
    {
        if (cachedCamera == null)
        {
            cachedCamera = Camera.main;
        }

        for (int i = Markers.Count - 1; i >= 0; i--)
        {
            WasteMarker marker = Markers[i];
            if (marker.Waste == null || !marker.Waste.gameObject.activeInHierarchy || marker.MarkerTransform == null)
            {
                DestroyMarker(marker.MarkerTransform != null ? marker.MarkerTransform.gameObject : null, false);
                Markers.RemoveAt(i);
                continue;
            }

            Vector3 markerPosition = marker.Waste.transform.position + Vector3.up * marker.HeightOffset;
            marker.MarkerTransform.position = markerPosition;
            if (cachedCamera != null)
            {
                Vector3 towardCamera = cachedCamera.transform.position - markerPosition;
                if (towardCamera.sqrMagnitude > 0.0001f)
                {
                    marker.MarkerTransform.rotation = Quaternion.LookRotation(towardCamera);
                }
            }
        }

        if (Markers.Count == 0)
        {
            markersVisible = false;
        }
    }

    private static void ClearMarkers(bool immediate)
    {
        for (int i = Markers.Count - 1; i >= 0; i--)
        {
            Transform markerTransform = Markers[i].MarkerTransform;
            DestroyMarker(markerTransform != null ? markerTransform.gameObject : null, immediate);
        }

        Markers.Clear();
        cachedCamera = null;
    }

    private static void DestroyMarker(GameObject markerObject, bool immediate)
    {
        if (markerObject == null)
        {
            return;
        }

        if (immediate || !EditorApplication.isPlaying)
        {
            Object.DestroyImmediate(markerObject);
        }
        else
        {
            Object.Destroy(markerObject);
        }
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode)
        {
            markersVisible = false;
            ClearMarkers(true);
        }
    }

    [MenuItem(GateMenuPath, false, 210)]
    private static void UnlockArea2GateForTesting()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogWarning("EcoClean testing: enter Play Mode before unlocking the Area 2 gate.");
            return;
        }

        Area2EntranceGate gate = Object.FindFirstObjectByType<Area2EntranceGate>();
        if (gate == null)
        {
            Debug.LogWarning("EcoClean testing: no active Area2EntranceGate was found in the loaded scene.");
            return;
        }

        gate.Unlock();
        Debug.Log("EcoClean testing: Area 2 gate unlocked directly. Score, cleaning progress, and Victory flow were not changed.", gate);
    }

    [MenuItem(GateMenuPath, true)]
    private static bool ValidateUnlockArea2GateForTesting()
    {
        return EditorApplication.isPlaying;
    }

    [MenuItem(WasteMenuPath, false, 200)]
    private static void ToggleWasteMarkersFromMenu()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogWarning("EcoClean testing: enter Play Mode before revealing waste objects.");
            return;
        }

        ToggleWasteMarkers();
    }

    [MenuItem(WasteMenuPath, true)]
    private static bool ValidateToggleWasteMarkersFromMenu()
    {
        Menu.SetChecked(WasteMenuPath, markersVisible);
        return EditorApplication.isPlaying;
    }
}
