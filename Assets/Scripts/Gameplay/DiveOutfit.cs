using System.Collections.Generic;
using UnityEngine;

// Cosmetic attachments only. Existing swimming and sea-cleanup code own the dive state.
[DisallowMultipleComponent]
public sealed class DiveOutfit : MonoBehaviour
{
    private PlayerMovement player;
    private readonly List<Transform> gear = new();
    private readonly Dictionary<int,Material> materials = new();
    private const int Navy = 0x102E42, Gold = 0xFFBE32, Mint = 0x31DFC0, White = 0xEBFFFC;

    private Transform Part(Transform parent,string label,PrimitiveType shape,Vector3 pos,Vector3 size,int rgb)
    {
        var g = GameObject.CreatePrimitive(shape);
        var collider = g.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        var t = g.transform;
        t.SetParent(parent,false);
        t.localPosition = pos;
        t.localScale = size;
        g.name = label;
        if (!materials.TryGetValue(rgb,out var material))
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.color = new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            materials.Add(rgb,material);
        }
        g.GetComponent<Renderer>().sharedMaterial = material;
        return t;
    }

    private static Transform Mount(Transform parent,string label,Vector3 offset,Quaternion orientation)
    {
        var t = new GameObject(label).transform;
        t.SetPositionAndRotation(parent.position + orientation*offset,orientation);
        t.SetParent(parent,true);
        return t;
    }

    internal void Bind(PlayerMovement owner, Animator rig)
    {
        if (player) return;
        var hips = rig.GetBoneTransform(HumanBodyBones.Hips);
        var head = rig.GetBoneTransform(HumanBodyBones.Head);
        var left = rig.GetBoneTransform(HumanBodyBones.LeftFoot);
        var right = rig.GetBoneTransform(HumanBodyBones.RightFoot);
        if (!hips || !head || !left || !right) return;
        player = owner;
        var mask = Mount(head,"Dive mask",new(0,.125f,.24f),transform.rotation);
        gear.Add(mask);
        Part(mask,"Strap",PrimitiveType.Sphere,new(0,0,-.20f),new(.48f,.087f,.46f),Navy);
        Part(mask,"Regulator",PrimitiveType.Cylinder,new(0,-.10f,.06f),new(.09f,.048f,.09f),Gold).localRotation=Quaternion.Euler(90,0,0);
        for(int side=-1;side<=1;side+=2)
        {
            Part(mask,"Rim",PrimitiveType.Sphere,new(.092f*side,0,.035f),new(.215f,.16f,.1f),Navy);
            Part(mask,"Lens",PrimitiveType.Sphere,new(.092f*side,0,.062f),new(.155f,.115f,.07f),Mint);
            Part(mask,"Highlight",PrimitiveType.Sphere,new(.092f*side-.02f,.02f,.094f),new(.04f,.018f,.009f),White);
            var foot = side < 0 ? left : right;
            var fin = Mount(foot,"Swim fin",new(0,-.052f,.16f),transform.rotation);
            gear.Add(fin);
            Part(fin,"Blade",PrimitiveType.Cube,new(0,0,.1f),new(.185f,.044f,.46f),Mint);
            Part(fin,"Tip",PrimitiveType.Cube,new(0,0,.32f),new(.205f,.052f,.065f),Navy);
        }
        var bag = Mount(hips,"Salvage bag",new(.265f,-.14f,-.06f),transform.rotation);
        Part(bag,"Bag",PrimitiveType.Sphere,Vector3.zero,new(.39f,.5f,.36f),0x08746B);
        Part(bag,"Drawstring",PrimitiveType.Cylinder,new(0,.2f,0),new(.27f,.024f,.25f),Gold);
        for(int i=-1;i<=1;i++)
            Part(bag,"Netting",PrimitiveType.Cylinder,new(0,i*.085f,0),new(i==0?.40f:.38f,.009f,i==0?.37f:.35f),Mint);
        for(int i=-1; i<=1; i+=2)
            Part(bag,"Handle",PrimitiveType.Capsule,new(.055f*i,.273f,0),new(.026f,.094f,.026f),Gold).localRotation=Quaternion.Euler(0,0,i*30);
        Part(bag,"Hip strap",PrimitiveType.Cube,new(-.13f,.29f,0),new(.27f,.04f,.055f),Navy);
        bag.localScale *= .83f;
        gear.Add(bag);
        Show(false);
    }

    private void LateUpdate()
    {
        Show(player && player.isActiveAndEnabled && player.IsSwimming && player.IsDiving);
    }

    private void Show(bool visible)
    {
        foreach (var part in gear)
            if (part && part.gameObject.activeSelf != visible)
                part.gameObject.SetActive(visible);
    }

    private void OnDisable() => Show(false);

    private void OnDestroy()
    {
        foreach (var part in gear)
            if (part) Destroy(part.gameObject);
        foreach (var material in materials.Values)
            Destroy(material);
    }
}
