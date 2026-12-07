using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// 게임 전체의 사운드 시스템을 관리하는 싱글톤 매니저
/// </summary>
[DisallowMultipleComponent]
public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance {get; private set;}

    [Header("Audio Mixer")]
    [SerializeField] AudioMixer audioMixer;
    [SerializeField] AudioMixerGroup bgmMixerGroup;
    [SerializeField] AudioMixerGroup sfxMixerGroup;

    [Header("Audio Sources")]
    [SerializeField] AudioSource bgmSource;
    [SerializeField] AudioSource sfxSource;

    [Header("3D SFX Settings")]
    [SerializeField, Min(0.1f)] float spatialMinDistance = 1f;
    [SerializeField, Min(0.1f)] private float spatialMaxDistance = 20f;

    // 3D 효과음 재생에 사용하는 AudioSource 풀
    private readonly List<AudioSource> spatialSfxPool = new List<AudioSource>();
    Coroutine bgmCoroutine;

    void Awake()
    {
        // 루트 오브젝트인지 확인
        if(transform.parent != null)
        {
            Debug.LogError("SoundManager는 최상위 루트 오브젝트에 배치해야 합니다.", this);
            enabled = false;
            return;
        }
        
        // 이미 다른 매니저가 존재한다면 중복 객체 제거
        if(Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        // 최초 생성된 매니저를 싱글톤으로 등록
        Instance = this;
        // 씬이 변경되어도 유지
        DontDestroyOnLoad(gameObject);
        // Audio 관련 오브젝트 연결
        ConfigureAudioSources();
    }

    /// <summary>
    /// 각 AudioSource의 기본 설정과 MixerGroup을 연결
    /// </summary>
    private void ConfigureAudioSources()
    {
        ConfigureAudioSource(bgmSource, bgmMixerGroup, "BGM", true);
        ConfigureAudioSource(sfxSource, sfxMixerGroup, "SFX", false);
    }

    /// <summary>
    /// AudioSource의 기본 설정 및 출력 그룹 지정
    /// </summary>
    private void ConfigureAudioSource(AudioSource source, AudioMixerGroup mixerGroup, string sourceName, bool loop)
    {
        if(source == null)
        {
            Debug.LogError($"{sourceName} AudioSource가 연결되지 않았습니다.", this);
            return;
        }
        if(audioMixer == null || mixerGroup == null)
        {
            Debug.LogError($"{sourceName} AudioMixer 설정이 누락되었습니다.", this);
            return;
        }
        // 잘못된 AudioMixer의 그룹이 연결되지 않았는지 확인
        if(mixerGroup.audioMixer != audioMixer)
        {
            Debug.LogError($"{sourceName} Mixer Group이 GameAudioMixer에 속하지 않습니다.", this);
            return;
        }

        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;

        // 해당 AudioSource의 출력 그룹 지정
        source.outputAudioMixerGroup = mixerGroup;
    }

    // ==========================================
    // 볼륨 제어 (AudioMixer 연동)
    // ==========================================

    const float MinDb = -80f;
    const float MaxDb = 0f;
    const float MinVolume = 0.0001f;

    /// <summary>
    /// 슬라이더 값(0~1)을 dB로 변환하여 AudioMixer 마스터 볼륨을 설정합니다.
    /// </summary>
    public void SetMasterVolume(float volume)
    {
        SetMixerFloat("MasterVolume", volume);
    }

    /// <summary>
    /// 슬라이더 값(0~1)을 dB로 변환하여 AudioMixer BGM 볼륨을 설정합니다.
    /// </summary>
    public void SetBGMVolume(float volume)
    {
        SetMixerFloat("BGMVolume", volume);
    }

    /// <summary>
    /// 슬라이더 값(0~1)을 dB로 변환하여 AudioMixer SFX 볼륨을 설정합니다.
    /// </summary>
    public void SetSFXVolume(float volume)
    {
        SetMixerFloat("SFXVolume", volume);
    }

    /// <summary>
    /// 0~1 슬라이더 값을 -80~0 dB로 변환합니다.
    /// volume이 0에 가까우면 -80 dB, 1이면 0 dB를 반환합니다.
    /// </summary>
    float VolumeToDecibel(float volume)
    {
        if (volume <= MinVolume) return MinDb;
        float dB = Mathf.Log10(volume) * 20f;
        return Mathf.Clamp(dB, MinDb, MaxDb);
    }

    /// <summary>
    /// AudioMixer의 노출된 파라미터에 dB 값을 설정하고 성공 여부를 반환합니다.
    /// </summary>
    bool SetMixerFloat(string parameterName, float volume)
    {
        if (audioMixer == null)
        {
            Debug.LogWarning("AudioMixer가 연결되지 않았습니다.", this);
            return false;
        }

        float dB = VolumeToDecibel(volume);
        bool success = audioMixer.SetFloat(parameterName, dB);

        if (!success)
        {
            Debug.LogWarning($"AudioMixer에 '{parameterName}' 파라미터가 노출되어 있지 않거나 설정 실패했습니다.", this);
        }

        return success;
    }

    // ==========================================
    // BGM
    // ==========================================

    /// <summary>
    /// 배경음악 재생 및 기준 음악과 페이드 전환
    /// </summary>
    public void PlayBGM(AudioClip clip, float fadeDuration = 1f)
    {
        if(clip == null || bgmSource == null)
        {
            Debug.LogWarning("BGM Clip 또는 AudioSource가 없습니다.");
            return;
        }

        // 이미 같은 음악이 재생 중이면 처음부터 다시 재생하지 않음
        if(bgmSource.clip == clip && bgmSource.isPlaying) return;
        if(bgmCoroutine != null)
        {
            StopCoroutine(bgmCoroutine);
        }

        bgmCoroutine = StartCoroutine(ChangeBGMCoroutine(clip, Mathf.Max(0f, fadeDuration)));
    }

    /// <summary>
    /// 기존 음악을 줄이고 새로운 음악으로 교체
    /// </summary>
    private IEnumerator ChangeBGMCoroutine(AudioClip clip, float fadeDuration)
    {
        // 기존 배경음악 Fade Out
        if (bgmSource.isPlaying && fadeDuration > 0f)
        {
            yield return FadeBGMVolume(
                bgmSource.volume, 0f, fadeDuration
            );
        }

        bgmSource.Stop();
        bgmSource.clip = clip;

        // 새로운 음악은 작은 음량에서 시작
        bgmSource.volume = fadeDuration > 0f ? 0f : 1f;
        bgmSource.Play();

        // 새로운 배경음악 Fade In
        if (fadeDuration > 0f)
        {
            yield return FadeBGMVolume(
                0f, 1f, fadeDuration
            );
        }

        bgmCoroutine = null;
    }

    /// <summary>
    /// 배경음악 정지 및 Fade Out
    /// </summary>
    public void StopBGM(float fadeDuration = 1f, Action onComplete = null)
    {
        if (bgmSource == null)
        {
            onComplete?.Invoke();
            return;
        }

        if (bgmCoroutine != null)
        {
            StopCoroutine(bgmCoroutine);
        }

        bgmCoroutine = StartCoroutine(
            StopBGMCoroutine(Mathf.Max(0f, fadeDuration), onComplete)
        );
    }

    private IEnumerator StopBGMCoroutine(float fadeDuration, Action onComplete)
    {
        if (bgmSource.isPlaying && fadeDuration > 0f)
        {
            yield return FadeBGMVolume(
                bgmSource.volume, 0f, fadeDuration
            );
        }

        bgmSource.Stop();
        bgmSource.volume = 1f;

        bgmCoroutine = null;
        onComplete?.Invoke();
    }

    /// <summary>
    /// 배경음악 AudioSource의 음량을 부드럽게 변경
    /// </summary>
    private IEnumerator FadeBGMVolume(float startVolume, float targetVolume, float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float ratio = Mathf.Clamp01(elapsed / duration);

            bgmSource.volume = Mathf.Lerp(
                startVolume, targetVolume, ratio
            );

            yield return null;
        }

        bgmSource.volume = targetVolume;
    }

    // ==========================================
    // 2D SFX
    // ==========================================

    /// <summary>
    /// 일반 게임 효과음 재생
    /// </summary>
    public void PlaySFX(AudioClip clip, float volumeScale = 1f)
    {
        if(clip == null || sfxSource == null) return;

        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
    }

    // ==========================================
    // 3D SFX
    // ==========================================

    /// <summary>
    /// 지정된 월드 위치에서 3D 효과음 재생
    /// </summary>
    public void PlaySFXAtPosition(
        AudioClip clip,
        Vector3 position,
        float volumeScale = 1f)
    {
        if (clip == null || sfxMixerGroup == null)
        {
            return;
        }

        AudioSource source = GetAvailableSpatialSource();

        source.transform.position = position;

        source.PlayOneShot(
            clip, Mathf.Clamp01(volumeScale)
        );
    }

    /// <summary>
    /// 현재 사용하지 않는 3D AudioSource 반환
    /// </summary>
    private AudioSource GetAvailableSpatialSource()
    {
        // 재생이 끝난 AudioSource 재사용
        foreach (AudioSource source in spatialSfxPool)
        {
            if (source != null && !source.isPlaying)
            {
                return source;
            }
        }

        // 사용 가능한 AudioSource가 없으면 새로 생성
        GameObject sourceObject = new GameObject(
            $"3D_SFX_{spatialSfxPool.Count}"
        );

        sourceObject.transform.SetParent(transform, false);

        AudioSource newSource =
            sourceObject.AddComponent<AudioSource>();

        newSource.playOnAwake = false;
        newSource.loop = false;
        newSource.spatialBlend = 1f;
        newSource.rolloffMode = AudioRolloffMode.Logarithmic;
        newSource.minDistance = spatialMinDistance;
        newSource.maxDistance = Mathf.Max(
            spatialMinDistance, spatialMaxDistance
        );

        newSource.outputAudioMixerGroup = sfxMixerGroup;

        spatialSfxPool.Add(newSource);

        return newSource;
    }

    void OnDestroy()
    {
        // 현재 인스턴스가 파괴되는 경우에만 싱글톤 초기화
        if(Instance == this)
        {
            Instance = null;
        }
    }
}
