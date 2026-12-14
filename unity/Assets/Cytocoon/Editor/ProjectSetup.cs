using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Cytocoon.EditorTools
{
    /// <summary>
    /// One-time project setup (run by the adapter job, the result is committed): player settings for macOS,
    /// Windows and iOS, and the main scene. Re-run with
    /// Unity -batchmode -projectPath unity -executeMethod Cytocoon.EditorTools.ProjectSetup.Apply -quit
    /// </summary>
    public static class ProjectSetup
    {
        public static void Apply()
        {
            PlayerSettings.companyName = "Cytocoon";
            PlayerSettings.productName = "Cytocoon";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.cytocoon.game");
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.cytocoon.game");
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            EditorSettings.serializationMode = SerializationMode.ForceText;
            VersionControlSettings.mode = "Visible Meta Files";
            EditorSettings.lineEndingsForNewScripts = LineEndingsMode.Unix;

            if (!System.IO.File.Exists(Commands.MainScene))
            {
                System.IO.Directory.CreateDirectory("Assets/Scenes");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                var cam = camGo.AddComponent<Camera>();
                Cytocoon.Game.CellView.Fit(cam);
                var lightGo = new GameObject("Light");
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.color = new Color32(0xFF, 0xD8, 0xB0, 255);
                light.intensity = 1.1f;
                light.shadows = LightShadows.Soft;
                lightGo.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
                var loopGo = new GameObject("Cytocoon");
                var loop = loopGo.AddComponent<Cytocoon.Game.GameLoop>();
                loop.viewCamera = cam;
                EditorSceneManager.SaveScene(scene, Commands.MainScene);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Commands.MainScene, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("CYTOCOON: project setup done");
        }
    }
}
