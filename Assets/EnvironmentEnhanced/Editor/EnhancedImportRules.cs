using UnityEditor;
using UnityEngine;

namespace EcoClean.Environment.Enhanced.EditorTools
{
    // Import settings for everything under Assets/EnvironmentEnhanced, so every Blender export arrives the same way.
    // "People" get a humanoid avatar (they share the player's animations), "Animals" keep their own looping clips,
    // everything else is a static model on the shared materials.
    internal sealed class EnhancedImportRules : AssetPostprocessor
    {
        private const string Root = "Assets/EnvironmentEnhanced/";
        private static readonly string[] SharedMaterials = { "M_Env_Palette", "M_Env_Glow", "M_Env_Lawn", "M_Env_Water", "M_Env_WaterFall", "M_Env_Sway", "M_Env_Sea", "M_Env_Leaves", "M_Env_Glass" };
        private static readonly string[] PlayOnce = { "SitSip", "Kick", "Hop", "Land", "Bump", "SetBall", "Spike", "Serve", "Give", "Wave" };

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root)) return;
            var importer = (ModelImporter)assetImporter;
            bool person = assetPath.Contains("/People/"), animal = assetPath.Contains("/Animals/");
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = person ? ModelImporterTangents.CalculateMikk : ModelImporterTangents.None;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.bakeAxisConversion = false; // with it on, characters rest facing -Z
            importer.importAnimation = animal || assetPath.Contains("/Animations/People/");
            importer.animationType = person ? ModelImporterAnimationType.Human
                : animal ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            if (person)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                // Rebuild the bone mapping on every import; a saved one goes stale when the Blender rig changes.
                HumanDescription description = importer.humanDescription;
                description.human = new HumanBone[0];
                description.skeleton = new SkeletonBone[0];
                importer.humanDescription = description;
            }
            if (animal) importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;

            if (person || animal)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None; // CharacterSetup assigns them
                return;
            }
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            foreach (string name in SharedMaterials)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "Shared/Materials/" + name + ".mat");
                if (material != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
            }
        }

        private void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(Root)) return;
            bool people = assetPath.Contains("/Animations/People/");
            if (!people && !assetPath.Contains("/Animals/")) return;
            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
                clip.loopTime = System.Array.IndexOf(PlayOnce, clip.name) < 0;
                if (!people) continue;
                // Keep the whole pose inside the clip: sitting and jumping must not turn into root motion.
                clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root)) return;
            var importer = (TextureImporter)assetImporter;
            if (assetPath.EndsWith("T_Env_Palette.png"))
            {
                // Flat colour cells: filtering, mipmaps or compression would bleed one colour into the next.
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
            }
            else if (assetPath.EndsWith("_Normal.png"))
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.maxTextureSize = 1024;
            }
        }
    }
}
