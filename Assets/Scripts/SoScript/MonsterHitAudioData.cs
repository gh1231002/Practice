using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 몬스터 재질별 피격 사운드 목록과 볼륨을 보관하는 ScriptableObject
/// </summary>
[CreateAssetMenu(fileName = "MonsterHitAudioData", menuName = "Scriptable Objects/MonsterHitAudioData")]
public class MonsterHitAudioData : ScriptableObject
{
    [Header("피격 사운드 설정")]
    [SerializeField] List<AudioClip> hitClips = new List<AudioClip>();
    [SerializeField, Range(0f, 1f)] float volume = 1f;

    public float Volume => volume;

    /// <summary>
    /// 등록된 피격 사운드 중 유효한 클립 하나를 무작위로 반환합니다.
    /// </summary>
    public AudioClip GetRandomClip()
    {
        if (hitClips == null || hitClips.Count == 0) return null;

        // 비어 있지 않은 클립만 후보로 추려 NullReference 방지
        int validCount = 0;
        for (int i = 0; i < hitClips.Count; i++)
        {
            if (hitClips[i] != null) validCount++;
        }

        if (validCount == 0) return null;

        int targetIndex = Random.Range(0, validCount);
        for (int i = 0; i < hitClips.Count; i++)
        {
            if (hitClips[i] == null) continue;
            if (targetIndex == 0) return hitClips[i];
            targetIndex--;
        }

        return null;
    }
}
