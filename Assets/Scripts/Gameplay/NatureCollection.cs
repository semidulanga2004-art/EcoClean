using UnityEngine;

public sealed class NatureCollection : ScriptableObject
{
    [System.Serializable]
    public struct Helper
    {
        public GameObject model;
        [Min(1)] public int cost;
    }

    public GameObject timmy;
    public RuntimeAnimatorController controller;
    public Helper[] team;
    public const int Reward = 10;
    public static readonly string[] Ids = { "Waterfall", "River", "NationalPark", "TropicalBeach" };
    public static readonly string[] Titles = { "Waterfall", "River", "National Park", "Tropical Beach" };
    public static readonly WasteCategory[] Jobs = { WasteCategory.Paper, WasteCategory.Plastic, WasteCategory.Organic };
    private static NatureCollection data;
    public static NatureCollection Data => data ? data : data = Resources.Load<NatureCollection>("NatureCollection");

    // Use just the City person, without its traffic route or collision behaviour.
    public GameObject Spawn(int index, Vector3 position, Quaternion facing)
    {
        var actor = Instantiate(index < 0 ? timmy : team[index].model,position,facing);
        actor.name = index < 0 ? "Timmy" : "Helper " + (index+1);
        foreach (var collider in actor.GetComponentsInChildren<Collider>()) collider.enabled = false;
        if (actor.TryGetComponent<Rigidbody>(out var body)) body.isKinematic = true;
        var animator = actor.GetComponentInChildren<Animator>();
        // City headbands sit across the eyes on this rig. Hide only those accessories on copies.
        if (index==0 || index==1)
            foreach (var mesh in actor.GetComponentsInChildren<MeshRenderer>())
                if (mesh.name=="Accessory" && mesh.transform.localScale.y<.08f) mesh.enabled=false;
        animator.runtimeAnimatorController = controller;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;
        return actor;
    }
}
