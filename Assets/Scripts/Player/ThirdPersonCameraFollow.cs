using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TouchControl = UnityEngine.InputSystem.Controls.TouchControl;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

[RequireComponent(typeof(Camera))]
public sealed class ThirdPersonCameraFollow : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;

    [Header("Orbit")]
    [SerializeField, Min(0f)] private float cameraDistance = 5f;
    [SerializeField, Range(-89f, 89f)] private float verticalAngle = 13.4f;
    [SerializeField, Min(0f)] private float mouseSensitivity = 0.12f;
    [SerializeField, Range(-89f, 89f)] private float minimumVerticalAngle = -8f;
    [SerializeField, Range(-89f, 89f)] private float maximumVerticalAngle = 65f;
    [Header("Water")]
    [Tooltip("Keeps the camera this far from the water surface so the view is never cut by it.")]
    [SerializeField, Min(0f)] private float waterSurfaceClearance = 0.45f;

    [Header("Smoothing")]
    [SerializeField, Min(0f)] private float followSmoothing = 0.15f;
    [SerializeField, Min(0f)] private float rotationSmoothing = 0.12f;

    [Header("Walls")]
    [Tooltip("Radius used to keep the camera out of walls and ceilings.")]
    [SerializeField, Min(0.05f)] private float collisionRadius = 0.25f;

    private readonly RaycastHit[] obstacleHits = new RaycastHit[16];
    private bool cameraObstructed;
    private Vector3 positionSmoothVelocity;
    private float yaw;
    private int trackedTouchId = -1;
    private Vector2 lastTouchPosition;
    private bool blockTouchInputUntilRelease;
    private bool warnedAboutTarget;
    private bool wantsCursorCaptured = true;
    private PointerEventData centreProbe;
    private readonly System.Collections.Generic.List<RaycastResult> uiHits = new System.Collections.Generic.List<RaycastResult>();

    private void Awake()
    {
        if (target == null)
        {
            WarnAboutTarget();
            return;
        }

        Vector3 planarForward = Vector3.ProjectOnPlane(target.forward, Vector3.up);
        if (planarForward.sqrMagnitude > 0.0001f)
        {
            yaw = Mathf.Atan2(planarForward.x, planarForward.z) * Mathf.Rad2Deg;
        }

        verticalAngle = Mathf.Clamp(verticalAngle, minimumVerticalAngle, maximumVerticalAngle);
        SnapToTarget();
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            WarnAboutTarget();
            return;
        }

        bool touchInputActive = ReadTouchOrbit();
        if (!touchInputActive)
        {
            ReadMouseOrbit();
        }

        Vector3 desiredPosition = GetDesiredPosition();
        Vector3 smoothed = Vector3.SmoothDamp(
            transform.position,
            desiredPosition,
            ref positionSmoothVelocity,
            followSmoothing,
            Mathf.Infinity,
            Time.deltaTime);
        // Never let smoothing lag the camera behind a wall: snap in when the wall is closer.
        transform.position = cameraObstructed &&
                             (smoothed - target.position).sqrMagnitude > (desiredPosition - target.position).sqrMagnitude
            ? desiredPosition
            : smoothed;

        Vector3 lookDirection = target.position - transform.position;
        if (lookDirection.sqrMagnitude < 0.0001f)
        {
            return;
        }

        Quaternion desiredRotation = Quaternion.LookRotation(lookDirection, Vector3.up);
        float rotationBlend = rotationSmoothing <= 0f
            ? 1f
            : 1f - Mathf.Exp(-Time.deltaTime / rotationSmoothing);
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, rotationBlend);
    }

    private void OnDisable()
    {
        trackedTouchId = -1;
        blockTouchInputUntilRelease = false;
        // Menus and other scenes need the cursor back.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void ReadMouseOrbit()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            return;
        }

        UpdateCursorCapture(mouse);
        bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        // Captured cursor: moving the mouse looks around. Free cursor: right-drag still looks around.
        if (Cursor.lockState == CursorLockMode.Locked || (mouse.rightButton.isPressed && !pointerOverUi))
        {
            ApplyOrbitDelta(mouse.delta.ReadValue());
        }
    }

    // Mouse look captures the cursor. Esc frees it and a click in the world captures it again.
    // A dialog over the screen centre frees it too, so its buttons can be clicked; it is captured again once the dialog closes.
    private void UpdateCursorCapture(Mouse mouse)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) wantsCursorCaptured = false;
        else if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked &&
                 !(EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())) wantsCursorCaptured = true;

        bool capture = wantsCursorCaptured && !DialogCoversScreenCentre();        Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !capture;
    }

    private bool DialogCoversScreenCentre()
    {
        EventSystem events = EventSystem.current;
        if (events == null) return false;
        centreProbe ??= new PointerEventData(events);
        centreProbe.position = new Vector2(Screen.width * .5f, Screen.height * .5f);
        uiHits.Clear();
        events.RaycastAll(centreProbe, uiHits);
        // A dialog has a visible panel. Floating text (feedback lines) and invisible overlays (fades at alpha 0) don't count.
        foreach (RaycastResult hit in uiHits)
            if (hit.gameObject.TryGetComponent(out UnityEngine.UI.Graphic g) && !(g is TMPro.TMP_Text) && !(g is UnityEngine.UI.Text) &&
                g.color.a * g.canvasRenderer.GetInheritedAlpha() > .05f)
                return true;
        return false;
    }

    private bool ReadTouchOrbit()
    {
        Touchscreen touchscreen = Touchscreen.current;
        if (touchscreen == null)
        {
            trackedTouchId = -1;
            blockTouchInputUntilRelease = false;
            return false;
        }

        int activeTouchCount = 0;
        TouchControl activeTouch = null;
        foreach (TouchControl touch in touchscreen.touches)
        {
            TouchPhase phase = touch.phase.ReadValue();
            if (!IsTouchActive(phase))
            {
                continue;
            }

            activeTouchCount++;
            activeTouch = touch;
        }

        if (blockTouchInputUntilRelease)
        {
            if (activeTouchCount == 0)
            {
                blockTouchInputUntilRelease = false;
            }

            return activeTouchCount > 0;
        }

        if (activeTouchCount > 1)
        {
            trackedTouchId = -1;
            blockTouchInputUntilRelease = true;
            return true;
        }

        if (trackedTouchId >= 0)
        {
            TouchControl trackedTouch = FindTouch(touchscreen, trackedTouchId);
            if (trackedTouch == null)
            {
                trackedTouchId = -1;
                return activeTouchCount > 0;
            }

            TouchPhase phase = trackedTouch.phase.ReadValue();
            if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled || phase == TouchPhase.None)
            {
                trackedTouchId = -1;
                return true;
            }

            if (phase == TouchPhase.Moved)
            {
                Vector2 touchPosition = trackedTouch.position.ReadValue();
                ApplyOrbitDelta(touchPosition - lastTouchPosition);
                lastTouchPosition = touchPosition;
            }

            return true;
        }

        // Only start tracking on the exact began frame. Never take over a touch that
        // began on the left movement area or over interactive UI.
        if (activeTouchCount == 1 && activeTouch != null &&
            activeTouch.phase.ReadValue() == TouchPhase.Began)
        {
            int touchId = activeTouch.touchId.ReadValue();
            Vector2 startPosition = activeTouch.startPosition.ReadValue();
            bool startedOnRightHalf = startPosition.x >= Screen.width * 0.5f;
            bool startedOverUi = EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject(touchId);

            if (!startedOnRightHalf || startedOverUi)
            {
                blockTouchInputUntilRelease = true;
                return true;
            }

            trackedTouchId = touchId;
            lastTouchPosition = activeTouch.position.ReadValue();
            return true;
        }

        // A touch already in progress without a recorded Began phase is ignored.
        return activeTouchCount > 0;
    }

    private static bool IsTouchActive(TouchPhase phase)
    {
        return phase == TouchPhase.Began || phase == TouchPhase.Moved || phase == TouchPhase.Stationary;
    }

    private static TouchControl FindTouch(Touchscreen touchscreen, int touchId)
    {
        foreach (TouchControl touch in touchscreen.touches)
        {
            if (touch.touchId.ReadValue() == touchId && IsTouchActive(touch.phase.ReadValue()))
            {
                return touch;
            }
        }

        return null;
    }

    private void ApplyOrbitDelta(Vector2 delta)
    {
        yaw += delta.x * mouseSensitivity;
        verticalAngle = Mathf.Clamp(
            verticalAngle - delta.y * mouseSensitivity,
            minimumVerticalAngle,
            maximumVerticalAngle);
    }

    private Vector3 GetDesiredPosition()
    {
        float safeDistance = Mathf.Max(0.01f, cameraDistance);
        float groundHeight = GetGroundHeight();
        float minimumSafeAngle = Mathf.Asin(
            Mathf.Clamp((groundHeight + 0.25f - target.position.y) / safeDistance, -0.99f, 0.99f))
            * Mathf.Rad2Deg;
        float safeVerticalAngle = Mathf.Max(verticalAngle, minimumSafeAngle);
        Quaternion orbitRotation = Quaternion.Euler(safeVerticalAngle, yaw, 0f);
        Vector3 desiredPosition = target.position + orbitRotation * (Vector3.back * safeDistance);

        // Keep the camera above the Player root even if target height or orbit distance changes.
        desiredPosition.y = Mathf.Max(desiredPosition.y, groundHeight + 0.25f);

        // In water, stay on the same side of the surface as the player's head: above it while
        // swimming at the surface, below it while diving.
        if (WaterZone.TryGetSurface(target.position, out float surfaceY))
        {
            // The target sits near the shoulders, just under the surface while floating.
            desiredPosition.y = target.position.y > surfaceY - 0.4f
                ? Mathf.Max(desiredPosition.y, surfaceY + waterSurfaceClearance)
                : Mathf.Min(desiredPosition.y, surfaceY - waterSurfaceClearance);
        }

        return PullInFrontOfWalls(desiredPosition);
    }

    // Keeps walls, ceilings and buildings from coming between the player and the camera.
    // Moving bodies (vehicles, people) and triggers are ignored so the camera does not jitter.
    private Vector3 PullInFrontOfWalls(Vector3 desiredPosition)
    {
        Vector3 offset = desiredPosition - target.position;
        float distance = offset.magnitude;
        cameraObstructed = false;
        if (distance < 0.01f) return desiredPosition;

        Vector3 direction = offset / distance;
        int count = Physics.SphereCastNonAlloc(target.position, collisionRadius, direction, obstacleHits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = distance;
        Transform playerRoot = target.root;
        for (int i = 0; i < count; i++)
        {
            Collider hit = obstacleHits[i].collider;
            if (hit.attachedRigidbody != null || hit.transform.root == playerRoot) continue;
            if (obstacleHits[i].distance <= 0f) continue;
            nearest = Mathf.Min(nearest, obstacleHits[i].distance);
        }

        cameraObstructed = nearest < distance;
        return cameraObstructed ? target.position + direction * Mathf.Max(0.3f, nearest - 0.05f) : desiredPosition;
    }

    private float GetGroundHeight()
    {
        return target.parent != null
            ? target.parent.position.y
            : target.position.y - target.localPosition.y;
    }

    private void SnapToTarget()
    {
        transform.position = GetDesiredPosition();
        Vector3 lookDirection = target.position - transform.position;
        if (lookDirection.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(lookDirection, Vector3.up);
        }

        positionSmoothVelocity = Vector3.zero;
    }

    private void WarnAboutTarget()
    {
        if (warnedAboutTarget)
        {
            return;
        }

        Debug.LogWarning(
            "ThirdPersonCameraFollow has no CameraTarget assigned. The camera will remain at its current transform.",
            this);
        warnedAboutTarget = true;
    }
}
