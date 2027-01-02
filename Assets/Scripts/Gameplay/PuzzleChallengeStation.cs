using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Exploration-gated access to a one-time, level-specific worker challenge.</summary>
public sealed class PuzzleChallengeStation : MonoBehaviour
{
    private PuzzleCentreController centre;
    private string workerId;
    private string workerName;
    private TextMesh label;
    private PlayerMovement player;
    private PuzzleCentreController puzzleCentre;
    private bool shownNearby;

    public void Initialize(PuzzleCentreController owner, string id, string displayName, TextMesh sign)
    {
        centre = owner;
        workerId = id;
        workerName = displayName;
        label = sign;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (player == null) player = FindFirstObjectByType<PlayerMovement>();
        if (puzzleCentre == null) puzzleCentre = FindFirstObjectByType<PuzzleCentreController>();
        float distance = player ? Vector3.Distance(player.transform.position, transform.position) : float.MaxValue;
        // Keep E available for litter along the edge of a helper station.
        bool nearby = distance <= 3.5f && (distance <= 1.2f || !SortingManager.Instance ||
            !SortingManager.Instance.HasSortingTarget);
        if (nearby) WastePickupController.ReserveInteraction();
        if (nearby != shownNearby && label != null)
        {
            label.text = nearby ? "HELPER CHALLENGE\nPRESS E" : "HELPER\nCHALLENGE";
            shownNearby = nearby;
        }
        if (puzzleCentre != null && puzzleCentre.IsModalOpen) return;
        Keyboard keyboard = Keyboard.current;
        if (nearby && keyboard != null && keyboard.eKey.wasPressedThisFrame && centre != null)
        {
            if (EcoProgressSave.IsWorkerChallengeUnlocked(workerId))
                centre.ShowWorkerUnlocked(workerId, workerName);
            else centre.StartWorkerChallenge(workerId, workerName);
        }
    }
}
