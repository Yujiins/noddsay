using UnityEngine;

namespace Noddsay.Motion
{
    /// <summary>Device name survives scene changes; capture remains owned by CameraMotionSource.</summary>
    public static class CameraDevicePreference
    {
        private const string Key = "Noddsay.CameraDevice";
        // Foldables (docs/design/android-mobile-port.md): the choice is remembered per posture, since each posture faces the players with a different camera.
        private static string PostureKey => !Foldable ? Key : Unfolded ? Key + ".Unfolded" : Key + ".Folded";
        public static string Selected => PlayerPrefs.GetString(PostureKey, "");
        public static void Select(string name) { PlayerPrefs.SetString(PostureKey, name ?? ""); PlayerPrefs.Save(); }

        // Galaxy Z Fold: one front camera beside the cover screen, one beside the inner screen. Plain phones have one.
        public static bool Foldable => Application.platform == RuntimePlatform.Android && FrontCount(WebCamTexture.devices) >= 2;
        // The inner screen is close to square (Fold8 landscape 1.32:1); the cover screen and plain phones are longer (≥ 1.58:1).
        public static bool Unfolded => Mathf.Max(Screen.width, Screen.height) < 1.45f * Mathf.Min(Screen.width, Screen.height);

        public static string Resolve(WebCamDevice[] devices, string authoredDefault = "")
        {
            if (devices == null || devices.Length == 0) return "";
            string preferred = string.IsNullOrEmpty(Selected) ? authoredDefault : Selected;
            foreach (var device in devices) if (device.name == preferred) return device.name;
            // Phones list the back camera first; the players stand in front of the screen.
            // Foldables list the cover camera first; unfolded, it faces away from the players, so take the last front camera.
            if (Application.platform == RuntimePlatform.Android)
            {
                bool last = FrontCount(devices) >= 2 && Unfolded;
                string front = null;
                foreach (var device in devices)
                {
                    if (!device.isFrontFacing) continue;
                    front = device.name;
                    if (!last) break;
                }
                if (front != null) return front;
            }
            return devices[0].name;
        }

        private static int FrontCount(WebCamDevice[] devices)
        {
            int count = 0;
            foreach (var device in devices) if (device.isFrontFacing) count++;
            return count;
        }
    }
}
