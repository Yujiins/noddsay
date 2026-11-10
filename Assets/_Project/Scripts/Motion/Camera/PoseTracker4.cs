// 카메라 한 장면에서 4명(화면 4자리, 자리마다 한 명)의 몸 관절을 찾는다 — B 방식(Unity 안 MediaPipe)의 핵심.
// 모델 · 계산은 Unity 공식 예제(inference-engine-samples/BlazeDetectionSample/Pose)와 같고, 예제에 없는 것을 MediaPipe처럼 더했다:
//   ① 4자리 칸마다 그림을 잘라 따로 찾기(옆 사람이 안 섞임, people.mjs TILES.seats4와 같은 칸 · 몫)
//   ② 따라가기: 직전 장면 관절의 보조점(33 · 34)으로 다음 장면 관절 상자를 잡고, 사람이 없거나 칸 몫 밖이면 다음 장면에 사람 찾기를 다시
//   ③ 떨림 줄이기: MediaPipe pose_landmark_filtering.pbtxt와 같은 필터
// 같은 계산의 파이썬 판(onnxruntime)과 녹화 630장면으로 비교해 같은 결과를 확인했다(2026-11-03, 관절 위치 차이 어깨너비 0.01~0.02, 3D 손목 8 mm).
// 결과를 기다려 받는다(장면마다 GPU → CPU, RTX 4070 노트북 4자리 약 18 ms).
using System;
using Unity.InferenceEngine;
using Unity.Mathematics;
using UnityEngine;

namespace Noddsay.Motion
{
    // 결과 자료(PoseLandmark · Joint3 · SeatPose)는 PoseTypes.cs. Seats[i] = 원본 영상 왼쪽부터 i번째 칸(화면 거울로는 4 - i번 자리).
    public sealed class PoseTracker4 : IDisposable
    {
        const int k_NumAnchors = 2254, k_DetectorSize = 224, k_LandmarkerSize = 256, k_Points = 39;
        const float k_ScoreThreshold = 0.3f, k_PresenceThreshold = 0.3f; // 녹화 도구 · 4명 시험과 같은 기준
        // 칸 몫 여유(2026-11-04 실제 웹캠): 칸 경계 가까이 선 사람이 노를 저으며 몸이 경계를 넘나들 때마다 놓쳐서(1분에 14~15번, 젓는 시간의 15~25%)
        // 이미 따라가던 사람은 어깨 가운데가 몫을 이만큼 넘어도 계속 따라간다. 새로 찾을 때는 몫 안만(칸 그림은 몫보다 0.065 넓어 여유 안쪽이 다 보인다).
        const float k_KeepMargin = 0.05f;
        // 같은 사람: 이웃 두 칸이 잡은 사람의 어깨 가운데가 가로 · 세로 모두 이만큼 안이면 한 사람으로 보고, 어깨 가운데가 몫 밖인 칸 쪽을 놓는다.
        const float k_SameMan = 0.04f;
        // 사람을 새로 찾을 때 '가장 가까운 사람'으로 고를 수 있는 크기 상한(원본 영상 높이 비율, DetectionPicker)
        const float k_MaxNearSize = 1.2f;

        // 화면 4자리(원본 영상 왼쪽부터): x0, x1, 몫 [이상, 미만)
        static readonly float[][] k_Tiles =
        {
            new[] { 0f, 0.315f, -1e9f, 0.25f }, new[] { 0.185f, 0.565f, 0.25f, 0.5f },
            new[] { 0.435f, 0.815f, 0.5f, 0.75f }, new[] { 0.685f, 1f, 0.75f, 1e9f },
        };

        sealed class SeatState
        {
            public float2? kp1, kp2; // 다음 장면 관절 상자를 잡을 두 점(칸 그림 픽셀, 아래가 0)
            public LowPassArray visibility;
            public OneEuroArray landmarks, world, aux;
            public RenderTexture image;

            public void Lose()
            {
                kp1 = kp2 = null;
                visibility = null; // 놓치면 필터도 처음부터(MediaPipe와 같음)
            }
        }

        readonly float[,] m_Anchors;
        readonly Worker m_Detector, m_Landmarker;
        readonly Tensor<float> m_DetectorInput, m_LandmarkerInput;
        readonly SeatState[] m_State = new SeatState[4];
        readonly bool m_Smooth;

