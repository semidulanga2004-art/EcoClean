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
            // Unity's own Simple Lit, because the City fades leaves in front of the camera through its transparency settings.
            Make("M_Env_Leaves", "Universal Render Pipeline/Simple Lit", m =>
            {
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Textures/T_Env_Palette.png"));
                m.SetFloat("_SpecularHighlights", 0f);
                m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            });
            Make("M_Env_Glass", "Universal Render Pipeline/Simple Lit", m =>
            {
                m.SetColor("_BaseColor", new Color(0.55f, 0.80f, 0.92f, 0.16f));
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_BlendModePreserveSpecular", 0f); // otherwise the pane adds its full colour, like milk glass
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            });
            Make("M_Env_Lamp", "Universal Render Pipeline/Unlit", null);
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
