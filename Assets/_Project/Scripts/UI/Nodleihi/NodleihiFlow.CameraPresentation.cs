using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.Nodleihi
{
    public sealed partial class NodleihiFlow
    {
        public bool CameraDocked { get; private set; }
        public float CameraDockProgress { get; private set; }
        private float cameraDockTime;
        private readonly Texture[] teamCameraFeeds = new Texture[2];
        private readonly bool[] teamCameraMirror = new bool[2];

        /// <summary>Main-thread hook for the camera bridge. Team is 1 or 2, texture is provider-owned.
        /// Each supplied texture contains that team's two players. Pass null to disconnect.</summary>
        public void SetTeamCameraFeed(int team, Texture texture, bool mirrorHorizontally = false)
        {
            if (team < 1 || team > 2) return;
            teamCameraFeeds[team - 1] = texture;
            teamCameraMirror[team - 1] = mirrorHorizontally;
            UpdateLiveCameraViews();
        }

        private void UpdateCameraDock()
        {
            if (!CameraCheckReady)
            {
                cameraDockTime = 0; CameraDocked = false;
                SetCameraDockLayout(0);
                Set(NodleihiPage.Camera, "Header/Heading", "원을 그려 주세요");
                Set(NodleihiPage.Camera, "Instruction/Hint", "두 팔을 크게 돌려주세요\n손·팔꿈치·어깨가 화면 안에 들어오게 해주세요");
                return;
            }
            cameraDockTime = Mathf.Min(1.2f, cameraDockTime + Time.unscaledDeltaTime);
            float t = Mathf.SmoothStep(0, 1, cameraDockTime / 1.2f);
            SetCameraDockLayout(t);
            CameraDocked = cameraDockTime >= 1.2f;
            Set(NodleihiPage.Camera, "Header/Heading", CameraDocked ? "모두 확인 완료!" : "카메라를 경기 위치로 옮겨요");
            if (CameraDocked) Set(NodleihiPage.Camera, "Instruction/Hint", "네 명의 동작 확인이 끝났어요\n게임 시작하기를 눌러 출발해 주세요");
        }

        private void SetCameraDockLayout(float t)
        {
            CameraDockProgress = t;
            var page = pages[(int)NodleihiPage.Camera].transform;
            var overview = page.Find("Overview");
            if (overview) overview.GetComponent<CanvasGroup>().alpha = 1 - t;
            for (int team = 0; team < 2; team++)
            {
                var panel = Find<RectTransform>(NodleihiPage.Camera, "TeamCamera" + team);
                panel.anchoredPosition = Vector2.Lerp(new Vector2(75 + team * 570, -265), new Vector2(team == 0 ? 20 : 995, -550), t);
                panel.localScale = Vector3.Lerp(new Vector3(560f / 480, 290f / 250, 1), new Vector3(265f / 480, 150f / 250, 1), t);
                // The large check view has one frame and four columns; individual frames appear as it docks.
                var outer = panel.GetComponent<Graphic>(); if (outer) outer.enabled = t > .02f;
                foreach (Transform child in panel)
                {
                    if (child.name == "Wood" || child.name == "Wood highlight" || child.name == "Face" || child.name.StartsWith("Wood peg") || child.name == "Rope and grain")
                    {
                        var graphic = child.GetComponent<Graphic>(); if (graphic) graphic.enabled = t > .02f;
                    }
                }
                for (int side = 0; side < 2; side++)
                {
                    int player = team * 2 + side;
                    var badge = Find<RectTransform>(NodleihiPage.Camera, "Ready" + player);
                    badge.anchoredPosition = Vector2.Lerp(new Vector2(90 + player * 280, -560), new Vector2((team == 0 ? 20 : 995) + side * 134, -510), t);
                    badge.localScale = Vector3.Lerp(new Vector3(250f / 235, .72f, 1), new Vector3(130f / 235, .64f, 1), t);
                }
            }
            Find<RectTransform>(NodleihiPage.Camera, "CheckPractice").anchoredPosition = Vector2.Lerp(new Vector2(365, -625), new Vector2(360, -555), t);
            Find<RectTransform>(NodleihiPage.Camera, "StartRace").anchoredPosition = Vector2.Lerp(new Vector2(655, -625), new Vector2(655, -555), t);
            Find<RectTransform>(NodleihiPage.Camera, "Back").anchoredPosition = Vector2.Lerp(new Vector2(25, -654), new Vector2(545, -640), t);
        }

        private void UpdateLiveCameraViews()
        {
            if (Current != NodleihiPage.Camera && Current != NodleihiPage.Race && Current != NodleihiPage.Tutorial) return;
            foreach (var raw in pages[(int)Current].GetComponentsInChildren<RawImage>(true).Where(r => r.name == "Feed"))
                ApplyCameraFeed(raw, Current, true);
        }

        private void ApplyCameraFeed(RawImage raw, NodleihiPage page, bool needed)
        {
            string parent = raw.transform.parent.name;
            int first = page == NodleihiPage.Tutorial ? int.Parse(parent.Substring(parent.Length - 1)) : parent.EndsWith("1") ? 2 : 0;
            int team = first / 2;
            Texture source = teamCameraFeeds[team];
            bool external = source;
            if (!source && webcamEnabled && webcam && webcam.isPlaying && webcam.width > 16) source = webcam;
            bool live = needed && source;
            raw.gameObject.SetActive(live); raw.texture = live ? source : null;
            foreach (var pose in raw.transform.parent.GetComponentsInChildren<UI.NodleihiPoseGraphic>(true))
                pose.gameObject.SetActive(!live);
            if (!live) return;
            // Team textures show the whole pair; a shared four-player webcam is cropped per team.
            int columns = external ? 2 : 4;
            int start = external ? first % 2 : first;
            int count = page == NodleihiPage.Tutorial ? 1 : 2;
            bool mirror = external ? teamCameraMirror[team] : true;
            float width = count / (float)columns, x = start / (float)columns;
            bool flipY = source is WebCamTexture cam && cam.videoVerticallyMirrored;
            raw.uvRect = new Rect(mirror ? 1 - x : x, flipY ? 1 : 0, mirror ? -width : width, flipY ? -1 : 1);
            raw.color = Color.white;
        }
    }
}
