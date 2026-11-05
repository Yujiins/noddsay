using System;
using System.IO;
using Noddsay.Nodleihi.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Noddsay.Nodleihi.Editor
{
    [InitializeOnLoad]
    public static class RaceHudLayoutReview
    {
        public const string Report = "Artifacts/HudLayoutReview/review.txt";
        private static int passed;
        private static readonly Vector3[] Corners = new Vector3[4];
        private const string PlayKey = "Noddsay.RaceHudLayoutReview";
        private static NodleihiFlow flow;
        private static double started, due;
        private static int phase;
        static RaceHudLayoutReview()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PlayKey,false))
                {
                    SessionState.EraseBool(PlayKey); flow=null;phase=0;
                    started=EditorApplication.timeSinceStartup;due=0;
                    EditorApplication.update -= PlayTick; EditorApplication.update += PlayTick;
                }
                if (change == PlayModeStateChange.ExitingPlayMode) { EditorApplication.update -= PlayTick; Time.timeScale=1; }
            };
        }

        [MenuItem("noddsay/Product/Review Responsive Race HUD In Play")]
        public static void RunPlay()
        {
            SessionState.SetBool(PlayKey,true);
            StagePlaytestLauncher.RunScene("Assets/_Project/Scenes/Stage01_River.unity");
        }
        private static void PlayTick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup-started>100) throw new TimeoutException("HUD play review timed out.");
                if (!flow) flow=Object.FindAnyObjectByType<NodleihiFlow>();
                if (!flow || !flow.StageReady || !flow.RaceRunning || flow.Current != NodleihiPage.Race || EditorApplication.timeSinceStartup<due) return;
                if (phase == 0)
                {
                    Time.timeScale=0;
                    Canvas.ForceUpdateCanvases();
                    foreach(var view in flow.GetComponentsInChildren<RaceTeamHudLayout>(true)) { view.RefreshLayout();AssertLayout(view); }
                    due=EditorApplication.timeSinceStartup+.8;
                }
                if (phase == 1 || phase == 3)
                {
                    ScreenCapture.CaptureScreenshot(Path.GetFullPath("Artifacts/HudLayoutReview/"+(phase==1?"normal":"tall-camera")+".png"),2);
                    due=EditorApplication.timeSinceStartup+.8;
                }
                if (phase == 2)
                {
                    foreach(var view in flow.GetComponentsInChildren<RaceTeamHudLayout>(true))
                    {
                        view.cameraCard.localScale=new Vector3(1,2,1);
                        view.cameraCard.anchoredPosition=new Vector2(view.cameraCard.anchoredPosition.x,-300);
                        view.RefreshLayout();AssertLayout(view);
                    }
                    due=EditorApplication.timeSinceStartup+.8;
                }
                if (phase == 4)
                {
                    File.AppendAllText(Report,"SUCCESS runtime resize, both teams, normal + tall camera screenshots\n");
                    EditorApplication.update-=PlayTick; Time.timeScale=1; EditorApplication.isPlaying=false;
                }
                phase++;
            }
            catch(Exception error)
            {
                File.AppendAllText(Report,"FAIL Play "+error+"\n"); EditorApplication.update-=PlayTick; Time.timeScale=1; EditorApplication.isPlaying=false;
                Debug.LogException(error);
            }
        }

        [MenuItem("noddsay/Product/Review Responsive Race HUD")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            Directory.CreateDirectory(Path.GetDirectoryName(Report)); File.WriteAllText(Report, "RUNNING: isolated shared HUD prefab; no physical webcam required.\n");
            passed = 0;
            var root = PrefabUtility.LoadPrefabContents(RaceActionHudInstaller.RootPath);
            try
            {
                var views = root.GetComponentsInChildren<RaceTeamHudLayout>(true);
                Check(views.Length == 2, "both teams have explicit layout bindings");
                var canvas = root.GetComponentInChildren<Canvas>(true);
                canvas.GetComponent<CanvasScaler>().enabled = false;
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.transform.localScale = Vector3.one;
                var sizes = new[] { new Vector2(230, 200), new Vector2(320, 240), new Vector2(400, 190),
                    new Vector2(230, 420), new Vector2(180, 500), new Vector2(525, 360) };
                foreach (Vector2 pageSize in new[] { new Vector2(1280,720), new Vector2(1280,960), new Vector2(1920,720) })
                foreach (Vector2 size in sizes)
                foreach (Vector3 cameraScale in new[] { Vector3.one, new Vector3(1.15f,.9f,1) })
                foreach (var view in views)
                {
                    view.page.sizeDelta = pageSize;
                    var card = view.cameraCard;
                    card.anchorMin = card.anchorMax = card.pivot = view.rightTeam ? Vector2.right : Vector2.zero;
                    card.sizeDelta = size; card.localScale = cameraScale;
                    card.anchoredPosition = new Vector2(view.rightTeam ? -20 : 20,20);
                    Rect before = Bounds(card, view.page);
                    view.RefreshLayout();
                    AssertLayout(view);
                    Rect after=Bounds(card,view.page);
                    Check(Mathf.Abs(before.xMin-after.xMin)<.01f&&Mathf.Abs(before.xMax-after.xMax)<.01f&&Mathf.Abs(before.yMin-after.yMin)<.01f&&after.height<=before.height+.01f,"camera horizontal span and bottom stay fixed; tall previews reserve the action row");
                    Vector2 position = view.combo.anchoredPosition;
                    Vector3 scale = view.combo.localScale;
                    view.RefreshLayout();
                    Check((view.combo.anchoredPosition-position).sqrMagnitude < .0001f && (view.combo.localScale-scale).sqrMagnitude < .0001f, "repeated layout does not drift");
                }
                foreach (var view in views)
                {
                    var combo = view.combo.GetComponent<RaceComboView>();
                    var sos = view.sos.GetComponent<RaceSosView>();
                    combo.Present(5, 10, false); sos.Present(12, 20, true);
                    string comboText = combo.valueLabel.text;
                    float recovery = sos.graphic.RecoveryProgress;
                    view.cameraCard.sizeDelta = new Vector2(270, 310); view.RefreshLayout();
                    Check(combo.valueLabel.text == comboText && Mathf.Approximately(sos.graphic.RecoveryProgress,recovery), "resizing leaves combo and SOS cooldown state intact");
                    Vector2 position = view.combo.anchoredPosition;
                    combo.Present(10, 10, true); view.RefreshLayout();
                    Check((view.combo.anchoredPosition-position).sqrMagnitude < .0001f, "MAX reserves its aura without moving the controls");
                    view.cameraCard.gameObject.SetActive(false); view.cameraCard.gameObject.SetActive(true);
                    Canvas.ForceUpdateCanvases(); AssertLayout(view);
                    Check(view.cameraCard.GetComponentInChildren<CameraPlayerDivider>(true), "player separator remains connected");
                    Check(view.cameraCard.GetComponentInChildren<RawImage>(true), "live feed remains connected");
                }
                File.AppendAllText(Report, "SUCCESS " + passed + " checks\n"); Debug.Log("[RaceHudLayoutReview] SUCCESS " + passed);
            }
            catch (Exception error) { File.AppendAllText(Report, "FAIL " + error + "\n"); throw; }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void AssertLayout(RaceTeamHudLayout view)
        {
            Rect card = Bounds(view.cameraCard,view.page), combo = Bounds(view.combo,view.page), sos = Bounds(view.sos,view.page);
            float glow = view.actionStyle.maxGlowEnabled ? view.actionStyle.maxGlowSpread * 1.1f + 4 : 4;
            Rect aura = Expand(Bounds(view.comboGraphic,view.page),glow*view.combo.localScale.x);
            Rect visualCombo = Rect.MinMaxRect(Mathf.Min(combo.xMin,aura.xMin),Mathf.Min(combo.yMin,aura.yMin),Mathf.Max(combo.xMax,aura.xMax),Mathf.Max(combo.yMax,aura.yMax));
            Rect visualSos = Expand(sos,2*view.sos.localScale.x);
            Check(!visualCombo.Overlaps(card) && !visualSos.Overlaps(card), "camera clears combo, MAX aura and SOS");
            Check(!visualCombo.Overlaps(visualSos), "SOS and booster do not overlap each other");
            Check(Mathf.Abs(visualCombo.center.y-visualSos.center.y)<.03f && (visualCombo.xMax<=visualSos.xMin || visualSos.xMax<=visualCombo.xMin), "SOS and booster remain a horizontally aligned row, never a vertical stack");
            Check(visualCombo.xMin>=card.xMin-.02f&&visualCombo.xMax<=card.xMax+.02f&&visualSos.xMin>=card.xMin-.02f&&visualSos.xMax<=card.xMax+.02f,"both actions including MAX aura stay inside the camera's horizontal span");
            Rect page = view.page.rect;
            Check(visualCombo.xMin >= page.xMin-.01f && visualCombo.xMax <= page.xMax+.01f &&
                visualSos.xMin >= page.xMin-.01f && visualSos.xMax <= page.xMax+.01f, "actions stay on screen");
            Check(view.rightTeam ? Mathf.Min(visualCombo.xMin,visualSos.xMin) >= page.center.x :
                Mathf.Max(visualCombo.xMax,visualSos.xMax) <= page.center.x, "actions stay within their own team viewport");
            float header = Bounds(view.headerBottom,view.page).yMin;
            Check(Mathf.Max(visualCombo.yMax,visualSos.yMax) <= header+.01f && Mathf.Min(visualCombo.yMin,visualSos.yMin) >= page.yMin-.01f, "actions clear the header and bottom edge");
            Check(view.combo.rect.width*view.combo.localScale.x>=76&&view.sos.rect.width*view.sos.localScale.x>=32,"compact action faces remain readable at supported camera sizes");
        }
        private static Rect Expand(Rect rect,float padding) => Rect.MinMaxRect(rect.xMin-padding,rect.yMin-padding,rect.xMax+padding,rect.yMax+padding);
        private static bool Near(Rect a,Rect b) => (a.min-b.min).sqrMagnitude < .0001f && (a.size-b.size).sqrMagnitude < .0001f;
        private static Rect Bounds(RectTransform target,RectTransform page)
        {
            target.GetWorldCorners(Corners); Vector2 min = page.InverseTransformPoint(Corners[0]), max = min;
            for (int i=1;i<Corners.Length;i++) { Vector2 p=page.InverseTransformPoint(Corners[i]); min=Vector2.Min(min,p);max=Vector2.Max(max,p); }
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
        private static void Check(bool valid,string description)
        {
            if (!valid) throw new InvalidOperationException(description);
            passed++; File.AppendAllText(Report,"PASS "+description+"\n");
        }
    }
}
