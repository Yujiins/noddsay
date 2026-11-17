// 웹캠마다 '느려서 내린 해상도 단계'를 기억하는 값(UnityEngine 없이 — 저장은 CameraDevicePreference의 PlayerPrefs).
// CameraMotionSource는 1280×720으로 열고 첫 3초가 초당 15장보다 느리면 낮은 해상도로 다시 연다. 다시 여는 동안 WebCamTexture.Play가
// 게임을 약 2.8초 멈춰서(2026-11-17, 이 팀 웹캠은 1280×720에서 초당 10장이라 매번 다시 열었다) 내린 단계를 기억해 다음부터 바로 그 단계로 연다.
// 웹캠을 바꾸거나 USB 포트를 옮겨 빨라졌을 수 있어 RecheckDays가 지나면 한 번 기본 해상도로 다시 재 본다(그때만 한 번 멈춤).
using System;
using System.Globalization;

namespace Noddsay.Motion
{
    public static class CameraResolutionMemory
    {
        public const int RecheckDays = 7;
        static readonly CultureInfo k_Inv = CultureInfo.InvariantCulture;

        // 저장 문자열 "단계|yyyy-MM-dd". 비었거나 깨졌거나 오래됐으면 0(기본 해상도부터).
        public static int Parse(string stored, DateTime today, int maxLevel)
        {
            if (string.IsNullOrEmpty(stored)) return 0;
            var parts = stored.Split('|');
            if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.Integer, k_Inv, out var level)
                || !DateTime.TryParseExact(parts[1], "yyyy-MM-dd", k_Inv, DateTimeStyles.None, out var at)) return 0;
            if ((today.Date - at.Date).TotalDays >= RecheckDays || at.Date > today.Date) return 0;
            return Math.Max(0, Math.Min(level, maxLevel));
        }

        public static string Format(int level, DateTime today) => level.ToString(k_Inv) + "|" + today.ToString("yyyy-MM-dd", k_Inv);
    }
}
