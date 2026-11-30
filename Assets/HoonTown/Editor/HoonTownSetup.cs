using UnityEditor;
using UnityEngine;

namespace HoonTown.EditorTools
{
    /// <summary>
    /// One-time project setup, run automatically when Unity loads the project and again from the
    /// menu Hoon Town > Run Setup. It saves three base materials as files (so phone builds keep
    /// their shaders) and fills in the app name, maker and screen orientation.
    /// </summary>
    [InitializeOnLoad]
    public static class HoonTownSetup
    {
        const string Folder = "Assets/HoonTown/Resources/HoonTown";

        static HoonTownSetup() { EditorApplication.delayCall += Auto; }

        static void Auto()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            try { Run(); } catch (System.Exception e) { Debug.LogWarning("Hoon Town setup skipped: " + e.Message); }
        }

        [MenuItem("Hoon Town/Run Setup")]
        public static void Run()
        {
            EnsureFolder("Assets/HoonTown", "Resources");
            EnsureFolder("Assets/HoonTown/Resources", "HoonTown");

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Unlit/Color");
            bool made = false;
            if (lit != null && AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Lit.mat") == null)
            {
                AssetDatabase.CreateAsset(new Material(lit), Folder + "/Lit.mat");
                made = true;
            }
            if (lit != null && AssetDatabase.LoadAssetAtPath<Material>(Folder + "/LitGlow.mat") == null)
            {
                Material glow = new Material(lit);
                glow.EnableKeyword("_EMISSION");
                if (glow.HasProperty("_EmissionColor")) glow.SetColor("_EmissionColor", Color.white);
                AssetDatabase.CreateAsset(glow, Folder + "/LitGlow.mat");
                made = true;
            }
            if (unlit != null && AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Unlit.mat") == null)
            {
                AssetDatabase.CreateAsset(new Material(unlit), Folder + "/Unlit.mat");
                made = true;
            }
            if (made) AssetDatabase.SaveAssets();

            if (PlayerSettings.productName != "Hoon Town")
            {
                PlayerSettings.productName = "Hoon Town";
                PlayerSettings.companyName = "SlowCD7";
                // IMPORTANT: the application id can never change once the game is on Google Play.
                PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.slowcd7.hoontown");
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
                PlayerSettings.allowedAutorotateToLandscapeLeft = true;
                PlayerSettings.allowedAutorotateToLandscapeRight = true;
                PlayerSettings.allowedAutorotateToPortrait = false;
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
                Debug.Log("Hoon Town: project settings filled in (name, maker, app id, landscape).");
            }
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
