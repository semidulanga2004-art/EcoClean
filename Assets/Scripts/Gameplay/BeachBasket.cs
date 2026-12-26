using System.Collections.Generic;
using UnityEngine;

// The basket reserves the actual pickups until the station accepts them.
// Keep each item's zone and category so mixed loads still use the normal sorting rules.
internal sealed class BeachBasket
{
    private const int Capacity = 5;
    private readonly SortingManager manager;
    private readonly Transform player, basket;
    private readonly LitterCarryPose pose;
    private readonly List<Cargo> load = new(Capacity);
    private SortingBin unloading;
    private float elapsed;

    private sealed class Cargo
    {
        internal WasteItem item;
        internal Vector3 origin, scale;
        internal Quaternion rotation;
        internal Collider shape;
        internal float lift, delay;
    }

    internal bool HasItems => load.Count != 0;
    internal bool HasRoom => load.Count < Capacity;
    internal bool Busy => unloading;

    internal BeachBasket(SortingManager owner, Transform actor, LitterCarryPose arms)
    {
        manager = owner;
        player = actor;
        pose = arms;
        var models = Object.FindFirstObjectByType<BeachModels>();
        basket = models.Model(null,"Beach collection bin",default,m=>{
            const int teal=0x03776B, rim=0xFFCF45;
            m.Box(new(0,-.12f,0),new(.54f,.04f,.39f),teal);
            for(int s=-1;s<=1;s+=2)
            {
                m.Box(new(0,0,s*.18f),new(.54f,.24f,.028f),teal);
                m.Box(new(s*.255f,0,0),new(.03f,.24f,.36f),teal);
                m.Box(new(0,.12f,s*.18f),new(.56f,.035f,.04f),rim);
                m.Box(new(s*.26f,.12f,0),new(.04f,.035f,.39f),rim);
                for(int x=-2;x<=2;x++)
                    m.Box(new(.09f*x,0,s*.196f),new(.045f,.11f,.008f),0x05474F);
            }
        });
        basket.SetParent(actor,false);
        basket.localPosition = new(0,.94f,.49f);
        basket.gameObject.SetActive(false);
    }

    private static bool Matches(WasteItem item, SortingBin bin) =>
        item.beachZone == bin.beachZone && item.category == bin.acceptsCategory;

    internal string Interact(WasteItem pickup, SortingBin bin, bool pressed, AudioSource effects, AudioClip sound)
    {
        if (Busy) return "Sorting " + unloading.acceptsCategory + "…";
        string count = $"Collection bin   {load.Count}/{Capacity}";
        if (HasItems && bin)
        {
            int matches = 0;
            WasteItem example = load[0].item;
            foreach (var cargo in load)
            {
                if (cargo.item.beachZone == bin.beachZone) example = cargo.item;
                if (Matches(cargo.item,bin)) cargo.delay = matches++ * .1f;
            }
            if (matches > 0)
            {
                if (pressed) { unloading = bin; elapsed = 0; }
                return $"{count}    /    E   Sort {matches} {bin.acceptsCategory}";
            }
            if (!pickup || !HasRoom)
            {
                if (pressed) manager.Sort(example,bin);
                return $"{count}    /    Use {BeachLevelBootstrap.ZoneNames[example.beachZone]} • {example.category}";
            }
        }

        if (pickup && HasRoom)
        {
            if (pressed)
            {
                var t = pickup.transform;
                var cargo = new Cargo { item=pickup, origin=t.position, rotation=t.rotation,
                    scale=t.localScale, shape=pickup.GetComponent<Collider>() };
                pickup.enabled = false;
                if (cargo.shape) cargo.shape.enabled = false;
                load.Add(cargo);
                basket.gameObject.SetActive(true);
                if (effects && sound) effects.PlayOneShot(sound);
                if (manager.feedbackText) manager.feedbackText.text = "";
            }
            else return $"{count}    /    E   Collect {pickup.category}";
        }
        if (!HasItems) return "";
        var next = load[0].item;
        string state = HasRoom ? "Collect more or sort" : "Full • Sort";
        return $"Bin {load.Count}/{Capacity}    /    {state} at {BeachLevelBootstrap.ZoneNames[next.beachZone]} • {next.category}";
    }

    internal void Animate()
    {
        if (!HasItems) return;
        if (pose) pose.Reach(player,basket.position+Vector3.up*.1f,.24f);
        if (unloading) elapsed += Time.deltaTime;
        bool pending = false;
        for (int i=load.Count-1;i>=0;i--)
        {
            var cargo = load[i];
            var item = cargo.item;
            cargo.lift = Mathf.Min(1,cargo.lift+Time.deltaTime/.4f);
            float lift = Mathf.SmoothStep(0,1,cargo.lift);
            var slot = new Vector3((i%3-1)*.155f,.01f,i<3 ? -.078f : .078f);
            Vector3 position = Vector3.Lerp(cargo.origin,basket.TransformPoint(slot),lift)
                + Vector3.up*(.34f*Mathf.Sin(lift*Mathf.PI));
            Quaternion rotation = Quaternion.Slerp(cargo.rotation,basket.rotation,lift);
            float scale = Mathf.Lerp(1,.39f,lift);
            if (unloading && Matches(item,unloading))
            {
                float toss = Mathf.Clamp01((elapsed-cargo.delay)/.42f);
                position = Vector3.Lerp(position,unloading.transform.position+Vector3.up*.53f,toss)
                    + Vector3.up*(3*toss*(1-toss));
                rotation = Quaternion.AngleAxis(150*toss,player.right)*rotation;
                scale = Mathf.Lerp(scale,.8f,toss);
                if (toss >= 1)
                {
                    if (manager.Sort(item,unloading)) load.RemoveAt(i);
                    continue;
                }
                pending = true;
            }
            item.transform.SetPositionAndRotation(position,rotation);
            item.transform.localScale = cargo.scale*scale;
        }
        if (!pending && unloading)
        {
            unloading = null;
            WastePickupController.ReserveInteraction();
        }
        if (!HasItems)
        {
            basket.gameObject.SetActive(false);
            if (pose) pose.Release();
        }
    }

    internal void Restore()
    {
        foreach (var cargo in load)
        {
            if (!cargo.item) continue;
            cargo.item.transform.SetPositionAndRotation(cargo.origin,cargo.rotation);
            cargo.item.transform.localScale = cargo.scale;
            if (cargo.shape) cargo.shape.enabled = true;
            cargo.item.enabled = true;
        }
        load.Clear();
        unloading = null;
        if (basket) basket.gameObject.SetActive(false);
    }
}
