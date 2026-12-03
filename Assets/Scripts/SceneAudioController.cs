using UnityEngine;

/// <summary>
/// 현재 씬에서 사용할 배경음악을 SoundManager에 요청
/// </summary>
public class SceneAudioController : MonoBehaviour
{
    [Header("Scene BGM")]
    [SerializeField] AudioClip bgmClip;
    [SerializeField, Min(0f)]
    float fadeDuration = 1f;

    void Start()
    {
        if(SoundManager.Instance == null)
        {
            Debug.LogWarning("SoundManager를 찾을 수 없습니다.", this);
            return;
        }
        if(bgmClip == null)
        {
            Debug.LogWarning("현재 씬의 BGM이 지정되지 않았습니다.", this);
            return;
        }

        // 현재 씬의 배경음악 재생 요청
        SoundManager.Instance.PlayBGM(bgmClip, fadeDuration);
    }
}
