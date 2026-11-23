// 자동 성능 조절 적용(단계 정하기는 PerfLevelCore). PC(에디터 · Windows)에서만 돈다 — 폰 판은 따로 맞춘 값(30 fps · 느린 웃음 점수)을 쓴다.
// 화면 fps 상한(Application.targetFrameRate, PC는 vSync를 끈 채라 상한이 없으면 그래픽카드가 끝없이 그린다), 웃음 점수 간격(CameraMotionSource),
// 카메라마다 후처리(UniversalAdditionalCameraData)를 바꾼다(그림자는 안 바꿈 — PerfLevelCore 위 설명). 처음 바꿀 때 원래 값을 기억했다가 되돌린다.
// 배터리 여부(OnBattery)도 여기서 알려 준다: 경기 기록(PERF 줄)과 화면 안내(프론트)에 쓴다.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Noddsay.Motion
{
    public static class PerformanceGovernor
    {
        static readonly int[] k_Fps = { 60, 45, 30 };
        static readonly double[] k_SmileScale = { 1, 2, 3 };
        static PerfLevelCore s_Core = new();
        static readonly Dictionary<Camera, bool> s_Original = new(); // 카메라 → 원래 후처리 켜짐

        public static bool Enabled => Application.platform != RuntimePlatform.Android;
        public static int Level => s_Core.Level;
        public static string Reason => s_Core.Reason;
        public static double SmileScale => Enabled ? k_SmileScale[s_Core.Level] : 1;
        public static int TargetFps => k_Fps[s_Core.Level];
        // 노트북이 충전기 없이 도는 중(배터리 모드면 그래픽카드 · CPU 전력이 줄어 인식이 느려진다, 2026-11-23)
        public static bool OnBattery => SystemInfo.batteryStatus == BatteryStatus.Discharging;
        public static string PowerName => SystemInfo.batteryStatus switch
        {
            BatteryStatus.Discharging => "battery",
            BatteryStatus.Charging or BatteryStatus.Full or BatteryStatus.NotCharging => "ac",
            _ => "unknown", // 데스크톱(배터리 없음) 포함
        };

        // 단계가 바뀔 때(이전, 지금, 까닭)
        public static event Action<int, int, string> LevelChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            s_Core = new PerfLevelCore();
            s_Original.Clear();
            LevelChanged = null;
            if (Enabled) Application.targetFrameRate = k_Fps[0];
        }

        // CameraMotionSource가 1초쯤마다 부른다(PerfLevelCore.Report와 같은 값). 단계가 바뀌면 적용하고 LevelChanged를 알린다.
        public static void Report(double nowS, int delivered, int done, int skipped, double latencyMs, double windowS)
        {
            if (!Enabled) return;
            var before = s_Core.Level;
            if (s_Core.Report(nowS, delivered, done, skipped, latencyMs, windowS))
            {
                Application.targetFrameRate = k_Fps[s_Core.Level];
                Debug.Log($"[perf] 자동 성능 조절 {before} → {s_Core.Level}단계(화면 {k_Fps[s_Core.Level]} fps 상한): {s_Core.Reason}");
                LevelChanged?.Invoke(before, s_Core.Level, s_Core.Reason);
            }
            ApplyCameras(); // 새로 열린 맵 장면의 카메라에도 지금 단계를 입힌다
        }

        static void ApplyCameras()
        {
            var level = s_Core.Level;
            if (level < 2 && s_Original.Count == 0) return; // 바꾼 적이 없으면 손대지 않는다(다른 코드가 정한 값 그대로)
            if (level >= 2)
            {
                foreach (var cam in Camera.allCameras)
                {
                    if (!cam.TryGetComponent<UniversalAdditionalCameraData>(out var data)) continue;
                    if (!s_Original.ContainsKey(cam)) s_Original[cam] = data.renderPostProcessing;
                    data.renderPostProcessing = false;
                }
                return;
            }
            // 0 · 1단계로 돌아왔으면 원래 값으로 되돌리고 잊는다(꺼진 카메라 것도)
            foreach (var kv in s_Original)
            {
                var cam = kv.Key;
                if (cam == null || !cam.TryGetComponent<UniversalAdditionalCameraData>(out var data)) continue;
                data.renderPostProcessing = kv.Value;
            }
            s_Original.Clear();
        }
    }
}
