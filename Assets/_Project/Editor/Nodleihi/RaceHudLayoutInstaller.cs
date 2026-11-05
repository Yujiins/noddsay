using System;
using Noddsay.UI.Flow;
using Noddsay.Nodleihi.UI;
using UnityEditor;
using UnityEngine;

namespace Noddsay.Nodleihi.Editor
{
    /// <summary>Updates only shared HUD layout bindings; never rebuilds a map or its screens.</summary>
    public static class RaceHudLayoutInstaller
    {
        public const string SettingsPath = "Assets/_Project/Settings/UI/RaceHudLayout.asset";
        [MenuItem("noddsay/UI/Apply Responsive Race HUD")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before editing the prefab.");
            var root = PrefabUtility.LoadPrefabContents(RaceActionHudInstaller.RootPath);
            try { Configure(root.GetComponent<NodleihiFlow>()); PrefabUtility.SaveAsPrefabAsset(root, RaceActionHudInstaller.RootPath); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        public static void Configure(NodleihiFlow flow)
        {
            var settings = AssetDatabase.LoadAssetAtPath<RaceHudLayoutSettings>(SettingsPath);
            if (!settings) { settings = ScriptableObject.CreateInstance<RaceHudLayoutSettings>(); AssetDatabase.CreateAsset(settings, SettingsPath); }
            var page = (RectTransform)flow.pages[(int)NodleihiPage.Race].transform;
            for (int team = 0; team < MatchSession.TeamCount; team++)
            {
                var camera = (RectTransform)page.Find("RaceCamera" + team);
                var view = camera.GetComponent<RaceTeamHudLayout>() ?? camera.gameObject.AddComponent<RaceTeamHudLayout>();
                view.settings = settings;
                view.actionStyle = AssetDatabase.LoadAssetAtPath<RaceActionStyle>(RaceActionHudInstaller.StylePath);
                view.page = page; view.cameraCard = camera;
                view.combo = (RectTransform)page.Find("Gauge" + team);
                view.comboGraphic = view.combo.GetComponent<RaceComboView>().ring.rectTransform;
                view.sos = (RectTransform)page.Find("Sos" + team);
                view.headerBottom = (RectTransform)page.Find("Item" + team + "_0");
                if (!view.headerBottom) throw new InvalidOperationException("Missing team item row: " + team);
                view.rightTeam = team != 0;
                view.combo.localScale = view.comboScale;
                view.sos.localScale = view.sosScale;
                view.RefreshLayout(); EditorUtility.SetDirty(view);
            }
        }
    }
}
