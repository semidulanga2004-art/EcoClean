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
    internal WasteItem HeldItem => held;
    private BeachBasket basket;
    private bool basketMode;

    internal void ToggleBasket()
    {
        if (basket == null || held || basket.HasItems || manager.InteractionBlocked) return;
        basketMode = !basketMode;
    }
    internal bool BasketMode => basketMode;
    private Transform originalParent;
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
        if (basketMode)
            return basket.Busy || (basket.HasItems && Nearest(bins)) || (basket.HasRoom && Nearest(items));
        return held ? Nearest(bins) != null : Nearest(items) != null;
    }

    internal void Initialize(SortingManager owner, PlayerMovement actor, AudioSource audioSource)
    {
        manager = owner;
        player = actor;
        var rig = actor.GetComponentInChildren<Animator>();
        if (rig && rig.isHuman)
        {
            if (!rig.TryGetComponent(out LitterCarryPose pose))
                pose = rig.gameObject.AddComponent<LitterCarryPose>();
            pose.Bind(this, actor);
            if (gameObject.scene.name == "Beach" && !actor.TryGetComponent<DiveOutfit>(out _))
                actor.gameObject.AddComponent<DiveOutfit>().Bind(actor, rig);
        }

        effects = audioSource;
        pickup = Resources.Load<AudioClip>("WastePickup");
        items = FindObjectsByType<WasteItem>(FindObjectsSortMode.None);
        bins = FindObjectsByType<SortingBin>(FindObjectsSortMode.None);
        if (gameObject.scene.name == "Gameplay_Level1_Repaired")
            ClearBuriedItems();
        puzzles = FindFirstObjectByType<PuzzleCentreController>();
        if (gameObject.scene.name == "Beach")
        {
            var models = gameObject.AddComponent<BeachModels>();
            basket = new BeachBasket(owner, actor.transform);
            actor.gameObject.AddComponent<BeachSoundscape>();
            var vessel = FindFirstObjectByType<Boat>();
            if (vessel) actor.gameObject.AddComponent<SeaCleanup>().Initialize(vessel, models);
        }
        if (gameObject.scene.name is "Beach" or "City" or "Gameplay_Level1_Repaired")
            gameObject.AddComponent<CleanupMap>().Initialize(owner, actor);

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
        prompt.fontSize = 29;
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
        ProcessInteraction(Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame);
    }

    private void ProcessInteraction(bool pressed)
    {
        if (!manager || !prompt) return;
        if (manager.InteractionBlocked || reservedFrame == Time.frameCount || (puzzles && puzzles.IsModalOpen))
        {
            prompt.text = "";
            return;
        }

        if (basket != null && Keyboard.current?.bKey.wasPressedThisFrame == true) ToggleBasket();
        if (basketMode)
        {
            prompt.text = basket.Interact(Nearest(items), Nearest(bins), pressed, effects, pickup);
            if (!basket.HasItems && prompt.text == "") prompt.text = "Basket empty   /   B to carry one item";
            basket.Animate();
            return;
        }

        if (!held)
        {
            var item = Nearest(items);
            prompt.text = item ? "Press E to Pick Up  ·  " + item.category : "";
            if (!pressed || !item) return;
            Take(item);
            pressed = false; // One action per key press.
        }

        var bin = Nearest(bins);
        prompt.text = held.category + "  ·  Press E near a bin to Sort" + (bin ? "  ·  " + bin.acceptsCategory + " bin" : "");
        if (pressed && bin && manager.Sort(held, bin))
        {
            held = null;
            disabledShapes.Clear();
            prompt.text = "";
        }
    }

    private T Nearest<T>(T[] candidates) where T : MonoBehaviour
    {
        Vector3 origin = player.transform.position + Vector3.up * 1.05f;
        float best = reach * reach;
        T nearest = null;
        foreach (T candidate in candidates)
        {
            if (!candidate || !candidate.isActiveAndEnabled) continue;
            var shape = candidate.GetComponent<Collider>();
            Vector3 point = shape && shape.enabled ? shape.bounds.center : candidate.transform.position;
            float distance = (point - origin).sqrMagnitude;
            if (distance >= best || (candidate is WasteItem item && !manager.CanCollect(item))) continue;
            if (Physics.Linecast(origin, point, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(candidate.transform)) continue;
            best = distance;
            nearest = candidate;
        }
        return nearest;
    }

    private void Take(WasteItem item)
    {
        held = item;
        held.enabled = false; // Reserve it, including against a worker already en route.
        originalParent = item.transform.parent;
        originalPosition = item.transform.position;
        originalRotation = item.transform.rotation;
        Vector3 center = item.TryGetComponent(out Collider shape) ? shape.bounds.center : originalPosition;
        foreach (var collider in item.GetComponentsInChildren<Collider>())
        {
            if (!collider.enabled) continue;
            disabledShapes.Add(collider);
            collider.enabled = false;
        }
        item.transform.SetParent(player.transform, true);
        item.transform.position += player.transform.position + Vector3.up * 1.05f
            + player.transform.forward * .55f + player.transform.right * .34f - center;
        if (manager.feedbackText) manager.feedbackText.text = "";
        if (pickup) effects.PlayOneShot(pickup);
    }

    private void OnDisable()
    {
        basket?.Restore();
        if (prompt) prompt.text = "";
        if (!held) return;
        held.transform.SetParent(originalParent, true);
        held.transform.SetPositionAndRotation(originalPosition, originalRotation);
        foreach (var shape in disabledShapes) if (shape) shape.enabled = true;
        disabledShapes.Clear();
        held.enabled = true;
        held = null;
    }
}
