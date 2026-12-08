using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class RewardedAdTextEditVerifier
{
    const string Pending = "Temp/RemainingEditable/Verify.pending";
    static RewardedAdTextEditVerifier() { EditorApplication.update += Check; }
    static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static void Check()
    {
        if (!File.Exists(Pending) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.Delete(Pending);
        GameObject copy = null;
        RectTransform original = null;
        GoHomeShopScrollLayout layout = null;
        try
        {
            layout = Object.FindFirstObjectByType<GoHomeShopScrollLayout>(FindObjectsInactive.Include);
            Require(layout != null && layout.goldContent != null, "Coin shop missing.");
            original = layout.goldContent;
            var saved = original.GetComponentInChildren<GoHomeRewardedAdCard>(true);
            Require(saved != null, "Saved reward card missing.");
            Undo.RecordObject(saved.remainingLabel, "Allow Remaining font size edits");
            saved.remainingLabel.enableAutoSizing = false;
            EditorUtility.SetDirty(saved.remainingLabel);
            EditorSceneManager.MarkSceneDirty(saved.gameObject.scene);
            copy = Object.Instantiate(original.gameObject);
            copy.name = "Temporary Remaining edit check";
            copy.hideFlags = HideFlags.HideAndDontSave;
            copy.SetActive(false);
            layout.goldContent = copy.GetComponent<RectTransform>();
            var card = copy.GetComponentInChildren<GoHomeRewardedAdCard>(true);
            var text = card.remainingLabel;
            text.fontSize = 47;
            text.enableAutoSizing = false;
            text.color = Color.magenta;
            text.rectTransform.anchoredPosition += new Vector2(3, 7);
            Vector2 position = text.rectTransform.anchoredPosition;
            var button = card.watchButton;
            for (int i = 0; i < 2; i++)
            {
                layout.RebuildGold();
                Require(card != null && layout.goldContent.GetChild(0) == card.transform, "Ad card was replaced.");
                Require(card.remainingLabel == text && text.fontSize == 47 && !text.enableAutoSizing, "Inspector font size was overwritten.");
                Require(text.color == Color.magenta && text.rectTransform.anchoredPosition == position, "Text style or position was overwritten.");
                Require(card.watchButton == button, "Independent button was replaced.");
                Require(text.text.StartsWith("Remaining: "), "Live counter binding missing.");
            }
            File.WriteAllText("Temp/RemainingEditable/complete.txt", "PASS: Auto Size disabled for saved Remaining label. Two catalog rebuilds preserve the exact existing ad card, manually edited font size, color, position and independent button; live Remaining counter stays bound.");
            Debug.Log("EDITABLE REMAINING TEXT: PASS");
        }
        catch (Exception e) { File.WriteAllText("Temp/RemainingEditable/error.txt", e.ToString()); Debug.LogException(e); }
        finally
        {
            if (layout != null) layout.goldContent = original;
            if (copy != null) Object.DestroyImmediate(copy);
        }
    }
}
