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

    [Header("걷기 발소리")]
    [SerializeField] AudioClip[] walkClips = new AudioClip[0];

    [Header("달리기 발소리")]
    [SerializeField] AudioClip[] runClips = new AudioClip[0];

    [Header("점프 시작 소리")]
    [SerializeField] AudioClip jumpStartClip;

    [Header("착지 소리")]
    [SerializeField] AudioClip landClip;

    public PlayerFootStepType SurfaceType => surfaceType;
    public AudioClip[] WalkClips => walkClips;
    public AudioClip[] RunClips => runClips;
    public AudioClip JumpStartClip => jumpStartClip;
    public AudioClip LandClip => landClip;

    /// <summary>
    /// 현재 이동 상태에 맞는 발소리 배열을 반환한다.
    /// </summary>
    public AudioClip[] GetClips(bool isRunning)
    {
        return isRunning ? runClips : walkClips;
    }
}

/// <summary>
/// TerrainLayer와 발소리 재질을 연결하는 데이터
/// </summary>
[Serializable]
public class TerrainFootStepMapping
{
    [Header("Terrain Texture Layer")]
    [SerializeField] TerrainLayer terrainLayer;

    [Header("발소리 재질")]
    [SerializeField] PlayerFootStepType surfaceType;

    public TerrainLayer TerrainLayer => terrainLayer;
    public PlayerFootStepType SurfaceType => surfaceType;
}

/// <summary>
/// 플레이어 바닥 재질별 발소리 데이터를 관리하는 ScriptableObject
/// </summary>
[CreateAssetMenu(fileName = "PlayerFootstepAudioData", menuName = "Scriptable Objects/PlayerFootstepAudioData")]
public class PlayerFootstepAudioData : ScriptableObject
{
    [Header("바닥 재질별 발소리 설정")]
    [SerializeField] List<PlayerFootStepAudioSet> surfaceAudioSets = new List<PlayerFootStepAudioSet>();

    [Header("공통 음량")]
    [SerializeField, Range(0f, 1f)]
    float volume = 1f;

    [Header("TerrainLayer 재질 매핑")]
    [SerializeField] List<TerrainFootStepMapping> terrainLayerMappings = new List<TerrainFootStepMapping>();

    public float Volume => volume;

    /// <summary>
    /// 발소리 재질에 해당하는 오디오 데이터를 검색한다.
    /// </summary>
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

    public bool TryGetTerrainSurfaceType(TerrainLayer terrainLayer, out PlayerFootStepType surfaceType)
    {
        if(terrainLayerMappings != null)
        {
            foreach(TerrainFootStepMapping mapping in terrainLayerMappings)
            {
                if(mapping != null && mapping.TerrainLayer == terrainLayer)
                {
                    surfaceType = mapping.SurfaceType;
                    return true;
                }
            }
        }

        surfaceType = default;
        return false;
    }
}
