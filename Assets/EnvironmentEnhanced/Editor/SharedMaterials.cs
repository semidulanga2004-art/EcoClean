using UnityEditor;
using UnityEngine;

namespace EcoClean.Environment.Enhanced.EditorTools
{
    // The few materials every level shares. Created once; existing ones only get their links refreshed.
    internal static class SharedMaterials
    {
        private const string Folder = "Assets/EnvironmentEnhanced/Shared/";

        [MenuItem("Tools/EcoClean Enhanced/Create Shared Materials")]
        internal static void Create()
        {
            Make("M_Env_Palette", "EcoClean/Enhanced/Matte Paint",
                m => m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Textures/T_Env_Palette.png")));
            Make("M_Env_Sway", "EcoClean/Enhanced/Matte Paint Sway",
                m => m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Textures/T_Env_Palette.png")));
            Make("M_Env_Sea", "EcoClean/Enhanced/Stylized Sea", null);
            Make("M_Env_Sand", "EcoClean/Enhanced/Stylized Sand", null);
            Make("M_Env_Lawn", "EcoClean/Enhanced/Matte Paint", m =>
            {
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Textures/T_Env_Lawn.png"));
                m.renderQueue = 2050; // after everything standing on it, so covered lawn is never shaded
            });
            Make("M_Env_Glow", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(1f, 0.86f, 0.55f));
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.34f) * 0.9f);
            });
            Make("M_Env_SignText", "EcoClean/Enhanced/Sign Text", null);
            Make("M_Env_Water", "EcoClean/Enhanced/Stylized Water", null);
            Make("M_Env_WaterFall", "EcoClean/Enhanced/Stylized Water Fall", null);
            AssetDatabase.SaveAssets();
        }

        private static void Make(string name, string shader, System.Action<Material> setup)
        {
            string path = Folder + "Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find(shader);
            material.enableInstancing = true;
            setup?.Invoke(material);
            EditorUtility.SetDirty(material);
        }
    }
}