        public SeatPose[] Seats { get; } = { new(), new(), new(), new() };
        public int DetectorCalls { get; private set; }
        /// <summary>사람을 새로 찾을 때 후보 중 칸 몫 안의 가장 크게 보이는(가까운) 사람을 고른다. false면 예전처럼 점수가 가장 높은 사람(비교 시험용).</summary>
        public bool PreferNearest = true;
        /// <summary>사람 찾기를 돌릴 때마다(칸, 결과): 후보 수 · 고른 사람 · 예전 방식이 골랐을 사람. 진단 로그 DET 줄용.</summary>
        public event Action<int, DetectionPicker.Result> Detected;

        public PoseTracker4(ModelAsset detector, ModelAsset landmarker, TextAsset anchorsCsv, bool smooth = true)
        {
            m_Smooth = smooth;
            m_Anchors = BlazeUtils.LoadAnchors(anchorsCsv.text, k_NumAnchors);
            // 사람 찾기 모델은 그대로 돌리고(뒤에 연산을 붙이지 않음) 모든 후보(상자 (1, 2254, 12) · 점수 (1, 2254, 1))를 받아 CPU에서 고른다(DetectionPicker).
            // 예제는 모델 뒤에 '가장 확실한 한 명' 고르기를 붙였지만, 뒷사람을 잡지 않게 후보 중 가장 가까운 사람을 고르려고 바꿨다.
            // (모델 뒤에 Clamp · Sigmoid를 붙인 그래프는 에디터에서 GPU 연산 중 Unity가 꺼졌다 — 2026-11-10, 그래서 그래프는 건드리지 않는다)
            m_Detector = new Worker(ModelLoader.Load(detector), BackendType.GPUCompute);
            m_Landmarker = new Worker(ModelLoader.Load(landmarker), BackendType.GPUCompute);
            m_DetectorInput = new Tensor<float>(new TensorShape(1, k_DetectorSize, k_DetectorSize, 3));
            m_LandmarkerInput = new Tensor<float>(new TensorShape(1, k_LandmarkerSize, k_LandmarkerSize, 3));
            for (var i = 0; i < 4; i++) m_State[i] = new SeatState();
        }

        // 그 칸에서 따라가던 사람을 놓고 다음 장면에 다시 찾는다(뒷사람을 잡고 있는 동안 플레이어가 들어오면 찾을 수 있게).
        public void Forget(int tile) { m_State[tile].Lose(); LostReason[tile] = "forget"; }

        // 마지막으로 놓친 까닭(기록용): presence(사람 확률 낮음) · share(어깨 가운데가 칸 몫 + 여유 밖) · detect(새로 찾았는데 없음) · same(옆 칸과 같은 사람) · forget
        public readonly string[] LostReason = new string[4];
        // 마지막 장면의 어깨 가운데(원본 영상 비율, 사람이 없으면 마지막 값)
        public readonly float[] CenterX = new float[4], CenterY = new float[4];

        // 한 장면 처리. frame = 카메라 원본(거울 아님), timeMs = 그 장면을 받은 시각(필터가 씀), flipY = 웹캠 그림이 위아래로 뒤집혀 오면 true.
        public void Process(Texture frame, double timeMs, bool flipY = false)
        {
            for (var i = 0; i < 4; i++)
                Seats[i].present = Track(i, frame, timeMs / 1000.0, flipY);
            // 이웃 칸이 같은 사람을 잡았으면(여유 때문에 생길 수 있음) 그 사람이 몫 밖인 칸 쪽을 놓는다
            for (var i = 0; i < 3; i++)
            {
                if (!Seats[i].present || !Seats[i + 1].present) continue;
                if (Mathf.Abs(CenterX[i] - CenterX[i + 1]) > k_SameMan || Mathf.Abs(CenterY[i] - CenterY[i + 1]) > k_SameMan) continue;
                var drop = InShare(i, CenterX[i]) ? i + 1 : i;
                m_State[drop].Lose();
                Seats[drop].present = false;
                LostReason[drop] = "same";
            }
        }

        static bool InShare(int i, float cx) => cx >= k_Tiles[i][2] && cx < k_Tiles[i][3];

