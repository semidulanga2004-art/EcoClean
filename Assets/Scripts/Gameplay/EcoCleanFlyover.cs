using UnityEngine;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

// Shared by the live introductions and the offline movie exporter.
public static class EcoCleanFlyover
{
    public const float Duration = 6f;

    // Signs face walkers. Their backs float over the scenery from above.
    public static List<Renderer> HideForeground(Scene scene, PlayerMovement player)
    {
        var hidden = new List<Renderer>();
        foreach (var root in scene.GetRootGameObjects())
        foreach (var sign in root.GetComponentsInChildren<TextMesh>())
        {
            if (!sign.TryGetComponent(out Renderer renderer) || renderer.forceRenderingOff) continue;
            renderer.forceRenderingOff = true;
            hidden.Add(renderer);
        }
        foreach (var renderer in player.GetComponentsInChildren<Renderer>())
        {
            if (renderer.forceRenderingOff) continue;
            renderer.forceRenderingOff = true;
            hidden.Add(renderer);
        }
        return hidden;
    }

    public static void Frame(Camera camera, bool city, Vector3 origin, float seconds)
    {
        float t = Mathf.Clamp01(seconds / Duration);
        float u = Mathf.Lerp(t, Mathf.SmoothStep(0, 1, t), .55f);
        Vector3 eye, focus;
        if (city)
        {
            // Clear the canopy and sweep across the promenade towards the pond.
            eye = new Vector3(14f + 17f*u, 19f - 7f*u, -9f + 12f*u);
            focus = new Vector3(30f + 12f*u, .45f, 3f + 8f*u);
        }
        else
        {
            // Sweep across the fountain plaza and descend towards the paths.
            float angle = Mathf.Lerp(-.72f, .36f, u);
            float radius = Mathf.Lerp(22f, 10f, u);
            eye = new Vector3(radius*Mathf.Sin(angle), 16f - 10f*u, -radius*Mathf.Cos(angle));
            focus = new Vector3(0, .9f, 2f*u);
        }
        camera.fieldOfView = Mathf.Lerp(56f, 49f, u);
        camera.transform.SetPositionAndRotation(origin + eye, Quaternion.LookRotation(focus-eye));
    }
}
