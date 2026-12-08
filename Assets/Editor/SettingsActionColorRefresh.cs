using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class SettingsActionColorRefresh
{
    const string Folder = "Temp/SettingsActionColors";
    static SettingsActionColorRefresh() { EditorApplication.update += Check; }
    static void Check()
    {
        string pending = Folder + "/Apply.pending";
        if (!File.Exists(pending) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.Delete(pending);
        try
        {
            GameplayReplayVerifier.ValidateGameplayReferences();
            var settings = Object.FindFirstObjectByType<SettingsController>(FindObjectsInactive.Include);
            if (settings == null) throw new InvalidOperationException("Settings missing.");
            string before = EditorJsonUtility.ToJson(settings);
            string menu = EditorJsonUtility.ToJson(settings.menuButton.GetComponent<RectTransform>());
            string replay = EditorJsonUtility.ToJson(settings.replayButton.GetComponent<RectTransform>());
            string menuEvents = JsonUtility.ToJson(settings.menuButton.onClick);
            string replayEvents = JsonUtility.ToJson(settings.replayButton.onClick);
            string progress = PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "");
            string scenePath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            byte[] sceneBefore = File.ReadAllBytes(scenePath);
            bool dirty = UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty;
            var flags = BindingFlags.Static | BindingFlags.NonPublic;
            typeof(SettingsActionsInstaller).GetMethod("ImportSprites", flags).Invoke(null, null);
            AssetDatabase.SaveAssets();
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/SettingsArt/Actions/ActionButton.shader");
            if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Button shader failed.");
            typeof(SettingsActionsInstaller).GetMethod("Render", flags).Invoke(null, new object[] { settings, "SettingsActions-Lighter" });
            File.Copy("Temp/MenuButtonRevision/SettingsActions-Lighter.png", Folder + "/Settings-Lighter.png", true);
            if (before != EditorJsonUtility.ToJson(settings)
                || menu != EditorJsonUtility.ToJson(settings.menuButton.GetComponent<RectTransform>())
                || replay != EditorJsonUtility.ToJson(settings.replayButton.GetComponent<RectTransform>())
                || menuEvents != JsonUtility.ToJson(settings.menuButton.onClick)
                || replayEvents != JsonUtility.ToJson(settings.replayButton.onClick)
                || progress != PlayerPrefs.GetString(LevelProgressStore.DefaultKey, "")
                || dirty != UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty
                || Convert.ToBase64String(sceneBefore) != Convert.ToBase64String(File.ReadAllBytes(scenePath)))
                throw new InvalidOperationException("Unexpected settings, scene or progress change.");
            GameplayReplayVerifier.ValidateGameplayReferences();
            File.WriteAllText(Folder + "/complete.txt", "PASS: Lighter blue atlas imported and both sprite assets refreshed. Existing button positions, click actions, SettingsController, scene bytes, dirty state, gameplay hand slots and progress unchanged. Native preview rendered.");
            Debug.Log("SETTINGS BUTTON COLORS: PASS");
        }
        catch (Exception e) { File.WriteAllText(Folder + "/error.txt", e.ToString()); Debug.LogException(e); }
    }
}
