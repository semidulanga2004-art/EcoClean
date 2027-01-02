using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Persistent hidden rubbish collectible exposed only by its purchased search-area clue.</summary>
public sealed class HiddenWasteCollectible : MonoBehaviour
{
    private string levelId;
    private Renderer[] itemRenderers;
    private TextMesh prompt;
    private LineRenderer searchArea;
    private Material searchAreaMaterial;
    private PlayerMovement player;
    private PuzzleCentreController puzzleCentre;

    public void Initialize(string id, Renderer[] renderers, TextMesh text, Vector3 areaCenter, float areaRadius)
    {
        levelId = id;
        itemRenderers = renderers;
        prompt = text;
        searchArea = gameObject.AddComponent<LineRenderer>();
        searchArea.useWorldSpace = true;
        searchArea.loop = true;
        searchArea.positionCount = 64;
        searchArea.widthMultiplier = .14f;
        searchArea.numCapVertices = 3;
        Shader lineShader = Shader.Find("Sprites/Default");
        if (lineShader != null)
        {
            searchAreaMaterial = new Material(lineShader);
            searchArea.material = searchAreaMaterial;
        }
        else searchArea.enabled = false;
        searchArea.startColor = searchArea.endColor = new Color(.35f, .95f, .62f, .9f);
        float radius = Mathf.Max(2f, areaRadius);
        for (int i = 0; i < searchArea.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / searchArea.positionCount;
            searchArea.SetPosition(i, areaCenter + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
        }
        searchArea.enabled = EcoProgressSave.HasHiddenWasteClue(levelId);
        SetWasteVisible(false);
        if (prompt != null) prompt.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (EcoProgressSave.HasFoundHiddenWaste(levelId)) { Destroy(gameObject); return; }
        if (player == null) player = FindFirstObjectByType<PlayerMovement>();
        if (puzzleCentre == null) puzzleCentre = FindFirstObjectByType<PuzzleCentreController>();
        bool clueShown = EcoProgressSave.HasHiddenWasteClue(levelId);
        bool close = clueShown && player != null && Vector3.Distance(player.transform.position, transform.position) <= 2f &&
            (puzzleCentre == null || !puzzleCentre.IsModalOpen);
        if (close) WastePickupController.ReserveInteraction();
        if (searchArea != null) searchArea.enabled = clueShown;
        SetWasteVisible(clueShown && close);
        if (prompt != null)
        {
            prompt.gameObject.SetActive(close);
            if (close) prompt.text = "HIDDEN RUBBISH\nPRESS E TO COLLECT";
        }
        Keyboard keyboard = Keyboard.current;
        if (close && keyboard != null && keyboard.eKey.wasPressedThisFrame && EcoProgressSave.MarkHiddenWasteFound(levelId))
        {
            if (prompt != null) prompt.text = "FOUND!";
            Destroy(gameObject, .4f);
        }
    }

    private void OnDestroy()
    {
        if (searchAreaMaterial != null) Destroy(searchAreaMaterial);
    }

    private void SetWasteVisible(bool visible)
    {
        if (itemRenderers == null) return;
        foreach (Renderer itemRenderer in itemRenderers)
            if (itemRenderer != null) itemRenderer.enabled = visible;
    }
}
