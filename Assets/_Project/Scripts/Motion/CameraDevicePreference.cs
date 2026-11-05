using UnityEngine;

namespace Noddsay.Motion
{
    /// <summary>Device name survives scene changes; capture remains owned by CameraMotionSource.</summary>
    public static class CameraDevicePreference
    {
        private const string Key = "Noddsay.CameraDevice";
        public static string Selected => PlayerPrefs.GetString(Key, "");
        public static void Select(string name) { PlayerPrefs.SetString(Key, name ?? ""); PlayerPrefs.Save(); }
        public static string Resolve(WebCamDevice[] devices, string authoredDefault = "")
        {
            if (devices == null || devices.Length == 0) return "";
            string preferred = string.IsNullOrEmpty(Selected) ? authoredDefault : Selected;
            foreach (var device in devices) if (device.name == preferred) return device.name;
            return devices[0].name;
        }
    }
}
