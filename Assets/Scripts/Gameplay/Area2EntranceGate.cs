using UnityEngine;

/// <summary>Starts locked on every scene load and opens the hinged entrance after Area 1 completion.</summary>
public sealed class Area2EntranceGate : MonoBehaviour
{
    [Header("Gate References")]
    [SerializeField] private BoxCollider gateBarrier;
    [SerializeField] private Transform leftGateLeaf;
    [SerializeField] private Transform rightGateLeaf;
    [SerializeField] private TextMesh stateLabel;

    [Header("Opening Animation")]
    [SerializeField, Min(0.1f)] private float openAngle = 95f;
    [SerializeField, Min(0.05f)] private float openDuration = 1.2f;
    [SerializeField, Range(0.1f, 0.95f)] private float clearBarrierAt = 0.78f;

    private Quaternion leftClosedRotation;
    private Quaternion rightClosedRotation;
    private Quaternion leftOpenRotation;
    private Quaternion rightOpenRotation;
    private float openingElapsed;
    private bool opening;

    public bool IsUnlocked { get; private set; }
    public bool IsAnimating => opening;

    private void Awake()
    {
        ResolveReferences();
        if (leftGateLeaf != null)
        {
            leftClosedRotation = leftGateLeaf.localRotation;
            leftOpenRotation = leftClosedRotation * Quaternion.Euler(0f, openAngle, 0f);
            leftGateLeaf.localRotation = leftClosedRotation;
        }
        if (rightGateLeaf != null)
        {
            rightClosedRotation = rightGateLeaf.localRotation;
            rightOpenRotation = rightClosedRotation * Quaternion.Euler(0f, -openAngle, 0f);
            rightGateLeaf.localRotation = rightClosedRotation;
        }

        // Serialized prefab values and Editor test state never carry into a new Gameplay scene.
        SetLockedVisuals();
    }

    private void Update()
    {
        if (!opening) return;

        openingElapsed += Time.deltaTime;
        float blend = Mathf.Clamp01(openingElapsed / openDuration);
        if (leftGateLeaf != null) leftGateLeaf.localRotation = Quaternion.Slerp(leftClosedRotation, leftOpenRotation, blend);
        if (rightGateLeaf != null) rightGateLeaf.localRotation = Quaternion.Slerp(rightClosedRotation, rightOpenRotation, blend);

        if (blend >= clearBarrierAt && gateBarrier != null) gateBarrier.enabled = false;
        if (blend >= 1f)
        {
            if (gateBarrier != null) gateBarrier.enabled = false;
            opening = false;
        }
    }

    /// <summary>Begins the visible opening motion once. The barrier remains until the leaves clear the doorway.</summary>
    public void Unlock()
    {
        if (IsUnlocked) return;
        IsUnlocked = true;
        openingElapsed = 0f;
        opening = leftGateLeaf != null || rightGateLeaf != null;
        SetUnlockedVisuals();
        if (!opening && gateBarrier != null) gateBarrier.enabled = false;
    }

    private void ResolveReferences()
    {
        if (gateBarrier == null) gateBarrier = FindChild("GateBarrier")?.GetComponent<BoxCollider>() ?? GetComponent<BoxCollider>();
        if (leftGateLeaf == null) leftGateLeaf = FindChild("LeftGateLeaf");
        if (rightGateLeaf == null) rightGateLeaf = FindChild("RightGateLeaf");
        if (stateLabel == null)
        {
            Transform label = FindChild("GateStateLabel");
            stateLabel = label != null ? label.GetComponent<TextMesh>() : GetComponentInChildren<TextMesh>(true);
        }

        if (gateBarrier == null || leftGateLeaf == null || rightGateLeaf == null || stateLabel == null)
            Debug.LogWarning("Area2EntranceGate has missing references. Check the GateBarrier, hinged leaves and GateStateLabel in the gate prefab.", this);
    }

    private Transform FindChild(string childName)
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        foreach (Transform child in children) if (child != transform && child.name == childName) return child;
        return null;
    }

    private void SetLockedVisuals()
    {
        IsUnlocked = false;
        opening = false;
        if (gateBarrier != null) gateBarrier.enabled = true;
        if (stateLabel != null)
        {
            stateLabel.text = "AREA 2 LOCKED";
            stateLabel.color = new Color(1f, 0.78f, 0.28f, 1f);
        }
    }

    private void SetUnlockedVisuals()
    {
        if (stateLabel != null)
        {
            stateLabel.text = "AREA 2 OPEN";
            stateLabel.color = new Color(0.35f, 0.95f, 0.55f, 1f);
        }
    }
}
