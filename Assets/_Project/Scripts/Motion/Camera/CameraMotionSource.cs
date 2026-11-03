// 실제 카메라 모듈(IMotionSource + 선택 영상 IMotionPreviewSource). 씬의 VisionInputRouter.MotionSourceComponent에 이 컴포넌트를 넣으면
// FakeMotionSource 대신 웹캠 인식으로 게임이 움직인다(팀 docs/development/motion-input-handoff.md).
//   웹캠(WebCamTexture, 이 컴포넌트가 하나만 연다) → 장면마다 PoseTracker4(4자리 사람 · 관절, GPU) → CameraMotionCore(판정 · 이벤트).
// 이벤트는 Update(메인 스레드)에서, 그 장면을 받은 시각(capturedAtMs = Time.realtimeSinceStartupAsDouble × 1000)으로 낸다.
// 모델 · 자료: pose_detection.onnx · pose_landmarks_detector_full.onnx(MediaPipe BlazePose, Apache-2.0), anchors.csv, rowing-model.json(노 젓기 숲).
using System;
using System.Diagnostics;
using Unity.InferenceEngine;
using UnityEngine;

namespace Noddsay.Motion
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-100)]
    public sealed class CameraMotionSource : MonoBehaviour, IMotionSource, IMotionPreviewSource
    {
        [SerializeField] ModelAsset poseDetector;
        [SerializeField] ModelAsset poseLandmarker;
        [SerializeField] TextAsset anchorsCsv;
        [SerializeField, Tooltip("실험실 train-model.mjs가 만든 노 젓기 모델(rowing-model.json)")] TextAsset rowingModel;
        [SerializeField, Tooltip("비우면 첫 번째 웹캠")] string webcamName = "";
        [SerializeField] int requestWidth = 1280, requestHeight = 720, requestFps = 30;

        CameraMotionCore m_Core;
        PoseTracker4 m_Tracker;
        WebCamTexture m_Cam;
        string m_Error;

        CameraMotionCore Core => m_Core ??= new CameraMotionCore(RowingModel.FromJson(rowingModel.text), Now);
        static double Now() => Time.realtimeSinceStartupAsDouble * 1000;

        public string Error => m_Error;
        public WebCamTexture Webcam => m_Cam;
        public MotionBrain Brain => Core.Brain;
        public SeatPose[] Seats => m_Tracker?.Seats;

        // ---- IMotionSource: 이벤트는 CameraMotionCore가 낸다 ----
        public event Action<StrokeEvent> StrokeDetected { add => Core.StrokeDetected += value; remove => Core.StrokeDetected -= value; }
        public event Action<RowStateEvent> RowStateChanged { add => Core.RowStateChanged += value; remove => Core.RowStateChanged -= value; }
        public event Action<GestureEvent> GestureDetected { add => Core.GestureDetected += value; remove => Core.GestureDetected -= value; }
        public event Action<TrackingEvent> TrackingChanged { add => Core.TrackingChanged += value; remove => Core.TrackingChanged -= value; }
        public MotionStatus Status => Core.Status;
        public TrackingState GetTracking(int playerSlot) => Core.GetTracking(playerSlot);
        public void Request(MotionRequest request) => Core.Request(request);
        public void Cancel(int requestId) => Core.Cancel(requestId);
        public void SetRound(RoundState state) => Core.SetRound(state);

        // ---- IMotionPreviewSource: 인식에 쓰는 같은 웹캠 그림(원본, 거울 아님) ----
        public Texture PreviewTexture => m_Cam != null && m_Cam.isPlaying && m_Cam.width > 16 ? m_Cam : null;
        public bool PreviewMirrored => false;

        // 자리 영역: 잡힌 사람 관절(보임 0.3 이상)을 감싼 상자, 거울 화면 · 왼쪽 위 원점 · 0~1
        public bool TryGetPlayerRegion(int playerSlot, out Rect region)
        {
            region = default;
            if (playerSlot < 1 || playerSlot > 4 || m_Core == null) return false;
            var lm = m_Core.Brain.Landmarks(playerSlot);
            if (lm == null) return false;
            double x0 = 1, y0 = 1, x1 = 0, y1 = 0;
            foreach (var p in lm)
            {
                if (p.visibility < 0.3) continue;
                x0 = Math.Min(x0, 1 - p.x); x1 = Math.Max(x1, 1 - p.x);
                y0 = Math.Min(y0, p.y); y1 = Math.Max(y1, p.y);
            }
            if (x1 <= x0 || y1 <= y0) return false;
            const double pad = 0.03;
            region = Rect.MinMaxRect((float)Math.Max(0, x0 - pad), (float)Math.Max(0, y0 - pad), (float)Math.Min(1, x1 + pad), (float)Math.Min(1, y1 + pad));
            return true;
        }

        void OnEnable()
        {
            m_Error = null;
            try
            {
                if (poseDetector == null || poseLandmarker == null || anchorsCsv == null || rowingModel == null)
                    throw new InvalidOperationException("모델 · anchors.csv · rowing-model.json 참조가 비었어요");
                _ = Core;
                m_Tracker = new PoseTracker4(poseDetector, poseLandmarker, anchorsCsv);
                OpenCamera();
            }
            catch (Exception e)
            {
                m_Error = e.Message;
                UnityEngine.Debug.LogError("CameraMotionSource: " + e.Message);
            }
        }

        void OpenCamera()
        {
            var devices = WebCamTexture.devices;
            if (devices.Length == 0) throw new InvalidOperationException("웹캠을 찾지 못했어요");
            var name = devices[0].name;
            if (!string.IsNullOrEmpty(webcamName))
                foreach (var d in devices) if (d.name == webcamName) name = d.name;
            m_Cam = new WebCamTexture(name, requestWidth, requestHeight, requestFps);
            m_Cam.Play();
        }

        void Update()
        {
            if (m_Tracker == null || m_Cam == null) return;
            if (!m_Cam.isPlaying || !m_Cam.didUpdateThisFrame || m_Cam.width < 100) return;
            var t = Now(); // 이 장면을 받은 시각
            var sw = Stopwatch.StartNew();
            m_Tracker.Process(m_Cam, t, m_Cam.videoVerticallyMirrored);
            sw.Stop();
            Core.Process(t, m_Tracker.Seats, m_Cam.height / (double)m_Cam.width, (float)sw.Elapsed.TotalMilliseconds);
        }

        void OnDisable()
        {
            // 캡처 · 인식 자원을 정리하고, 모든 자리를 놓친 것으로 알린다(유지 입력 해제)
            if (m_Core != null)
            {
                m_Core.SetRound(RoundState.End);
                m_Core.LoseAll(Now());
            }
            if (m_Cam != null)
            {
                m_Cam.Stop();
                Destroy(m_Cam);
                m_Cam = null;
            }
            m_Tracker?.Dispose();
            m_Tracker = null;
        }
    }
}
