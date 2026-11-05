using System;
using System.Linq;
using Noddsay.Nodleihi.MapSelection;
using Noddsay.Nodleihi.UI;
using Noddsay.StartScreen;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Noddsay.Nodleihi.Editor
{
    /// <summary>Uses the same action hierarchy as the title and character pages: cream, gold and navy.</summary>
    public static class MapSelectionButtonPalette
    {
        [MenuItem("noddsay/Map Selection/Match frontend button colours")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            MapSelectionWorkspace.StopPreview();
            var page = PrefabUtility.LoadPrefabContents(MapSelectionBuilder.PagePath);
            try
            {
                var view = page.GetComponent<MapSelectionPresentation>();
                Apply(page.transform.Find("Back").GetComponent<Button>(),false);
                Apply(view.overviewButton,false);
                Apply(view.beginButton,true);
                PrefabUtility.SaveAsPrefabAsset(page,MapSelectionBuilder.PagePath);
            }
            finally { PrefabUtility.UnloadPrefabContents(page); }
        }

        public static void Apply(Button button,bool primary)
        {
            var feedback = button.GetComponent<MapButtonFeedback>();
            var visual = feedback.content;
            float width = ((RectTransform)button.transform).rect.width;
            float height = ((RectTransform)button.transform).rect.height;
            var faceRect = feedback.face.rectTransform;
            if (primary)
            {
                const string path = "Assets/Hyper_Casual_UI/Sprites/Buttons/empty_buttons/yellow.png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                var border = new Vector4(26,24,26,24);
                if (importer.spriteBorder != border || importer.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    importer.spriteBorder = border;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
                var face = (Image)feedback.face;
                feedback.normalSprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                face.sprite = feedback.normalSprite;
                face.type = Image.Type.Sliced;
                face.preserveAspect = false;
                face.pixelsPerUnitMultiplier = feedback.normalSprite.rect.height / height;
                feedback.normalFace = feedback.hoverFace = Color.white;
                feedback.pressedFace = NodleihiUi.Hex("EFD8A7");
                feedback.disabledFace = new Color(.9f,.94f,.94f);
                feedback.disabledForeground = NodleihiUi.Cream;
            }
            else
            {
                // Keep the compact capsule, with a narrow wood-coloured edge rather than the
                // previous dark-teal texture. The larger character-page board would crowd 44px actions.
                if (feedback.face is Image oldImage) Object.DestroyImmediate(oldImage);
                var face = faceRect.GetComponent<RoundedPanel>();
                if (!face) face = faceRect.gameObject.AddComponent<RoundedPanel>();
                SetRect(faceRect,3,3,width-6,height-6);
                face.radius = (height-6)*.5f;
                feedback.face = face;
                feedback.normalSprite = feedback.disabledSprite = null;
                var shadow = Panel(visual,"Palette shadow",0,3,width,height,new Color(.25f,.13f,.06f,.22f));
                var edge = Panel(visual,"Wood edge",0,0,width,height,NodleihiUi.Hex("6C351B"));
                var inset = Panel(visual,"Warm inset",1,1,width-2,height-2,NodleihiUi.Hex("F4BE70"));
                shadow.transform.SetSiblingIndex(1); edge.transform.SetSiblingIndex(2); inset.transform.SetSiblingIndex(3);
                faceRect.SetSiblingIndex(4);
                feedback.shadow = shadow;
                feedback.shadowColor = shadow.color;
                feedback.normalFace = NodleihiUi.Cream;
                feedback.hoverFace = NodleihiUi.Hex("FFFBEF");
                feedback.pressedFace = NodleihiUi.Hex("EED9B3");
                feedback.disabledFace = NodleihiUi.Hex("C4B8A1");
                feedback.disabledForeground = NodleihiUi.Hex("62625B");
            }
            feedback.face.color = feedback.normalFace;
            if (feedback.face is RoundedPanel panel)
                panel.bottomColor = feedback.normalFace * new Color(.96f,.96f,.96f,1);
            feedback.face.raycastTarget = true;
            button.targetGraphic = feedback.face;
            feedback.normalBorder = feedback.disabledBorder = new Color(1,1,1,0);
            feedback.hoverBorder = NodleihiUi.Hex("FFE3A0");
            feedback.foregrounds = visual.GetComponentsInChildren<Graphic>(true)
                .Where(graphic => graphic is TMP_Text || graphic is MapSelectionGlyph).ToArray();
            feedback.normalForeground = NodleihiUi.Navy;
            foreach (var foreground in feedback.foregrounds) foreground.color = feedback.normalForeground;
        }

        private static RoundedPanel Panel(Transform parent,string name,float x,float y,float width,float height,Color color)
        {
            var rect = parent.Find(name) as RectTransform;
            if (!rect) rect = NodleihiUi.Node(parent,name,x,y,width,height);
            SetRect(rect,x,y,width,height);
            var panel = rect.GetComponent<RoundedPanel>();
            if (!panel) panel = rect.gameObject.AddComponent<RoundedPanel>();
            panel.color = panel.bottomColor = color; panel.radius = height*.5f; panel.raycastTarget = false;
            return panel;
        }

        private static void SetRect(RectTransform rect,float x,float y,float width,float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0,1);
            rect.anchoredPosition = new Vector2(x,-y); rect.sizeDelta = new Vector2(width,height);
        }
    }
}
