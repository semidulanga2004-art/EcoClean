using System.Collections.Generic;
using UnityEngine;

// The animated mesh tilts around the hips. The movement capsule and camera target stay upright.
[DefaultExecutionOrder(150)]
public sealed class DiveOutfit : MonoBehaviour
{
    private PlayerMovement player;
    private Animator rig;
    private Boat vessel;
    private float lookBack;
    private Transform hips, head, chest, bag, rack, mask;
    private readonly List<Transform> gear = new();
    private readonly Dictionary<int,Material> materials = new();
    private readonly List<Transform> litter = new();
    private float phase, blend;
    internal float JumpPhase;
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

    private Transform Tank(Transform parent,Vector3 pos,Quaternion rot)
    {
        var t = Mount(parent,"Air tank",pos,rot);
        Part(t,"Cylinder",PrimitiveType.Capsule,Vector3.zero,new(.22f,.25f,.22f),Gold);
        foreach(float y in new[]{-.11f,.11f})
            Part(t,"Band",PrimitiveType.Cylinder,new(0,y,0),new(.23f,.022f,.23f),Navy);
        Part(t,"Valve",PrimitiveType.Cube,new(0,.263f,0),new(.115f,.065f,.09f),Navy);
        return t;
    }

    internal void Build(Transform boat,PlayerMovement owner)
    {
        player = owner;
        vessel = boat.GetComponent<Boat>();
        rig = player.GetComponentInChildren<Animator>();
        hips = rig.GetBoneTransform(HumanBodyBones.Hips);
        head = rig.GetBoneTransform(HumanBodyBones.Head);
        chest = rig.GetBoneTransform(HumanBodyBones.Chest);
        if (!chest) chest = rig.GetBoneTransform(HumanBodyBones.Spine);
        rack = Mount(boat,"Diving kit",new(.52f,.49f,.96f),boat.rotation);
        Part(rack,"Gear case",PrimitiveType.Cube,Vector3.zero,new(.58f,.26f,.78f),Navy);
        Part(rack,"Safety stripe",PrimitiveType.Cube,new(0,.12f,0),new(.6f,.05f,.8f),Mint);
        var spare = Tank(rack,new(0,.27f,0),boat.rotation);
        spare.localRotation = Quaternion.Euler(90,0,0);
        Part(rack,"Spare fins",PrimitiveType.Cube,new(.18f,.2f,0),new(.14f,.08f,.62f),Mint);
        gear.Add(Tank(chest,new(0,.04f,-.225f),transform.rotation));
        mask = Mount(head,"Dive mask",new(0,.125f,.24f),transform.rotation);
        gear.Add(mask);
        Part(mask,"Strap",PrimitiveType.Sphere,new(0,0,-.20f),new(.48f,.087f,.46f),Navy);
        Part(mask,"Regulator",PrimitiveType.Cylinder,new(0,-.10f,.06f),new(.09f,.048f,.09f),Gold).localRotation=Quaternion.Euler(90,0,0);
        for(int side=-1;side<=1;side+=2)
        {
            Part(mask,"Rim",PrimitiveType.Sphere,new(.092f*side,0,.035f),new(.215f,.16f,.1f),Navy);
            Part(mask,"Lens",PrimitiveType.Sphere,new(.092f*side,0,.062f),new(.155f,.115f,.07f),Mint);
            Part(mask,"Highlight",PrimitiveType.Sphere,new(.092f*side-.02f,.02f,.094f),new(.04f,.018f,.009f),White);
            var foot = rig.GetBoneTransform(side<0?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);
            var fin = Mount(foot,"Swim fin",new(0,-.052f,.16f),transform.rotation);
            gear.Add(fin);
            Part(fin,"Blade",PrimitiveType.Cube,new(0,0,.1f),new(.185f,.044f,.46f),Mint);
            Part(fin,"Tip",PrimitiveType.Cube,new(0,0,.32f),new(.205f,.052f,.065f),Navy);
        }
        bag = Mount(hips,"Salvage bag",new(.33f,-.08f,0),transform.rotation);
        Part(bag,"Bag",PrimitiveType.Sphere,Vector3.zero,new(.39f,.5f,.36f),0x08746B);
        Part(bag,"Drawstring",PrimitiveType.Cylinder,new(0,.2f,0),new(.27f,.024f,.25f),Gold);
        for(int i=-1;i<=1;i++)
            Part(bag,"Netting",PrimitiveType.Cylinder,new(0,i*.085f,0),new(i==0?.40f:.38f,.009f,i==0?.37f:.35f),Mint);
        for(int i=-1; i<=1; i+=2)
            Part(bag,"Handle",PrimitiveType.Capsule,new(.055f*i,.273f,0),new(.026f,.094f,.026f),Gold).localRotation=Quaternion.Euler(0,0,i*30);
        bag.gameObject.SetActive(false);
        SetGear(false);
    }

    internal Transform Debris(BeachModels models,Vector3 site,int index)
    {
        int kind = index % 3;
        var t = models.Litter(kind==0 ? 0 : kind==1 ? 3 : 6,site);
        t.name = kind==0 ? "Plastic bottle" : kind==1 ? "Plastic bag" : "Drink cup";
        litter.Add(t);
        t.rotation = Quaternion.Euler(0,index*67,0);
        t.localScale = Vector3.one * 1.65f;
        return t;
    }

