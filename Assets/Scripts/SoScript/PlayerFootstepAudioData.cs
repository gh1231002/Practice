using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 특정 바닥 재질에서 사용할 발소리 데이터
/// </summary>
[Serializable]
public class PlayerFootStepAudioSet
{
    [Header("바닥 재질")]
    [SerializeField] PlayerFootStepType surfaceType;

    [Header("발소리 설정")]
    [Tooltip("걷기와 달리기에서 공통에서 사용할 발소리 목록")]
    [SerializeField] AudioClip[] footStepClips = new AudioClip[0];

    public PlayerFootStepType SurfaceType => surfaceType;
    public AudioClip[] FootStepClips => footStepClips;
}

/// <summary>
/// 플레이어 바닥 재질별 발소리 데이터를 관리하는 ScriptableObject
/// </summary>
[CreateAssetMenu(fileName = "PlayerFootstepAudioData", menuName = "Scriptable Objects/PlayerFootstepAudioData")]
public class PlayerFootstepAudioData : ScriptableObject
{
    [Header("바닥 재질별 발소리 설정")]
    [SerializeField] List<PlayerFootStepAudioSet> surfaceAudioSets = new List<PlayerFootStepAudioSet>();

    [Tooltip("발소리의 음량")]
    [SerializeField, Range(0f, 1f)]
    float footStepVolume = 1f;

    public bool TryGetSurfaceAudioSet(PlayerFootStepType surfaceType, out PlayerFootStepAudioSet audioSet)
    {
        if(surfaceAudioSets != null)
        {
            foreach(PlayerFootStepAudioSet set in surfaceAudioSets)
            {
                if(set != null && set.SurfaceType == surfaceType)
                {
                    audioSet = set;
                    return true;
                }
            }
        }

        audioSet = null;
        return false;
    }
}
