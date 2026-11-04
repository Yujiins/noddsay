using System;
using Noddsay.Motion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Noddsay.Nodleihi.UI
{
    /// <summary>Shared menu and race settings. Device enumeration never starts a second capture.</summary>
    public sealed class FrontendSettingsView : MonoBehaviour
    {
        public Button launcher, close, soundOn, soundOff, previousCamera, nextCamera, quit;
        public GameObject modal;
        public TMP_Text cameraName, cameraHint;
        public Color selectedColor = new Color(1, .83f, .25f), unselectedColor = new Color(1, .96f, .86f);
        private WebCamDevice[] devices = Array.Empty<WebCamDevice>();
        private int selected;
        private bool available;
        private const string SoundKey = "Noddsay.SoundEnabled";
        private void Awake()
        {
            AudioListener.volume = PlayerPrefs.GetInt(SoundKey, 1) != 0 ? 1 : 0;
            launcher.onClick.AddListener(Open);
            close.onClick.AddListener(Close);
            soundOn.onClick.AddListener(EnableSound);
            soundOff.onClick.AddListener(DisableSound);
            previousCamera.onClick.AddListener(PreviousCamera);
            nextCamera.onClick.AddListener(NextCamera);
            quit.onClick.AddListener(Quit);
        }
        public void SetPage(NodleihiPage page)
        {
            available = page == NodleihiPage.Title || page == NodleihiPage.Character || page == NodleihiPage.Map || page == NodleihiPage.Race;
            launcher.gameObject.SetActive(available); Close();
        }
        public void Toggle() { if (modal.activeSelf) Close(); else Open(); }
        public void Open()
        {
            if (!available) return;
            devices = WebCamTexture.devices;
            string name = CameraDevicePreference.Resolve(devices);
            selected = Array.FindIndex(devices, device => device.name == name);
            RefreshCamera(); RefreshSound();
            modal.SetActive(true); modal.transform.SetAsLastSibling();
            close.Select();
        }
        public void Close() { if (modal) modal.SetActive(false); }
        private void EnableSound() => SetSound(true);
        private void DisableSound() => SetSound(false);
        private void SetSound(bool enabled)
        {
            AudioListener.volume = enabled ? 1 : 0;
            PlayerPrefs.SetInt(SoundKey, enabled ? 1 : 0); PlayerPrefs.Save(); RefreshSound();
        }
        private void RefreshSound()
        {
            bool enabled = AudioListener.volume > 0;
            soundOn.interactable = !enabled; soundOff.interactable = enabled;
            TintSound(soundOn, enabled); TintSound(soundOff, !enabled);
        }
        private void TintSound(Button button, bool selectedState)
        {
            var panel = button.targetGraphic as Noddsay.StartScreen.RoundedPanel;
            if (!panel) return;
            panel.color = selectedState ? selectedColor : unselectedColor;
            panel.bottomColor = panel.color * new Color(.96f, .91f, .82f, 1);
            panel.SetVerticesDirty();
        }
        private void PreviousCamera() => MoveCamera(-1);
        private void NextCamera() => MoveCamera(1);
        private void MoveCamera(int direction)
        {
            if (devices.Length == 0) return;
            selected = (selected + direction + devices.Length) % devices.Length;
            CameraDevicePreference.Select(devices[selected].name); RefreshCamera();
        }
        private void RefreshCamera()
        {
            bool connected = selected >= 0 && selected < devices.Length;
            cameraName.text = connected ? devices[selected].name : "연결된 카메라가 없어요";
            cameraHint.text = connected ? "웹캠 · 노트북 내장카메라 중 사용할 장치를 선택하세요" : "카메라를 연결한 뒤 설정을 다시 열어주세요";
            previousCamera.interactable = nextCamera.interactable = devices.Length > 1;
        }
        private void Quit()
        {
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            Application.Quit();
            #endif
        }
    }
}
