using System;
using System.Linq;
using Noddsay.Core;
using Noddsay.UI.Flow;
using Noddsay.Nodleihi.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Noddsay.Nodleihi.UI.NodleihiUi;

namespace Noddsay.Nodleihi.Editor
{
    /// <summary>Scoped migration of shared HUD widgets. Does not rebuild screens, stages or gameplay objects.</summary>
    public static class RaceActionHudInstaller
    {
        public const string StylePath = "Assets/_Project/Settings/UI/RaceActions.asset";
        public const string RootPath = "Assets/_Project/Prefabs/UI/Nodleihi/NodleihiUIRoot.prefab";
        [MenuItem("noddsay/UI/Apply Combo SOS Camera Widgets")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play before editing the prefab.");
            var root=PrefabUtility.LoadPrefabContents(RootPath);
            try { Configure(root.GetComponent<NodleihiFlow>());PrefabUtility.SaveAsPrefabAsset(root,RootPath); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }
        public static void Configure(NodleihiFlow flow)
        {
            var style=AssetDatabase.LoadAssetAtPath<RaceActionStyle>(StylePath);
            if(!style) { style=ScriptableObject.CreateInstance<RaceActionStyle>();AssetDatabase.CreateAsset(style,StylePath); }
            NodleihiUi.Font=flow.bodyFont;Heading=flow.titleFont;
            var race=flow.pages[(int)NodleihiPage.Race].transform;
            var views=new RaceComboView[MatchSession.TeamCount];
            for(int t=0;t<views.Length;t++)
            {
                var gauge=(RectTransform)race.Find("Gauge"+t);
                gauge.anchoredPosition=new Vector2(gauge.anchoredPosition.x,-408);
                gauge.sizeDelta=new Vector2(125,136);
                gauge.GetComponent<Graphic>().enabled=false;
                foreach(Transform child in gauge)
                    if(child.name!="Value" && child.name!="Caption" && child.name!="ComboRing" && child.name!="CaptionPlate")child.gameObject.SetActive(false);
                var ringNode=gauge.Find("ComboRing") as RectTransform;
                if(!ringNode)ringNode=Node(gauge,"ComboRing",4,0,117,117);
                if(!ringNode.GetComponent<CanvasRenderer>())ringNode.gameObject.AddComponent<CanvasRenderer>();
                var ring=ringNode.GetComponent<RaceActionGraphic>() ?? ringNode.gameObject.AddComponent<RaceActionGraphic>();
                ring.style=style;ring.shape=RaceActionGraphic.Shape.ComboRing;ring.raycastTarget=false;
                var plate=gauge.Find("CaptionPlate") as RectTransform;
                if(!plate)
                {
                    plate=Panel(gauge,"CaptionPlate",0,112,125,24,style.gold,11).rectTransform;
                    Panel(plate,"Inset",2,2,121,20,style.cream,9);
                }
                var value=gauge.Find("Value").GetComponent<TMP_Text>();
                value.rectTransform.anchoredPosition=new Vector2(15,-36);value.rectTransform.sizeDelta=new Vector2(95,45);
                value.fontSize=27;value.textWrappingMode=TextWrappingModes.NoWrap;value.fontStyle=FontStyles.Bold;
                var caption=gauge.Find("Caption").GetComponent<TMP_Text>();
                caption.rectTransform.anchoredPosition=new Vector2(2,-112);caption.rectTransform.sizeDelta=new Vector2(121,24);
                caption.fontSize=14;caption.fontStyle=FontStyles.Bold;caption.color=style.ink;caption.textWrappingMode=TextWrappingModes.NoWrap;
                value.transform.SetAsLastSibling();caption.transform.SetAsLastSibling();
                var view=gauge.GetComponent<RaceComboView>() ?? gauge.gameObject.AddComponent<RaceComboView>();
                view.style=style;view.ring=ring;view.valueLabel=value;view.caption=caption;
                view.Present(0,flow.rules ? flow.rules.ComboCapacity : 1,false);views[t]=view;
            }
            ConfigureSos(flow);
            foreach(var page in new[]{NodleihiPage.Camera,NodleihiPage.Race})
                foreach(var feed in flow.pages[(int)page].GetComponentsInChildren<RawImage>(true).Where(r=>r.name=="Feed"))
                {
                    var node=feed.transform.parent.Find("PlayerDivider") as RectTransform;
                    if(!node)node=Node(feed.transform.parent,"PlayerDivider",0,0,1,1);
                    if(!node.GetComponent<CanvasRenderer>())node.gameObject.AddComponent<CanvasRenderer>();
                    var source=feed.rectTransform;
                    node.anchorMin=source.anchorMin;node.anchorMax=source.anchorMax;node.pivot=source.pivot;
                    node.anchoredPosition=source.anchoredPosition;node.sizeDelta=source.sizeDelta;
                    var divider=node.GetComponent<CameraPlayerDivider>() ?? node.gameObject.AddComponent<CameraPlayerDivider>();
                    divider.style=style;divider.raycastTarget=false;divider.SetSplit(.5f);node.SetAsLastSibling();
                }
            var so=new SerializedObject(flow);var property=so.FindProperty("raceComboViews");property.arraySize=views.Length;
            for(int i=0;i<views.Length;i++)property.GetArrayElementAtIndex(i).objectReferenceValue=views[i];
            so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(flow);
            RaceHudLayoutInstaller.Configure(flow);
        }

        [MenuItem("noddsay/UI/Apply SOS Cooldown Widgets")]
        public static void ApplySos()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before editing the prefab.");
            var root = PrefabUtility.LoadPrefabContents(RootPath);
            try { ConfigureSos(root.GetComponent<NodleihiFlow>()); PrefabUtility.SaveAsPrefabAsset(root, RootPath); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void ConfigureSos(NodleihiFlow flow)
        {
            var style = AssetDatabase.LoadAssetAtPath<RaceActionStyle>(StylePath);
            if (!style) throw new InvalidOperationException("Assign the shared RaceActions style first.");
            NodleihiUi.Font = flow.bodyFont; Heading = flow.titleFont;
            var race = flow.pages[(int)NodleihiPage.Race].transform;
            var views = new RaceSosView[MatchSession.TeamCount];
            for (int t = 0; t < views.Length; t++)
            {
                var sos = (RectTransform)race.Find("Sos" + t);
                sos.anchoredPosition = new Vector2(t == 0 ? 155 : 1041, -451);
                sos.sizeDelta = new Vector2(84, 84);
                var button = sos.GetComponent<Button>();
                sos.GetComponent<Graphic>().enabled = false;
                foreach (Transform child in sos)
                    if (child.name != "Label" && child.name != "CooldownSkill" && child.name != "CooldownHint") child.gameObject.SetActive(false);
                var node = sos.Find("CooldownSkill") as RectTransform;
                if (!node) node = Node(sos, "CooldownSkill", 0, 0, 72, 72);
                node.anchorMin = Vector2.zero; node.anchorMax = Vector2.one;
                node.offsetMin = node.offsetMax = Vector2.zero;
                var graphic = node.GetComponent<SosCooldownGraphic>() ?? node.gameObject.AddComponent<SosCooldownGraphic>();
                graphic.style = style; graphic.raycastTarget = true;
                button.targetGraphic = graphic; button.transition = Selectable.Transition.ColorTint;
                var colors = button.colors;
                colors.normalColor = colors.disabledColor = Color.white;
                colors.highlightedColor = new Color(1, .94f, .84f); colors.pressedColor = new Color(.8f, .8f, .8f);
                button.colors = colors;
                var label = sos.Find("Label").GetComponent<TMP_Text>();
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = new Vector2(.5f, .5f);
                label.rectTransform.sizeDelta = new Vector2(64, 28);
                label.fontSize = 24; label.fontStyle = FontStyles.Bold; label.textWrappingMode = TextWrappingModes.NoWrap;
                label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
                var hintNode = sos.Find("CooldownHint");
                var hint = hintNode ? hintNode.GetComponent<TMP_Text>() : Text(sos, "CooldownHint", style.sosLabel, 4, 12, 64, 18, 12, style.cream, true);
                hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = hint.rectTransform.pivot = new Vector2(.5f, .5f);
                hint.rectTransform.anchoredPosition = new Vector2(0, 1);
                hint.rectTransform.sizeDelta = new Vector2(64, 26);
                hint.fontSize = 20; hint.fontStyle = FontStyles.Bold; hint.alignment = TextAlignmentOptions.Center;
                hint.raycastTarget = false;
                graphic.transform.SetAsFirstSibling(); hint.transform.SetAsLastSibling(); label.transform.SetAsLastSibling();
                var view = sos.GetComponent<RaceSosView>() ?? sos.gameObject.AddComponent<RaceSosView>();
                view.style = style; view.graphic = graphic; view.button = button; view.label = label; view.hint = hint;
                view.Present(0, flow.rules ? flow.rules.EmergencyCooldownSeconds : 0, true);
                views[t] = view;
            }
            var so = new SerializedObject(flow); var property = so.FindProperty("raceSosViews"); property.arraySize = views.Length;
            for (int i = 0; i < views.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = views[i];
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(flow);
        }
    }
}
