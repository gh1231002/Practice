using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SettingsController : MonoBehaviour
{
    [Header("설정 화면 패널 UI")]
    [SerializeField] GameObject settingsPanel;

    [Header("오디오 볼륨 슬라이더")]
    [SerializeField] Slider masterSlider;
    [SerializeField] Slider bgmSlider;
    [SerializeField] Slider sfxSlider;

    [Header("볼륨 값 텍스트")]
    [SerializeField] TextMeshProUGUI masterValueText;
    [SerializeField] TextMeshProUGUI bgmValueText;
    [SerializeField] TextMeshProUGUI sfxValueText;

    [Header("BGM 최대 음량 설정")]
    [SerializeField, Range(-12f, 0f)]
    [Tooltip("BGM 슬라이더가 100%일 때 적용할 최대 음량(dB)")]
    float bgmMaxVolumeDb = -3f;

    const string MasterVolumeKey = "Audio.MasterVolume";
    const string BGMVolumeKey = "Audio.BGMVolume";
    const string SFXVolumeKey = "Audio.SFXVolume";

    bool isInitializing = false;

    public bool IsOpen => settingsPanel != null && settingsPanel.activeInHierarchy;

    public GameObject panel => settingsPanel;

    void Start()
    {
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }

        InitializeAudioSettings();
    }

    void InitializeAudioSettings()
    {
        if (SoundManager.Instance == null)
        {
            Debug.LogWarning("SoundManager 인스턴스를 찾을 수 없습니다. 오디오 설정을 초기화할 수 없습니다.", this);
            return;
        }

        isInitializing = true;

        try
        {
            if (masterSlider != null && masterValueText != null)
            {
                float masterVol = LoadVolume(MasterVolumeKey, 1.0f);
                masterSlider.value = masterVol;
                UpdateValueText(masterSlider, masterValueText);
                SoundManager.Instance.SetMasterVolume(masterVol);
                masterSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
            }
            else
            {
                Debug.LogWarning("Master Volume Slider 또는 ValueText가 Inspector에 연결되지 않았습니다.", this);
            }

            if (bgmSlider != null && bgmValueText != null)
            {
                float bgmVol = LoadVolume(BGMVolumeKey, 1.0f);
                bgmSlider.value = bgmVol;
                UpdateValueText(bgmSlider, bgmValueText);
                ApplyBGMVolume(bgmVol);
                bgmSlider.onValueChanged.AddListener(OnBGMVolumeChanged);
            }
            else
            {
                Debug.LogWarning("BGM Volume Slider 또는 ValueText가 Inspector에 연결되지 않았습니다.", this);
            }

            if (sfxSlider != null && sfxValueText != null)
            {
                float sfxVol = LoadVolume(SFXVolumeKey, 1.0f);
                sfxSlider.value = sfxVol;
                UpdateValueText(sfxSlider, sfxValueText);
                SoundManager.Instance.SetSFXVolume(sfxVol);
                sfxSlider.onValueChanged.AddListener(OnSFXVolumeChanged);
            }
            else
            {
                Debug.LogWarning("SFX Volume Slider 또는 ValueText가 Inspector에 연결되지 않았습니다.", this);
            }

        }
        finally
        {
            isInitializing = false;
        }
    }

    float LoadVolume(string key, float defaultValue)
    {
        if (!PlayerPrefs.HasKey(key))
        {
            return defaultValue;
        }

        float value = PlayerPrefs.GetFloat(key);
        return Mathf.Clamp01(value);
    }

    void ApplyBGMVolume(float sliderValue)
    {
        if(SoundManager.Instance == null) return;

        // dB 값을 0~1 범위의 선형 음량값으로 변환
        float maxVolume = Mathf.Pow(10f, bgmMaxVolumeDb / 20f);
        // 슬라이더 값에 최대 음량 제한 적용
        float finalVolume = Mathf.Clamp01(sliderValue) * maxVolume;
        SoundManager.Instance.SetBGMVolume(finalVolume);
    }

    void SaveVolume(string key, float value)
    {
        PlayerPrefs.SetFloat(key, value);
    }

    void UpdateValueText(Slider slider, TextMeshProUGUI text)
    {
        if (text == null) return;
        int percent = Mathf.RoundToInt(slider.value * 100f);
        text.text = $"{percent}%";
    }

    void OnMasterVolumeChanged(float value)
    {
        if (isInitializing) return;
        if (SoundManager.Instance == null) return;

        UpdateValueText(masterSlider, masterValueText);
        SoundManager.Instance.SetMasterVolume(value);
        SaveVolume(MasterVolumeKey, value);
    }

    void OnBGMVolumeChanged(float value)
    {
        if (isInitializing) return;
        if (SoundManager.Instance == null) return;

        UpdateValueText(bgmSlider, bgmValueText);
        ApplyBGMVolume(value);
        SaveVolume(BGMVolumeKey, value);
    }

    void OnSFXVolumeChanged(float value)
    {
        if (isInitializing) return;
        if (SoundManager.Instance == null) return;

        UpdateValueText(sfxSlider, sfxValueText);
        SoundManager.Instance.SetSFXVolume(value);
        SaveVolume(SFXVolumeKey, value);
    }

    /// <summary>
    /// 오디오 설정값을 디스크에 저장합니다.
    /// </summary>
    public void SaveAudioSettings()
    {
        PlayerPrefs.Save();
    }

    public void OffSettingsPanel()
    {
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }

        SaveAudioSettings();

        if (UiManager.Instance != null)
        {
            UiManager.Instance.ClosePanel(gameObject);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    public void OpenSettingsPanel()
    {
        if (settingsPanel == null) return;

        if (UiManager.Instance != null)
        {
            UiManager.Instance.OpenPanel(gameObject);
        }
        else
        {
            gameObject.SetActive(true);
        }

        settingsPanel.SetActive(true);
    }

    void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            PlayerPrefs.Save();
        }
    }

    void OnApplicationQuit()
    {
        PlayerPrefs.Save();
    }
}
