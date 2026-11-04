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
                var sos=race.Find("Sos"+t);var button=sos.GetComponent<Button>();
                sos.GetComponent<Graphic>().enabled=false;
                foreach(Transform child in sos)if(child.name!="Label"&&child.name!="SosBadge")child.gameObject.SetActive(false);
                var badgeNode=sos.Find("SosBadge") as RectTransform;
                if(!badgeNode)badgeNode=Node(sos,"SosBadge",0,0,85,55);
                if(!badgeNode.GetComponent<CanvasRenderer>())badgeNode.gameObject.AddComponent<CanvasRenderer>();
                var badge=badgeNode.GetComponent<RaceActionGraphic>() ?? badgeNode.gameObject.AddComponent<RaceActionGraphic>();
                badge.style=style;badge.shape=RaceActionGraphic.Shape.SosBadge;badge.color=style.sosRed;badge.raycastTarget=true;
                button.targetGraphic=badge;button.transition=Selectable.Transition.ColorTint;
                var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=style.sosHighlight;colors.pressedColor=style.sosPressed;colors.disabledColor=style.sosDisabled;button.colors=colors;
                var label=sos.Find("Label").GetComponent<TMP_Text>();label.text=style.sosLabel;label.color=style.sosRed;label.fontSize=22;label.fontStyle=FontStyles.Bold;label.transform.SetAsLastSibling();
            }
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
        }
    }
}
