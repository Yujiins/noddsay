using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Noddsay.Motion;
using Noddsay.Nodleihi.UI;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Noddsay.Nodleihi.Editor
{
    /// <summary>Tests production replay/export using synthetic JPGs, never real webcam recordings.</summary>
    [InitializeOnLoad]
    public static class ResultSmileShutterReview
    {
        public const string Folder = "Artifacts/ResultSmileShutter";
        private const string Key = "Noddsay.ResultSmileReview";
        private static NodleihiFlow flow;
        private static CameraMotionSource source;
        private static ResultTeamMediaView[] albums;
        private static HighlightPlayer[] players;
        private static Texture2D[] photos;
        private static double started, due;
        private static int phase, lateNotifications;
        private static Task<string> export;

        static ResultSmileShutterReview()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
                {
                    SessionState.EraseBool(Key);
                    phase = 0; flow = null; export = null; lateNotifications = 0;
                    started = EditorApplication.timeSinceStartup; due = 0;
                    EditorApplication.update += Tick;
                }
                if (state == PlayModeStateChange.ExitingPlayMode) { EditorApplication.update -= Tick; Time.timeScale = 1; }
            };
        }

        [MenuItem("noddsay/Product/Review Result and Smile Shutter")]
        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "/review.txt", "Synthetic AI highlight integration; real four-player smile inference is not tested.\n");
            SessionState.SetBool(Key, true);
            StagePlaytestLauncher.RunScene("Assets/_Project/Scenes/Stage01_River.unity");
        }

        private static void Check(bool condition, string text)
        {
            if (!condition) throw new InvalidOperationException(text);
            File.AppendAllText(Folder + "/review.txt", "PASS " + text + "\n");
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - started > 120) throw new TimeoutException("Result review timed out");
                if (EditorApplication.timeSinceStartup < due) return;
                if (!flow) flow = Object.FindFirstObjectByType<NodleihiFlow>();
                if (!flow || (phase == 0 && !flow.StageReady)) return;
                switch (phase)
                {
                    case 0:
                        if (!flow.RaceRunning) return;
                        Time.timeScale = 0; flow.Race.Abort();
                        source = flow.Stage.CameraSource;
                        Check(source, "registered stage exposes the shared CameraMotionSource");
                        SetHighlights(new[] { CreateHighlight(0), CreateHighlight(1) });
                        photos = new[] { Photo(Color.cyan), Photo(Color.magenta) };
                        // Fixture injection stays in Editor code; runtime uses only public AI APIs.
                        ((List<Texture2D>)Field("photos")).AddRange(photos);
                        ((List<int>)Field("photoTeams")).AddRange(new[] { 0, 1 });
                        flow.Match.winnerTeam = 0;
                        flow.Match.finishTimes[0] = 77.69f; flow.Match.finishTimes[1] = 82.15f;
                        flow.Navigate(NodleihiPage.Result); due = EditorApplication.timeSinceStartup + 1;
                        break;
                    case 1:
                        albums = flow.pages[(int)NodleihiPage.Result].GetComponentsInChildren<ResultTeamMediaView>(true).OrderBy(a => a.teamIndex).ToArray();
                        Check(albums.Length == 2 && albums.Select(a => a.teamIndex).SequenceEqual(new[] { 0, 1 }), "independent albums bound to teams 0 and 1");
                        Check(flow.ResultMediaCount == 4 && albums.All(a => a.Count == 2 && a.SelectedIndex == 0), "each album shows its highlight first and own checkpoint photo second");
                        Check(albums.All(a => a.picture.texture && a.picture.texture.width == 80 && a.picture.texture.height == 90), "both portrait team halves are displayed");
                        Check(ReadCenter(albums[0].picture.texture).r > .7f && ReadCenter(albums[1].picture.texture).b > .7f, "correct mirrored source half for each team");
                        players = source.GetComponentsInChildren<HighlightPlayer>().OrderBy(p => p.Current.Team).ToArray();
                        Check(players.Length == 2 && players.All(p => p.IsPlaying && p.Loop), "both AI highlight players loop");
                        var otherTexture = albums[1].picture.texture;
                        albums[0].next.onClick.Invoke();
                        Check(albums[0].picture.texture == photos[0] && albums[1].picture.texture == otherTexture && players[1].IsPlaying, "one team's next button leaves other playback untouched");
                        export = albums[0].SaveAsync(Path.GetFullPath(Folder + "/export"));
                        break;
                    case 2:
                        if (!export.IsCompleted) return;
                        CheckExport(".png");
                        albums[0].previous.onClick.Invoke();
                        Check(albums[0].picture.texture && players[0].IsPlaying, "previous resumes that team's highlight");
                        export = albums[0].SaveAsync(Path.GetFullPath(Folder + "/export"));
                        Check(!albums[0].save.interactable && albums[1].save.interactable, "export busy state affects only its own team");
                        Capture("ai-team-highlights");
                        break;
                    case 3:
                        if (!export.IsCompleted) return;
                        CheckExport(".mp4");
                        Check(Path.GetDirectoryName(export.Result) == HighlightSaver.FolderPath, "MP4 saved by AI API to the Downloads folder");
                        Check(System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(export.Result), 4, 4) == "ftyp", "saved highlight is an MP4 container");
                        SetHighlights(new Highlight[2]); flow.Match.winnerTeam = 1;
                        flow.Navigate(NodleihiPage.Result);
                        Check(albums.All(a => a.Count == 1 && a.picture.texture == photos[a.teamIndex] && a.save.interactable), "null highlight falls back to each team's photograph");
                        foreach (var album in albums) album.Populate(null, null, null);
                        Check(albums.All(a => a.Count == 0 && !a.save.interactable && a.empty.gameObject.activeSelf), "no camera or photo leaves empty albums and saving disabled");
                        SetHighlights(new[] { CreateHighlight(0), CreateHighlight(1) }); flow.Navigate(NodleihiPage.Result);
                        players = source.GetComponentsInChildren<HighlightPlayer>();
                        albums[1].Saved += _ => lateNotifications++;
                        export = albums[1].SaveAsync(Path.GetFullPath(Folder + "/export"));
                        flow.Navigate(NodleihiPage.Character);
                        Check(flow.ResultMediaCount == 0 && players.All(p => !p || (!p.IsPlaying && !p.Texture)), "result exit stops both players and releases render textures");
                        break;
                    case 4:
                        if (!export.IsCompleted) return;
                        CheckExport(".mp4");
                        Check(lateNotifications == 0, "save completing after result exit cannot update next screen");
                        File.AppendAllText(Folder + "/review.txt", "SUCCESS: per-team AI replay, photo fallback, PNG/MP4 export and lifecycle checked.\n");
                        EditorApplication.update -= Tick; Time.timeScale = 1; EditorApplication.isPlaying = false;
                        break;
                }
                phase++;
            }
            catch (Exception error)
            {
                File.AppendAllText(Folder + "/review.txt", "FAIL " + error + "\n");
                EditorApplication.update -= Tick; Time.timeScale = 1; EditorApplication.isPlaying = false;
                Debug.LogException(error);
            }
        }

        private static object Field(string name) => typeof(NodleihiFlow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(flow);
        private static void SetHighlights(Highlight[] highlights) => typeof(CameraMotionSource).GetProperty(nameof(CameraMotionSource.LastHighlights)).SetValue(source, highlights);
        private static void CheckExport(string extension)
        {
            Check(!export.IsFaulted && !string.IsNullOrEmpty(export.Result) && File.Exists(export.Result) && Path.GetExtension(export.Result) == extension, "actual album save succeeds as " + extension);
            File.AppendAllText(Folder + "/review.txt", "EXPORT " + export.Result + "\n");
        }
        private static Texture2D Photo(Color color)
        {
            var texture = new Texture2D(80, 90, TextureFormat.RGB24, false);
            texture.SetPixels(Enumerable.Repeat(color, 80 * 90).ToArray()); texture.Apply(); return texture;
        }
        private static Color ReadCenter(Texture texture)
        {
            var previous = RenderTexture.active; RenderTexture.active = (RenderTexture)texture;
            var sample = new Texture2D(1, 1, TextureFormat.RGB24, false);
            sample.ReadPixels(new Rect(texture.width / 2, texture.height / 2, 1, 1), 0, 0); sample.Apply();
            var color = sample.GetPixel(0, 0); RenderTexture.active = previous; Object.Destroy(sample); return color;
        }
        private static Highlight CreateHighlight(int team)
        {
            var highlight = new Highlight { Team = team };
            var texture = new Texture2D(160, 90, TextureFormat.RGB24, false);
            double start = 0;
            foreach (int seconds in new[] { 2, 3, 2, 3 })
            {
                var clip = new HighlightClip { Team = team, StartMs = start, EndMs = start + seconds * 1000 - 100 };
                for (int frame = 0; frame < seconds * 10; frame++)
                {
                    var pixels = new Color[160 * 90];
                    for (int y = 0; y < 90; y++) for (int x = 0; x < 160; x++)
                        pixels[y * 160 + x] = x % 80 < frame % 30 ? Color.white : x < 80 ? Color.blue : Color.red;
                    texture.SetPixels(pixels); texture.Apply();
                    clip.Frames.Add(new HighlightFrame(start + frame * 100, texture.EncodeToJPG(85)));
                }
                highlight.Clips.Add(clip); start += 10000;
            }
            Object.Destroy(texture); return highlight;
        }
        private static void Capture(string name) => ScreenCapture.CaptureScreenshot(Path.GetFullPath(Folder + "/" + name + ".png"), 2);
    }
}
