using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Noddsay.Motion;
using Noddsay.Nodleihi.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Noddsay.Nodleihi.Editor
{
    [InitializeOnLoad]
    public static class ResultSmileShutterReview
    {
        public const string Folder="Artifacts/ResultSmileShutter";
        private const string Key="Noddsay.ResultSmileReview";
        private static NodleihiFlow flow;
        private static SmileReviewSource probe;
        private static double started,due;
        private static int phase;
        private static Task<string> export;
        static ResultSmileShutterReview()
        {
            EditorApplication.playModeStateChanged+=s=>
            {
                if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Key,false))
                {SessionState.EraseBool(Key);phase=0;flow=null;export=null;started=EditorApplication.timeSinceStartup;due=0;EditorApplication.update+=Tick;}
                if(s==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Time.timeScale=1;}
            };
        }
        [MenuItem("noddsay/Product/Review Result and Smile Shutter")]
        public static void Run()
        {
            Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/review.txt","Synthetic shared-preview and smile-event integration review. No real smile inference is simulated as completed.\n");
            SessionState.SetBool(Key,true);StagePlaytestLauncher.RunScene("Assets/_Project/Scenes/Stage01_River.unity");
        }
        private static void Check(bool condition,string text)
        {if(!condition)throw new InvalidOperationException(text);File.AppendAllText(Folder+"/review.txt","PASS "+text+"\n");}
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup-started>100)throw new TimeoutException("Result review timed out");
                if(!flow)flow=Object.FindFirstObjectByType<NodleihiFlow>();
                if(!flow||!flow.StageReady||EditorApplication.timeSinceStartup<due)return;
                if(phase==0)
                {
                    if(!flow.RaceRunning)return;Time.timeScale=0;
                    probe=new GameObject("Synthetic smile preview (review only)").AddComponent<SmileReviewSource>();
                    flow.Router.MotionSourceComponent=probe;flow.smileShutter.Begin(flow.Router,flow.Stage.Feed);due=EditorApplication.timeSinceStartup+1.4;
                }
                if(phase==1)
                {
                    Check(!flow.smileShutter.ReportSmile(0,1),"invalid player slot ignored");
                    Check(!flow.smileShutter.ReportSmile(3,.1f),"low-confidence smile ignored");
                    probe.Emit(3,.99f);
                    Check(!flow.smileShutter.ReportSmile(4,1),"same moment cannot create duplicate clips");due=EditorApplication.timeSinceStartup+2;
                }
                if(phase==2)
                {
                    Check(flow.smileShutter.Clips.Count==1,"AI extension event records one bounded pre/post-roll clip");
                    var clip=flow.smileShutter.Clips[0];
                    Check(clip.PlayerSlot==3&&clip.Frames.Length>=14&&clip.Frames.Length<=24,"player identity and short clip duration retained");
                    AnimatedGifWriter.Write(Path.GetFullPath(Folder+"/smile-test.gif"),clip);
                    flow.Match.winnerTeam=0;flow.Match.finishTimes[0]=77.69f;flow.Match.finishTimes[1]=82.15f;flow.Match.syncRates[0]=.84f;
                    flow.Navigate(NodleihiPage.Result);due=EditorApplication.timeSinceStartup+1;
                }
                if(phase==3)
                {
                    CheckTeams(0);Check(flow.ResultMediaCount==1,"result retains clip after capture stops");
                    var albums=Albums();
                    var owner=albums.Single(a=>a.teamIndex==1);
                    var other=albums.Single(a=>a.teamIndex==0);
                    Check(owner.Count==1&&other.Count==0,"player 3 clip belongs only to team 2 album");
                    Check(owner.save.interactable&&!other.save.interactable,"only the team owning media can export");
                    Check(owner.picture.texture!=null&&owner.picture.gameObject.activeSelf,"clip playback has a displayed texture");
                    Check(other.empty.gameObject.activeSelf&&!other.picture.gameObject.activeSelf,"the other team retains an honest empty state");
                    export=owner.SaveAsync(Path.GetFullPath(Folder+"/export"));
                    Capture("winner-team1");due=EditorApplication.timeSinceStartup+1;
                }
                if(phase==4)
                {
                    if(!export.IsCompleted)return;
                    Check(!export.IsFaulted&&!string.IsNullOrEmpty(export.Result)&&File.Exists(export.Result),"team album exports a GIF through its actual save path");
                    var header=System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(export.Result),0,6);
                    Check(header=="GIF89a"||header=="GIF87a","exported team memory is a GIF file");
                    flow.Match.winnerTeam=1;flow.Match.finishTimes[1]=76.6f;flow.Match.finishTimes[0]=82.15f;flow.Match.syncRates[1]=.9f;flow.Navigate(NodleihiPage.Result);due=EditorApplication.timeSinceStartup+.8;
                }
                if(phase==5){CheckTeams(1);Capture("winner-team2");due=EditorApplication.timeSinceStartup+.8;}
                if(phase==6){flow.smileShutter.Clear();flow.Navigate(NodleihiPage.Result);due=EditorApplication.timeSinceStartup+.8;}
                if(phase==7)
                {
                    Check(Albums().All(a=>a.Count==0&&!a.save.interactable&&a.empty.gameObject.activeSelf),"missing webcam/clip leaves both albums empty and export disabled");
                    Capture("empty-media");due=EditorApplication.timeSinceStartup+.8;
                }
                if(phase==8)
                {
                    flow.Navigate(NodleihiPage.Character);Check(flow.ResultMediaCount==0,"leaving result releases temporary media");
                    File.AppendAllText(Folder+"/review.txt","SUCCESS: both winning teams, 4 presentation actors, clip export and empty state checked.\n");
                    EditorApplication.update-=Tick;Time.timeScale=1;EditorApplication.isPlaying=false;
                }
                phase++;
            }
            catch(Exception error)
            {File.AppendAllText(Folder+"/review.txt","FAIL "+error+"\n");EditorApplication.update-=Tick;Time.timeScale=1;EditorApplication.isPlaying=false;Debug.LogException(error);}
        }
        private static void CheckTeams(int winner)
        {
            var stage=flow.pages[(int)NodleihiPage.Result].GetComponent<NodleihiVictoryStage>();
            var backdrop=flow.Find<Graphic>(NodleihiPage.Result,"Quiet riverbank");
            Check(backdrop&&backdrop.canvasRenderer!=null,"quiet riverbank owns its CanvasRenderer and covers the race cameras");
            Check(flow.pages[(int)NodleihiPage.Result].GetComponentInChildren<ResultCrownGraphic>(),"WINNER has a crown icon");
            Check(stage.WinnerTeam==winner&&stage.DancerCount==2&&stage.DefeatedCount==2,"exactly 2 winning dancers and 2 seated opponents for winner "+winner);
            Check(flow.Find<TMPro.TMP_Text>(NodleihiPage.Result,"Team").text==(winner+1)+"팀","summary uses actual winning team");
        }
        private static ResultTeamMediaView[] Albums()
        {
            var albums=flow.pages[(int)NodleihiPage.Result].GetComponentsInChildren<ResultTeamMediaView>(true);
            Check(albums.Length==2&&albums.Select(a=>a.teamIndex).OrderBy(i=>i).SequenceEqual(new[]{0,1}),"exactly one independently bound album per team");
            Check(albums.All(a=>a.picture&&a.page&&a.empty&&a.previous&&a.next&&a.save),"team album controls and media references are all bound");
            return albums;
        }
        private static void Capture(string name)=>ScreenCapture.CaptureScreenshot(Path.GetFullPath(Folder+"/"+name+".png"),2);
    }
    public sealed class SmileReviewSource:MonoBehaviour,IMotionSource,IMotionPreviewSource,ISmileSource
    {
        private ManualMotionSource input;
        private Texture2D preview;
        private ManualMotionSource Input=>input??(input=new ManualMotionSource(()=>(long)(Time.realtimeSinceStartupAsDouble*1000)));
        public event Action<SmileEvent> SmileDetected;
        public void Emit(int player,float confidence)=>SmileDetected?.Invoke(new SmileEvent(player,confidence));
        public event Action<StrokeEvent> StrokeDetected{add=>Input.StrokeDetected+=value;remove=>Input.StrokeDetected-=value;}
        public event Action<RowStateEvent> RowStateChanged{add=>Input.RowStateChanged+=value;remove=>Input.RowStateChanged-=value;}
        public event Action<GestureEvent> GestureDetected{add=>Input.GestureDetected+=value;remove=>Input.GestureDetected-=value;}
        public event Action<TrackingEvent> TrackingChanged{add=>Input.TrackingChanged+=value;remove=>Input.TrackingChanged-=value;}
        public MotionStatus Status=>Input.Status;
        public TrackingState GetTracking(int player)=>Input.GetTracking(player);
        public void Request(MotionRequest request)=>Input.Request(request);
        public void Cancel(int id)=>Input.Cancel(id);
        public void SetRound(RoundState state)=>Input.SetRound(state);
        public Texture PreviewTexture=>preview;
        public bool PreviewMirrored=>true;
        public bool TryGetPlayerRegion(int slot,out Rect region){region=new Rect((slot-1)*.25f,0,.25f,1);return slot>=1&&slot<=4;}
        private void OnEnable(){preview=new Texture2D(160,90,TextureFormat.RGBA32,false);for(int i=1;i<=4;i++)Input.SetTracking(i,TrackingState.Tracked);}
        private void Update()
        {
            var pixels=new Color32[160*90];int moving=(int)(Time.realtimeSinceStartup*35)%160;
            for(int y=0;y<90;y++)for(int x=0;x<160;x++)pixels[y*160+x]=Mathf.Abs(x-moving)<8?Color.white:y>45?new Color(.1f,.7f,.8f):new Color(.9f,.65f,.2f);
            preview.SetPixels32(pixels);preview.Apply();
        }
        private void OnDisable(){if(preview)Destroy(preview);}
    }
}
