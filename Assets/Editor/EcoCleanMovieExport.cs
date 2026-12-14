using System;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class EcoCleanMovieExport
{
    const string Level = "Assets/Scenes/Recovery/Gameplay_Level1_Repaired.unity";
    const int Width = 1280, Height = 720, Fps = 24, Rate = 48000;

    [MenuItem("Tools/EcoClean/Export flyovers")]
    static void Export()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var previous = SceneManager.GetActiveScene();
        if (SceneManager.GetSceneByPath(Level).isLoaded)
        {
            Debug.LogWarning("Open MainMenu and close the gameplay scene before exporting.");
            return;
        }
        var scene = EditorSceneManager.OpenScene(Level, OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var roots = scene.GetRootGameObjects();
            var cam = roots.SelectMany(x => x.GetComponentsInChildren<ThirdPersonCameraFollow>()).First().GetComponent<Camera>();
            var start = roots.SelectMany(x => x.GetComponentsInChildren<PlayerMovement>()).First();
            var gate = roots.SelectMany(x => x.GetComponentsInChildren<Area2EntranceGate>()).First();
            EcoCleanFlyover.HideForeground(scene, start);
            Directory.CreateDirectory("Movies");
            Render(cam, start.transform.position, false);
            // The story opens after Area 1 has been cleared.
            foreach (var item in roots.SelectMany(x => x.GetComponentsInChildren<WasteItem>()))
                if (item.area == ParkArea.Area1) item.gameObject.SetActive(false);
            var life = new CityLife(gate.transform);
            var story = new MayorStory(cam, gate.transform.position, start.transform.position, life);
            try { Render(cam, gate.transform.position, true, story); }
            finally { story.Close(); life.Dispose(); }
            Debug.Log("EcoClean flyovers exported to Movies.");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    static void Render(Camera cam, Vector3 origin, bool city, MayorStory story = null)
    {
        string name = city ? "CityPromenade" : "EcoPark";
        string path = Path.GetFullPath("Movies/" + name + ".mp4");
        var clip = Resources.Load<AudioClip>(city ? "MayorBriefing" : "ParkAmbience");
        var samples = new float[clip.samples * clip.channels];
        if (!clip.GetData(samples, 0)) throw new IOException("Could not read " + clip.name);
        var video = new VideoTrackAttributes { width = Width, height = Height, frameRate = new MediaRational(Fps), bitRateMode = VideoBitrateMode.High };
        var audio = new AudioTrackAttributes { channelCount = 2, sampleRate = new MediaRational(Rate), language = "eng" };
        var rt = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
        var pixels = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        var old = RenderTexture.active;
        cam.targetTexture = rt;
        cam.aspect = Width / (float)Height;
        try
        {
            float duration = city ? MayorStory.Duration : EcoCleanFlyover.Duration;
            int frames = (int)(duration * Fps);
            using (var encoder = new MediaEncoder(path, video, audio))
            using (var buffer = new NativeArray<float>(2*Rate/Fps, Allocator.Persistent))
            {
                var sound = buffer;
                for (int i=0; i<frames; ++i)
                {
                    if (i%12==0) EditorUtility.DisplayProgressBar("Rendering EcoClean",name,i/(float)frames);
                    if (city) story.Frame(i/(float)Fps);
                    else EcoCleanFlyover.Frame(cam, false, origin, i/(float)Fps);
                    cam.Render();
                    RenderTexture.active = rt;
                    pixels.ReadPixels(new Rect(0,0,Width,Height),0,0);
                    pixels.Apply();
                    if (i%24 == 0 || i == frames-1) File.WriteAllBytes("Movies/"+name+i+".jpg", pixels.EncodeToJPG());
                    if (!encoder.AddFrame(pixels)) throw new IOException("Video encoding failed");
                    for(int j=0;j<sound.Length/2;j++)
                    {
                        float time = (i*(Rate/Fps)+j)/(float)Rate;
                        float x = time*clip.frequency;
                        int k = Mathf.Min((int)x, clip.samples-2);
                        float fade = Mathf.Clamp01(Mathf.Min(time, EcoCleanFlyover.Duration-time)*5);
                        for (int c=0;c<2;c++)
                            sound[j*2+c] = fade*Mathf.Lerp(samples[2*k+c], samples[2*k+2+c], x-k);
                    }
                    if (!encoder.AddSamples(sound)) throw new IOException("Audio encoding failed");
                }
            }
        }
        finally
        {
            RenderTexture.active = old;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(pixels);
        }
    }
}
