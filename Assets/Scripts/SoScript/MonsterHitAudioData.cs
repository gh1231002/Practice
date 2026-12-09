using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 몬스터 재질별 피격 사운드 목록과 볼륨을 보관하는 ScriptableObject
/// </summary>
[CreateAssetMenu(fileName = "MonsterHitAudioData", menuName = "Scriptable Objects/MonsterHitAudioData")]
public class MonsterHitAudioData : ScriptableObject
{
    [Header("피격 사운드 설정")]
    [SerializeField] AudioClip hitClip;
    [SerializeField, Range(0f, 1f)] float volume = 1f;

    public float Volume => volume;
    public AudioClip HitClip => hitClip;
}
