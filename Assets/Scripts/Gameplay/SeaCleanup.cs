using UnityEngine;
using UnityEngine.InputSystem;

// Optional dive finds are session-only scenery. Never register them as shore
// WasteItems or award mission points, coins or restoration progress.
public sealed class SeaCleanup : MonoBehaviour
{
    private static readonly Vector2[] Sites = {
        new(80,-110), new(120,-140), new(160,-110), new(140,-80),
        new(100,-50), new(160,-20), new(120,10), new(100,40),
        new(140,70), new(160,130), new(100,100), new(80,70)
    };
    private readonly Transform[] debris = new Transform[Sites.Length];
    internal static readonly Vector3 Berth = new(42,0,-55.8f);
    internal Transform Parking { get; private set; }
    private Boat boat;
    private PlayerMovement player;
    private Transform hips, chest, head;
    private float lookBack;
    private int collected;
    internal bool Active { get; private set; }
    internal int Collected => collected;
    internal bool AtBerth => boat.transform.position.z > -60 && Vector3.Distance(boat.transform.position,Berth) < 9;
    internal Transform Vessel => boat.transform;
    internal Transform[] Debris => debris;

    internal void Initialize(Boat vessel, BeachModels models)
    {
        boat = vessel;
        player = GetComponent<PlayerMovement>();
        var animator = player.GetComponentInChildren<Animator>();
        if (animator && animator.isHuman)
        {
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
        }
        Parking = models.gameObject.AddComponent<BeachLife>().Build(models,vessel);
        for (int i = 0; i < Sites.Length; i++)
        {
            var site = new Vector3(Sites[i].x,0,Sites[i].y);
            if (Physics.Raycast(site,Vector3.down,out var hit,38,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                site.y = hit.point.y + .15f;
            else site.y = -2.5f;
            debris[i] = models.Litter(i,site);
            debris[i].localScale = Vector3.one * 2;
            debris[i].gameObject.SetActive(false);
        }
    }

    internal void Toggle()
    {
        if (CleanupMap.IsOpen || player.MovementLocked || Time.timeScale <= 0) return;
        Active = !Active;
        foreach (var item in debris)
            if (item) item.gameObject.SetActive(Active);
    }

    private void Update()
    {
        if (CleanupMap.IsOpen || player.MovementLocked || Time.timeScale <= 0) return;
        if (Keyboard.current?.gKey.wasPressedThisFrame == true) Toggle();
        if (!Active || !player.enabled || !player.IsDiving || boat.Driving) return;
        for (int i = 0; i < debris.Length; i++)
        {
            if (!debris[i] || Vector3.Distance(transform.position,debris[i].position) > 2.4f) continue;
            Destroy(debris[i].gameObject);
            debris[i] = null;
            collected++;
        }
    }

    private void LateUpdate()
    {
        if (!boat || !boat.Driving || !head || !chest || !hips || Time.timeScale <= 0)
        {
            lookBack = 0;
            return;
        }
        lookBack = Mathf.MoveTowards(lookBack, boat.Reversing ? 1 : 0, Time.deltaTime*3.2f);
        if (lookBack <= 0) return;
        float turn = Mathf.SmoothStep(0,1,lookBack);
        hips.rotation = Quaternion.AngleAxis(16*turn,transform.up)*hips.rotation;
        chest.rotation = Quaternion.AngleAxis(43*turn,transform.up)*chest.rotation;
        head.rotation = Quaternion.AngleAxis(73*turn,transform.up)*head.rotation;
    }
}
