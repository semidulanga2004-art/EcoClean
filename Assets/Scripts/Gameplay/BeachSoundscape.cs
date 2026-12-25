using System.Collections.Generic;
using UnityEngine;

// Mix from the player's position. Orbiting the camera changes the stereo direction,
// without making a nearby group go quiet or stacking a voice track per person.
public sealed class BeachSoundscape : MonoBehaviour
{
    private sealed class Layer
    {
        internal readonly List<Transform> anchors = new();
        internal AudioSource source;
        internal float radius, level;
        internal bool pier;
    }

    private readonly List<Layer> layers = new();
    private PlayerMovement player;
    private Camera view;

    private Layer Add(string clipName,float radius,float level)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.volume = 0;
        source.clip = Resources.Load<AudioClip>(clipName);
        var layer = new Layer { source=source, radius=radius, level=level };
        layers.Add(layer);
        return layer;
    }

    private void Start()
    {
        player = GetComponent<PlayerMovement>();
        view = Camera.main;
        var crowd = Add("HarbourCrew",14,.61f);
        var kitchen = Add("KottuStall",12,.48f);
        var court = Add("BeachVolley",19,.55f);
        Add("PierGulls",15,.46f).pier = true;
        foreach (var anchor in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            string label = anchor.name;
            if (label == "Fisher" || label.StartsWith("Person_") || label.EndsWith(" guests"))
                crowd.anchors.Add(anchor);
            if (label == "Kottu Kade guests") kitchen.anchors.Add(anchor);
            if (label == "Volleyball" || label == "Volleyball in the south") court.anchors.Add(anchor);
        }
    }

    private void LateUpdate()
    {
        Vector3 here = transform.position;
        foreach (var layer in layers)
        {
            var source = layer.source;
            if (!source.clip) continue;
            Vector3 offset = Vector3.zero;
            float nearest = layer.radius * layer.radius;
            if (layer.pier)
            {
                // Closest point along the boardwalk, from the beach to the mooring.
                offset = new Vector3(Mathf.Clamp(here.x,-9,46),1,-60) - here;
                nearest = offset.sqrMagnitude;
            }
            foreach (var anchor in layer.anchors)
            {
                if (!anchor || !anchor.gameObject.activeInHierarchy) continue;
                Vector3 delta = anchor.position - here;
                if (delta.sqrMagnitude >= nearest) continue;
                nearest = delta.sqrMagnitude;
                offset = delta;
            }
            float proximity = Mathf.InverseLerp(layer.radius,3,Mathf.Sqrt(nearest));
            float target = player.IsDiving || here.y < -1.6f || Time.timeScale <= 0 ?
                0 : Mathf.SmoothStep(0,layer.level,proximity);
            float step = Time.unscaledDeltaTime;
            source.volume = Mathf.MoveTowards(source.volume,target,step*1.3f);
            float pan = view ? Vector3.Dot(view.transform.right,offset.normalized)*.63f : 0;
            source.panStereo = Mathf.MoveTowards(source.panStereo,pan,step*3);
            if (source.volume <= 0)
            {
                if (source.isPlaying) source.Stop();
            }
            else if (!source.isPlaying)
            {
                source.pitch = Random.Range(.96f,1.04f);
                source.time = Random.Range(0f,source.clip.length*.9f);
                source.Play();
            }
        }
    }
}
