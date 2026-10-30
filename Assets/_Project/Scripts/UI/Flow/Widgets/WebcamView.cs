using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.UI.Flow
{
    /// <summary>
    /// 카메라 미리보기 칸. 웹캠 하나를 여러 칸이 같이 써요(같은 장치를 두 번 열 수 없어서).
    /// 카메라가 없거나 꺼져 있으면 안내 문구를 보여줘요.
    /// </summary>
    public sealed class WebcamView : MonoBehaviour
    {
        public RawImage target;
        public GameObject offlineNotice;
        public bool mirror = true;

        private static WebCamTexture shared;
        private static int users;
        private static bool globalOn = true;
        private static readonly List<WebcamView> Active = new List<WebcamView>();
        private bool using_;

        public static bool CameraOn => globalOn;

        public static void SetCameraOn(bool on)
        {
            globalOn = on;
            foreach (var view in Active.ToArray()) view.Refresh();
        }

        private void OnEnable() { Active.Add(this); Refresh(); }
        private void OnDisable() { Active.Remove(this); Release(); }

        public void Refresh()
        {
            if (globalOn && WebCamTexture.devices.Length > 0) Acquire(); else Release();
            bool live = using_ && shared != null;
            target.gameObject.SetActive(live);
            if (live)
            {
                target.texture = shared;
                target.uvRect = mirror ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f);
            }
            if (offlineNotice) offlineNotice.SetActive(!live);
        }

        private void Acquire()
        {
            if (using_) return;
            if (shared == null) shared = new WebCamTexture(WebCamTexture.devices[0].name, 640, 360, 30);
            if (users++ == 0) shared.Play();
            using_ = true;
        }

        private void Release()
        {
            if (!using_) return;
            using_ = false;
            if (--users <= 0 && shared != null) { users = 0; shared.Stop(); }
        }
    }
}
