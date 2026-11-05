using System;
using System.IO;
using System.Reflection;
using Noddsay.Core;
using Noddsay.EnvironmentSandbox;
using Noddsay.Gameplay;
using Noddsay.Nodleihi;
using Noddsay.Nodleihi.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Noddsay.Editor
{
    /// <summary>Boundary checks for same-zone timing, followed by the actual map/HUD/boat recovery path.</summary>
    [InitializeOnLoad]
    public static class AutomaticRecoveryReview
    {
        private const string Folder="Artifacts/AutomaticRecovery", Key="Noddsay.AutomaticRecoveryReview";
        private static NodleihiFlow flow;
        private static float raceAt, cooldownUntil;
        private static double deadline;
        private static int phase;
        private static bool sawHidden,sawVisible,sawStart;
        private static readonly bool[] countdowns=new bool[3];
        static AutomaticRecoveryReview()
        {
            EditorApplication.playModeStateChanged+=s=>
            {
                if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Key,false))
                {SessionState.EraseBool(Key);flow=null;phase=0;deadline=EditorApplication.timeSinceStartup+100;sawHidden=sawVisible=sawStart=false;Array.Clear(countdowns,0,3);EditorApplication.update+=Tick;}
                if(s==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Time.timeScale=1;}
            };
        }
        private static void Check(bool value,string label)
        {if(!value)throw new InvalidOperationException(label);File.AppendAllText(Folder+"/review.txt","PASS "+label+"\n");}
        [MenuItem("noddsay/Product/Review Automatic Stuck Recovery")]
        public static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play first.");
            Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/review.txt","Same-zone recovery + registered-map countdown integration. Simulated keyboard source.\n");
            var timer=new CourseStallTimer();
            Check(!timer.Tick(7,0,3,10)&&!timer.Tick(7,9.99f,3,10)&&timer.Tick(7,10,3,10),"10 seconds inclusive; 9.99 seconds is too soon");
            timer.Reset(7,0);Check(!timer.Tick(10.1f,9,3,10)&&!timer.Tick(10.1f,10,3,10)&&timer.Tick(10.1f,19,3,10),"leaving the route zone resets the timer");
            timer.Reset(7,0);timer.Tick(8,4,3,10);timer.Tick(6,8,3,10);Check(timer.Tick(7,10,3,10),"bobbing and small oscillations cannot postpone recovery indefinitely");
            timer.Clear();Check(!timer.Tick(7,100,3,10),"clear/restart begins a fresh interval");
            var rules=AssetDatabase.LoadAssetAtPath<GameRules>("Assets/_Project/Settings/GameRules.asset");Check(rules.AutoRecoverySeconds==10,"shared rules asset saves the requested 10-second timeout");
            SessionState.SetBool(Key,true);StagePlaytestLauncher.RunScene("Assets/_Project/Scenes/Stage01_River.unity");
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException("Automatic recovery phase "+phase);
                if(!flow)flow=Object.FindFirstObjectByType<NodleihiFlow>();if(!flow||!flow.StageReady)return;
                if(flow.raceStartSignal&&flow.raceStartSignal.IsVisible)
                {int n=flow.raceStartSignal.Remaining;if(n>=1&&n<=3)countdowns[n-1]=true;if(flow.raceStartSignal.IsShowingStart)sawStart=true;}
                if(phase==0)
                {
                    if(!flow.RaceRunning)return;
                    if(!sawStart)return;
                    Check(countdowns[0]&&countdowns[1]&&countdowns[2],"registered-map direct Play renders all three traffic-light steps before START");
                    var race=flow.Stage.Race;race.Hold();race.Begin();raceAt=Time.time;
                    for(int team=0;team<2;team++)flow.Stage.Boat(team).Body.constraints|=RigidbodyConstraints.FreezePositionX|RigidbodyConstraints.FreezePositionZ;
                    // This fixture already has a running manual SOS recharge. Automatic recovery must retain its deadline.
                    cooldownUntil=Time.time+20;
                    typeof(KeyboardRowingBoat).GetField("escapeReadyAt",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(flow.Stage.Boat(0),cooldownUntil);
                    phase=1;return;
                }
                var boat=flow.Stage.Boat(0);
                if(phase==1)
                {
                    if(Time.time-raceAt<9.8f){CheckEarly(boat);return;}
                    if(boat.AutomaticRecoveries==0)return;
                    Check(Time.time-raceAt>=10,"actual session does not recover before ten racing seconds");
                    Check(boat.IsEscapeHeld&&boat.AutomaticRecoveries==1&&boat.EmergencyEscapes==0,"one automatic blink/hold without consuming SOS");
                    var projection=TropicalRiverCourse.Project(boat.Body.position);float t=projection.Parameter;
                    Check(Mathf.Abs(Vector3.Dot(boat.Body.position-TropicalRiverCourse.Center(t),TropicalRiverCourse.Right(t)))<.03f,"raft is returned to the river centreline");
                    Check(Mathf.Abs(boat.EscapeCooldownRemaining-(cooldownUntil-Time.time))<.01f,"manual SOS recharge deadline is unchanged");
                    Check(boat.RouteDistance<=7.1f,"automatic recovery cannot skip checkpoints or advance course progress");
                    Check(!boat.TryAutomaticRecovery(1.5f),"re-entrant automatic recovery is rejected during blinking");
                    phase=2;return;
                }
                if(phase==2)
                {
                    foreach(var r in boat.GetComponentsInChildren<Renderer>()){sawHidden|=r.forceRenderingOff;sawVisible|=!r.forceRenderingOff;}
                    if(boat.IsEscapeHeld)return;
                    Check(sawHidden&&sawVisible,"real renderers alternate hidden and visible during the recovery hold");
                    Check(boat.AutomaticRecoveries==1,"recovery interval does not trigger duplicate teleports");
                    foreach(var r in boat.GetComponentsInChildren<Renderer>())Check(!r.forceRenderingOff,"renderer visibility restored after recovery");
                    flow.Stage.Race.Hold();float last=boat.LastRespawnTime;flow.Stage.Race.SendMessage("Update");Check(boat.LastRespawnTime==last,"preparation cannot trigger recovery");
                    File.AppendAllText(Folder+"/review.txt","SUCCESS\n");EditorApplication.update-=Tick;EditorApplication.isPlaying=false;
                }
            }
            catch(Exception e){File.AppendAllText(Folder+"/review.txt","FAIL "+e+"\n");EditorApplication.update-=Tick;Time.timeScale=1;EditorApplication.isPlaying=false;Debug.LogException(e);}
        }
        private static void CheckEarly(KeyboardRowingBoat boat)
        {if(boat.AutomaticRecoveries!=0)throw new InvalidOperationException("Recovered before 9.8 seconds.");}
    }
}