        bool Track(int i, Texture frame, double timeSec, bool flipY)
        {
            var fresh = false;
            var st = m_State[i];
            float W = frame.width, H = frame.height;
            var tile = k_Tiles[i];
            var x0 = Mathf.RoundToInt(tile[0] * W);
            var tw = Mathf.RoundToInt(tile[1] * W) - x0;
            if (st.image == null || st.image.width != tw || st.image.height != (int)H)
            {
                if (st.image != null) st.image.Release();
                st.image = new RenderTexture(tw, (int)H, 0);
            }
            Graphics.Blit(frame, st.image, new Vector2(tw / W, flipY ? -1f : 1f), new Vector2(x0 / W, flipY ? 1f : 0f));
            var img = st.image;

            if (st.kp1 == null)
            {
                DetectorCalls++;
                if (!Detect(i, img, W, x0, out var a, out var b))
                {
                    if (LostReason[i] == null) LostReason[i] = "detect";
                    return false;
                }
                fresh = true;
                st.kp1 = a;
                st.kp2 = b;
            }

            Landmarks(img, st.kp1.Value, st.kp2.Value, out var pts, out var vis, out var world, out var presence);
            if (presence < k_PresenceThreshold)
            {
                st.Lose();
                LostReason[i] = "presence";
                return false;
            }
            var cx = (x0 + 0.5f * (pts[2 * 11] + pts[2 * 12])) / W;
            var margin = fresh ? 0f : k_KeepMargin; // 새로 찾은 사람은 몫 안만, 따라가던 사람은 여유까지
            if (cx < tile[2] - margin || cx >= tile[3] + margin)
            {
                st.Lose(); // 칸 몫 밖(옆 사람을 잡음) → 다음 장면에 다시 찾기
                LostReason[i] = "share";
                CenterX[i] = cx;
                return false;
            }
            CenterX[i] = cx;
            CenterY[i] = 1f - 0.5f * (pts[2 * 11 + 1] + pts[2 * 12 + 1]) / H;
            LostReason[i] = null;

            if (m_Smooth)
            {
                if (st.visibility == null)
                {
                    st.visibility = new LowPassArray();
                    st.landmarks = new OneEuroArray(0.05, 80, 1);
                    st.world = new OneEuroArray(0.1, 40, 1);
                    st.aux = new OneEuroArray(0.01, 10, 1);
                }
                // 값 크기 = 1 ÷ 보조점으로 잡은 상자 크기(MediaPipe OBJECT_SCALE_ROI)
                var scale = 1f / Mathf.Max(1e-6f, 2f * math.distance(new float2(pts[66], pts[67]), new float2(pts[68], pts[69])));
                var aux = st.aux.Apply(timeSec, new[] { pts[66], pts[67], pts[68], pts[69] }, scale);
                vis = st.visibility.Apply(vis, 0.1f);
                var body = new float[66];
                Array.Copy(pts, body, 66);
                body = st.landmarks.Apply(timeSec, body, scale);
                Array.Copy(body, pts, 66);
                Array.Copy(aux, 0, pts, 66, 4);
                world = st.world.Apply(timeSec, world);
            }
            st.kp1 = new float2(pts[66], pts[67]); // 다음 장면은 보조점으로 따라가기
            st.kp2 = new float2(pts[68], pts[69]);

            var seat = Seats[i];
            for (var k = 0; k < 33; k++)
            {
                seat.landmarks[k] = new PoseLandmark { x = (x0 + pts[2 * k]) / W, y = 1f - pts[2 * k + 1] / H, visibility = vis[k] };
                seat.world[k] = new Joint3(world[3 * k], world[3 * k + 1], world[3 * k + 2]);
            }
            return true;
        }

        // 칸 그림을 정사각형으로 맞춰(남는 곳은 0) 사람 찾기 — 예제와 같은 계산. kp1 = 엉덩이 가운데, kp2 = 몸 크기 · 기울기 점.
        // 칸 그림에서 사람 찾기: 후보 중 칸 몫 안에서 가장 크게 보이는 사람(PreferNearest), 몫 안 후보가 없으면 점수가 가장 높은 사람.
        // tile = 칸 번호, W = 원본 영상 너비, x0 = 칸 그림 왼쪽(원본 픽셀)
        bool Detect(int tile, Texture img, float W, int x0, out float2 kp1, out float2 kp2)
        {
            kp1 = kp2 = default;
            var size = Mathf.Max(img.width, img.height);
            var scale = size / (float)k_DetectorSize;
            var M = BlazeUtils.mul(BlazeUtils.TranslationMatrix(0.5f * (new float2(img.width, img.height) + new float2(-size, size))), BlazeUtils.ScaleMatrix(new float2(scale, -scale)));
            BlazeUtils.SampleImageAffine(img, m_DetectorInput, M);
            m_Detector.Schedule(m_DetectorInput);
            using var boxT = (m_Detector.PeekOutput(0) as Tensor<float>).ReadbackAndClone();
            using var scoreT = (m_Detector.PeekOutput(1) as Tensor<float>).ReadbackAndClone();
            var stride = boxT.shape[2];
            var share = k_Tiles[tile];
            bool InShare(float x, float y)
            {
                var p = BlazeUtils.mul(M, new float2(x, y));
                var cx = (x0 + p.x) / W;
                return cx >= share[2] && cx < share[3];
            }
            var boxes = boxT.DownloadToArray();
            var scores = scoreT.DownloadToArray();
            for (var k = 0; k < scores.Length; k++) scores[k] = 1f / (1f + Mathf.Exp(-Mathf.Clamp(scores[k], -100f, 100f))); // 예제 ScoreFiltering과 같은 점수(0~1)
            var h = Mathf.Max(1, img.height);
            // 가까운 사람이라도 크기가 화면 높이의 1.2배를 넘으면 헛잡힘으로 본다(플레이어는 0.3~0.5, 카메라 바로 앞도 1 안쪽)
            var r = DetectionPicker.Pick(scores, boxes, stride, m_Anchors, k_DetectorSize, InShare, PreferNearest, k_MaxNearSize * h / scale);
            // 크기를 원본 영상 높이 비율로 바꿔 알린다(검출기 그림 1픽셀 = 칸 그림 scale 픽셀)
            r.Size *= scale / h;
            r.TopSize *= scale / h;
            Detected?.Invoke(tile, r);
            if (r.Anchor < 0 || r.Score < k_ScoreThreshold)
                return false;
            var o = r.Anchor;
            var anchor = k_DetectorSize * new float2(m_Anchors[o, 0], m_Anchors[o, 1]);
            kp1 = BlazeUtils.mul(M, anchor + new float2(boxes[o * stride + 4], boxes[o * stride + 5]));
            kp2 = BlazeUtils.mul(M, anchor + new float2(boxes[o * stride + 6], boxes[o * stride + 7]));
            return true;
        }

