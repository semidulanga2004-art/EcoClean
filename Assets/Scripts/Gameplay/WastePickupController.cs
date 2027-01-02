using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class WastePickupController : MonoBehaviour
{
    [SerializeField, Min(.5f)] private float reach = 2.4f;
    private static int reservedFrame = -1;
    private SortingManager manager;
    private PlayerMovement player;
    private WasteItem[] items;
    private SortingBin[] bins;
    private WasteItem held;
    private BeachBasket basket;
    private bool basketMode = true;
    private bool UsingBasket => basket != null && basketMode;
    internal bool HasItem => held || basket?.HasItems == true;
    private SeaCleanup sea;
    private const float LiftTime = .42f, TossTime = .38f;
    private LitterCarryPose pose;
    private Vector3 pickupCentre, centreOffset, tossStart, tossEnd;
    private Quaternion tossRotation, modelTilt;
    private SortingBin destination;
    private Vector3 originalScale;
    private float lift, toss, halfWidth, carryScale, scaleFactor;
    private Vector3 originalPosition;
    private Quaternion originalRotation;
    private readonly List<Collider> disabledShapes = new();
    private AudioSource effects;
    private AudioClip pickup;
    private TMP_Text prompt;
    private PuzzleCentreController puzzles;

    // Hidden waste and helper stations handle E during Update, before our LateUpdate.
    internal static void ReserveInteraction() => reservedFrame = Time.frameCount;

    internal bool HasSortingTarget()
    {
        if (UsingBasket)
            return basket.Busy || (basket.HasItems && Nearest(bins)) || (basket.HasRoom && Nearest(items));
        return held ? Nearest(bins) != null : Nearest(items) != null;
    }

    internal void Initialize(SortingManager owner, PlayerMovement actor, AudioSource audioSource)
    {
        manager = owner;
        player = actor;
        var animator = player.GetComponentInChildren<Animator>();
        if (animator && animator.isHuman)
            pose = animator.GetComponent<LitterCarryPose>() ?? animator.gameObject.AddComponent<LitterCarryPose>();
        effects = audioSource;
        if (gameObject.scene.name == "Beach") basket = new BeachBasket(manager,player.transform,pose);
        pickup = Resources.Load<AudioClip>("WastePickup");
        items = FindObjectsByType<WasteItem>(FindObjectsSortMode.None);
        bins = FindObjectsByType<SortingBin>(FindObjectsSortMode.None);
        if (gameObject.scene.name == "Gameplay_Level1_Repaired")
            ClearBuriedItems();
        puzzles = FindFirstObjectByType<PuzzleCentreController>();

        var hud = new GameObject("Carry HUD", typeof(Canvas), typeof(CanvasScaler));
        hud.transform.SetParent(transform, false);
        var canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 4;
        var scale = hud.GetComponent<CanvasScaler>();
        scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scale.referenceResolution = new Vector2(1600, 900);
        scale.matchWidthOrHeight = .5f;
        prompt = new GameObject("Carry prompt", typeof(TextMeshProUGUI), typeof(Shadow)).GetComponent<TMP_Text>();
        prompt.transform.SetParent(hud.transform, false);
        prompt.raycastTarget = false;
        prompt.alignment = TextAlignmentOptions.Center;
        prompt.enableAutoSizing = true;
        prompt.fontSizeMin = 18;
        prompt.fontSizeMax = 29;
        prompt.fontStyle = FontStyles.Bold;
        var rect = prompt.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0);
        rect.sizeDelta = new Vector2(900, 60);
        rect.anchoredPosition = new Vector2(0, 116);
        prompt.text = "";
    }

    // Some legacy click targets are embedded in scenery. Keep their identity and area.
    private void ClearBuriedItems()
    {
        Physics.SyncTransforms();
        foreach (var item in items)
        {
            if (!item.TryGetComponent(out Collider shape)) continue;
            Vector3 center = shape.bounds.center;
            bool buried = false;
            foreach (var hit in Physics.OverlapSphere(center, .025f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(item.transform) && hit.bounds.max.y > center.y + .4f)
                    buried = true;
            if (!buried) continue;
            for (int step = 0; step < 48; step++)
            {
                Vector3 offset = Quaternion.Euler(0, step * 30f, 0) * Vector3.forward * (1f + step / 12 * .65f);
                Vector3 point = item.transform.position + offset;
                if (Physics.CheckCapsule(point + Vector3.up * .4f, point + Vector3.up * 1.3f,
                    .35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(point + Vector3.up * .3f, Vector3.down, out var floor, .65f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || floor.normal.y < .85f) continue;
                item.transform.position += offset;
                break;
            }
        }
    }

    private void LateUpdate()
    {
        basket?.Animate();
        if (held && player) AnimateItem();
        ProcessInteraction(Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame);
    }

    private void ProcessInteraction(bool pressed)
    {
        if (!manager || !prompt) return;
        if (!sea && manager.gameObject.scene.name == "Beach") sea = player.GetComponent<SeaCleanup>();
        if (sea && sea.HandlingBag) { prompt.text = ""; return; }
        if (destination || manager.InteractionBlocked || reservedFrame == Time.frameCount || (puzzles && puzzles.IsModalOpen))
        {
            prompt.text = "";
            return;
        }

        if (basket != null && !HasItem && Keyboard.current?.bKey.wasPressedThisFrame == true)
        {
            basketMode = !basketMode;
            if (manager.feedbackText) manager.feedbackText.text = basketMode ? "Basket on" : "Single item";
        }
        if (UsingBasket)
        {
            prompt.text = basket.Interact(basket.HasRoom ? Nearest(items) : null,
                basket.HasItems ? Nearest(bins) : null,pressed,effects,pickup);
            return;
        }

        if (!held)
        {
            var item = Nearest(items);
            prompt.text = item ? "E   Collect " + item.category : "";
            if (!pressed || !item) return;
            Take(item);
            pressed = false;
        }

        var bin = Nearest(bins);
        prompt.text = bin && MatchesHeld(bin) ? $"E   Sort {held.category}" : held.category.ToString();
        // A second press during the lift can start the throw from its current position.
        if (!pressed || !bin) return;
        if (!MatchesHeld(bin))
        {
            // Keep the item in hand. The manager owns wrong-bin penalties and area hints.
            manager.Sort(held, bin);
            return;
        }

        destination = bin;
        toss = 0;
        tossStart = held.transform.position + held.transform.rotation * (centreOffset * scaleFactor);
        tossRotation = held.transform.rotation;
        if (bin.TryGetComponent(out Collider shape))
            tossEnd = shape.bounds.center + Vector3.up * (shape.bounds.extents.y - .12f);
        else tossEnd = bin.transform.position + Vector3.up * .6f;
        prompt.text = "";
    }

    private void AnimateItem()
    {
        Transform body = player.transform;
        if (destination)
        {
            toss = Mathf.Min(1, toss + Time.deltaTime / TossTime);
            Vector3 arc = Vector3.Lerp(tossStart, tossEnd, toss) + Vector3.up * (2.6f * toss * (1 - toss));
            Place(arc, Quaternion.AngleAxis(135 * toss, body.right) * tossRotation);
            if (pose)
            {
                if (toss < .32f) pose.Reach(body, arc, halfWidth);
                else pose.Release();
            }
            if (toss < 1) return;
            var bin = destination;
            destination = null;
            if (manager.Sort(held, bin))
            {
                held = null;
                disabledShapes.Clear();
                ReserveInteraction();
            }
            return;
        }

        lift = Mathf.Min(1, lift + Time.deltaTime / LiftTime);
        float t = Mathf.SmoothStep(0, 1, lift);
        Vector3 grip = body.position + body.forward * .45f + body.right * .09f
                       + Vector3.up * (1.06f + .018f * Mathf.Sin(Time.time * 5f));
        Vector3 centre = Vector3.Lerp(pickupCentre, grip, t) + Vector3.up * (.18f * Mathf.Sin(t * Mathf.PI));
        scaleFactor = Mathf.Lerp(1, carryScale, t);
        held.transform.localScale = originalScale * scaleFactor;
        Place(centre, Quaternion.Slerp(originalRotation, body.rotation * modelTilt, t));
        if (pose) pose.Reach(body, centre, halfWidth);
    }

    private void Place(Vector3 centre, Quaternion rotation)
    {
        held.transform.SetPositionAndRotation(centre - rotation * (centreOffset * scaleFactor), rotation);
    }

    private bool MatchesHeld(SortingBin bin) => held && held.category == bin.acceptsCategory &&
        (basket != null || (held.area == bin.area && held.cityZone == bin.cityZone));

    private T Nearest<T>(T[] candidates) where T : MonoBehaviour
    {
        Vector3 origin = player.transform.position + Vector3.up * 1.05f;
        float best = reach * reach;
        bool foundMatch = false;
        T nearest = null;
        foreach (T candidate in candidates)
        {
            if (!candidate || !candidate.isActiveAndEnabled) continue;
            var shape = candidate.GetComponent<Collider>();
            Vector3 point = shape && shape.enabled ? shape.bounds.center : candidate.transform.position;
            // Measure reach along the ground, including when standing on a raised boardwalk.
            var delta = point - origin;
            if (Mathf.Abs(delta.y) > 2.1f) continue;
            float distance = delta.x * delta.x + delta.z * delta.z;
            if (distance > reach * reach || (candidate is WasteItem item && !manager.CanCollect(item))) continue;
            // Prefer a reachable matching bin even when a different bin is closer.
            bool matches = candidate is SortingBin bin && (UsingBasket
                ? basket.AcceptsCargo(bin)
                : MatchesHeld(bin));
            if ((foundMatch && !matches) || (matches == foundMatch && distance > best)) continue;
            // Aim above ground clutter. Keep tall walls and solid scenery blocking interaction.
            Vector3 aim = point;
            aim.y = Mathf.Max(point.y + .15f, origin.y - .25f);
            if (Physics.Linecast(origin, aim, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(candidate.transform) && !hit.transform.IsChildOf(player.transform)) continue;
            foundMatch = matches;
            best = distance;
            nearest = candidate;
        }
        return nearest;
    }

    private void Take(WasteItem item)
    {
        held = item;
        held.enabled = false; // Reserve it, including against a worker already en route.
        lift = 0;
        originalPosition = item.transform.position;
        originalRotation = item.transform.rotation;
        // Preserve the imported mesh's up axis, especially for the park cups.
        modelTilt = Quaternion.Inverse(Quaternion.Euler(0, originalRotation.eulerAngles.y, 0)) * originalRotation;
        // Some park colliders extend well above the visible mesh. Grip the artwork itself.
        var meshes = item.GetComponentsInChildren<MeshRenderer>();
        var bounds = meshes.Length > 0 ? meshes[0].bounds : new Bounds(originalPosition, Vector3.one * .3f);
        for (int i = 1; i < meshes.Length; i++) bounds.Encapsulate(meshes[i].bounds);
        pickupCentre = bounds.center;
        centreOffset = Quaternion.Inverse(originalRotation) * (pickupCentre - originalPosition);
        originalScale = item.transform.localScale;
        float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        carryScale = Mathf.Min(1, .55f / Mathf.Max(.01f, size));
        halfWidth = bounds.extents.x * carryScale;
        foreach (var collider in item.GetComponentsInChildren<Collider>())
        {
            if (!collider.enabled) continue;
            disabledShapes.Add(collider);
            collider.enabled = false;
        }
        if (pose) pose.Reach(player.transform, pickupCentre, halfWidth);
        if (manager.feedbackText) manager.feedbackText.text = "";
        if (pickup) effects.PlayOneShot(pickup);
    }

    private void OnDisable()
    {
        basket?.Restore();
        if (prompt) prompt.text = "";
        if (pose) pose.Release();
        if (!held) return;
        destination = null;
        held.transform.localScale = originalScale;
        held.transform.SetPositionAndRotation(originalPosition, originalRotation);
        foreach (var shape in disabledShapes) if (shape) shape.enabled = true;
        disabledShapes.Clear();
        held.enabled = true;
        held = null;
    }
}