    internal void SetGear(bool equipped)
    {
        foreach(var t in gear) t.gameObject.SetActive(equipped);
        rack.gameObject.SetActive(!equipped);
        if (equipped) CarryBag();
    }

    internal void CarryBag()
    {
        bag.SetParent(hips,true);
        bag.SetPositionAndRotation(hips.position+transform.right*.32f-Vector3.up*.08f,transform.rotation);
        bag.gameObject.SetActive(true);
    }

    internal void StowBag(Transform boat,bool visible)
    {
        bag.SetParent(boat,true);
        bag.SetPositionAndRotation(boat.TransformPoint(-.48f,.61f,.85f),boat.rotation);
        bag.gameObject.SetActive(visible);
    }

    internal void FillBag(float amount)
    {
        float factor = Mathf.Lerp(.58f,1.25f,amount);
        bag.localScale = Vector3.one * (factor / Mathf.Max(.001f,Mathf.Abs(bag.parent.lossyScale.x)));
    }

    private void LateUpdate()
    {
        if (Time.timeScale <= 0 || !rig) return;
        if (vessel && vessel.Driving)
        {
            float steer = vessel.Steering;
            lookBack = Mathf.MoveTowards(lookBack,vessel.Reversing ? 1 : 0,Time.deltaTime*3.2f);
            float turn = Mathf.SmoothStep(0,1,lookBack);
            // Turn over the right shoulder while the left hand keeps steering.
            hips.rotation = Quaternion.AngleAxis(16*turn,transform.up)*hips.rotation;
            chest.rotation = Quaternion.AngleAxis(43*turn,transform.up)*
                Quaternion.AngleAxis(steer*10,transform.forward)*chest.rotation;
            head.rotation = Quaternion.AngleAxis(73*turn,transform.up)*head.rotation;
            for(int side=-1;side<=1;side+=2)
            {
                var upper = side<0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm;
                var lower = side<0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm;
                var hand = side<0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
                Vector3 grip = vessel.transform.TransformPoint(new Vector3(0,1.23f,-.14f) +
                    Quaternion.Euler(0,0,-steer*48)*Vector3.right*(side*.23f));
                if (side>0) grip = Vector3.Lerp(grip,vessel.transform.TransformPoint(.39f,.96f,-.91f),turn);
                Aim(upper,lower,grip-rig.GetBoneTransform(upper).position-Vector3.up*.18f,1);
                Aim(lower,hand,grip-rig.GetBoneTransform(lower).position,1);
            }
            return;
        }
        lookBack = 0;
        bool swimming = player.enabled && player.IsSwimming;
        blend = player.enabled ? Mathf.MoveTowards(blend, swimming?1:0, Time.deltaTime*4) : 0;
        if (bag.gameObject.activeSelf && bag.parent == hips && !player.ScubaEquipped && player.enabled && !swimming)
        {
            var hand = rig.GetBoneTransform(HumanBodyBones.RightHand);
            var arm = rig.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Vector3 outward = transform.right*.33f + transform.forward*(.15f+.08f*Mathf.Sin(Time.time*5));
            Vector3 target = Vector3.down + outward;
            arm.rotation = Quaternion.FromToRotation(hand.position-arm.position,target)*arm.rotation;
            bag.SetPositionAndRotation(hand.position-Vector3.up*.35f+transform.right*.05f,transform.rotation);
        }
        if (blend<=0 && JumpPhase<=0) return;
        phase += Time.deltaTime * (player.IsDiving?5:4);
        float stroke = Mathf.Sin(phase);
        float jump = Mathf.Sin(JumpPhase*Mathf.PI);
        float pitch = blend*(player.IsDiving?73:46) + jump*32;
        hips.rotation = Quaternion.AngleAxis(pitch,transform.right)*hips.rotation;
        head.rotation = Quaternion.AngleAxis(-pitch*.63f,transform.right)*head.rotation;
        for(int side=-1;side<=1;side+=2)
        {
            float wave = side*stroke;
            Vector3 arm = transform.right*side*(.5f+.28f*Mathf.Cos(phase)) +
                transform.forward*(.36f+wave*.68f) - Vector3.up*(.24f+.16f*wave);
            Vector3 leg = -transform.forward*(player.IsDiving?1f:.72f) - Vector3.up*(.51f+wave*.27f);
            Aim(side<0?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm,
                side<0?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm,
                Vector3.Lerp(arm,Vector3.up+transform.forward,jump),Mathf.Max(blend,jump));
            Aim(side<0?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm,
                side<0?HumanBodyBones.LeftHand:HumanBodyBones.RightHand,
                Vector3.Lerp(transform.forward*(.58f+wave)-Vector3.up*.22f,Vector3.up+transform.forward,jump),Mathf.Max(blend,jump));
            Aim(side<0?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg,
                side<0?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg,leg,blend);
            Aim(side<0?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg,
                side<0?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot,leg+Vector3.up*(.3f+.24f*wave),blend);
        }
    }

    private void Aim(HumanBodyBones from, HumanBodyBones to, Vector3 direction,float weight)
    {
        var bone=rig.GetBoneTransform(from);
        Vector3 axis=rig.GetBoneTransform(to).position-bone.position;
        bone.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(axis,direction),weight)*bone.rotation;
    }

    private void OnDestroy()
    {
        foreach(var item in litter) if(item) Destroy(item.gameObject);
        foreach(var material in materials.Values) Destroy(material);
    }
}