        // 관절: 가운데 kp1, 반지름 1.25 × |kp2 − kp1|, 몸이 똑바로 서게 돌린 256 그림 → 39점(칸 그림 픽셀) · 보임 · 3D 관절(돌린 만큼 되돌림) · 사람 있음.
        void Landmarks(Texture img, float2 kp1, float2 kp2, out float[] pts, out float[] vis, out float[] world, out float presence)
        {
            var delta = kp2 - kp1;
            var radius = 1.25f * math.length(delta);
            var theta = math.atan2(delta.y, delta.x);
            var origin = new float2(0.5f * k_LandmarkerSize, 0.5f * k_LandmarkerSize);
            var s = radius / (0.5f * k_LandmarkerSize);
            var M2 = BlazeUtils.mul(BlazeUtils.mul(BlazeUtils.mul(BlazeUtils.TranslationMatrix(kp1), BlazeUtils.ScaleMatrix(new float2(s, -s))), BlazeUtils.RotationMatrix(0.5f * Mathf.PI - theta)), BlazeUtils.TranslationMatrix(-origin));
            BlazeUtils.SampleImageAffine(img, m_LandmarkerInput, M2);
            m_Landmarker.Schedule(m_LandmarkerInput);
            using var raw = (m_Landmarker.PeekOutput("Identity") as Tensor<float>).ReadbackAndClone();     // (1, 195) = 39 × (x, y, z, 보임, 있음)
            using var pres = (m_Landmarker.PeekOutput("Identity_1") as Tensor<float>).ReadbackAndClone();  // (1, 1)
            using var wraw = (m_Landmarker.PeekOutput("Identity_4") as Tensor<float>).ReadbackAndClone();  // (1, 117) = 39 × 3D

            pts = new float[2 * k_Points];
            vis = new float[k_Points];
            world = new float[3 * k_Points];
            var phi = 0.5f * Mathf.PI - theta;
            float c = Mathf.Cos(phi), n = Mathf.Sin(phi);
            for (var k = 0; k < k_Points; k++)
            {
                var p = BlazeUtils.mul(M2, new float2(raw[5 * k], raw[5 * k + 1]));
                pts[2 * k] = p.x;
                pts[2 * k + 1] = p.y;
                vis[k] = Sigmoid(raw[5 * k + 3]);
                float wx = wraw[3 * k], wy = wraw[3 * k + 1];
                world[3 * k] = c * wx - n * wy; // MediaPipe처럼 관절 상자를 돌린 만큼 3D 관절을 되돌린다
                world[3 * k + 1] = n * wx + c * wy;
                world[3 * k + 2] = wraw[3 * k + 2];
            }
            presence = Sigmoid(pres[0]);
        }

        static float Sigmoid(float v) => 1f / (1f + Mathf.Exp(-Mathf.Clamp(v, -100f, 100f)));

        public void Dispose()
        {
            m_Detector?.Dispose();
            m_Landmarker?.Dispose();
            m_DetectorInput?.Dispose();
            m_LandmarkerInput?.Dispose();
            foreach (var st in m_State)
                if (st?.image != null) st.image.Release();
        }
    }
}
