
using UnityEngine;

/// <summary>
/// 플레이어 전용 효과음 재생을 담당합니다.
/// 무기 스윙, 발소리, 점프 시작, 착지 소리를 처리합니다.
/// </summary>
public class PlayerAudioController : MonoBehaviour
{
    [Header("발소리 데이터")]
    [SerializeField] PlayerFootstepAudioData footstepAudioData;

    [Header("피격 사운드")]
    [SerializeField] AudioClip hitClip;
    [SerializeField, Range(0f, 1f)] float hitVolume = 1f;

    [Header("발소리 중복 재생 방지")]
    [Tooltip("Blend Tree에서 여러 Animation Event가 발생할 때 중복 재생을 방지합니다.")]
    [SerializeField, Min(0f)] float footstepEventInterval = 0.08f;

    [Tooltip("이 가중치보다 낮은 애니메이션 클립의 발소리 이벤트는 무시합니다.")]
    [SerializeField, Range(0f, 1f)] float minimumClipWeight = 0.5f;

    PlayerMovement playerMovement;
    PlayerHealthController playerHealth;

    float lastFootstepTime = float.NegativeInfinity;
    AudioClip lastFootstepClip;

    private void Awake()
    {
        playerMovement = GetComponent<PlayerMovement>();
        playerHealth = GetComponent<PlayerHealthController>();
    }

    private void OnEnable()
    {
        if(playerHealth == null) playerHealth = GetComponent<PlayerHealthController>();
        if(playerHealth != null)
        {
            playerHealth.OnDamageApplied -= PlayHitClip;
            playerHealth.OnDamageApplied += PlayHitClip;
        }
    }
    private void OnDisable()
    {
        if(playerHealth != null)
        {
            playerHealth.OnDamageApplied -= PlayHitClip;
        }
    }
    
    /// <summary>
    /// 플레이어에게 실제 피해가 적용되었을 때 피격음 재생합니다.
    /// </summary>
    private void PlayHitClip()
    {
        if(hitClip == null || SoundManager.Instance == null) return;
        SoundManager.Instance.PlaySFX(hitClip, hitVolume);
    }

    /// <summary>
    /// 전달받은 WeaponData에 등록된 무기 스윙 사운드를 재생합니다.
    /// </summary>
    public void PlayWeaponSwing(WeaponData weaponData)
    {
        if (weaponData == null || weaponData.swingSfx == null) return;
        if (SoundManager.Instance == null) return;

        SoundManager.Instance.PlaySFX(weaponData.swingSfx, weaponData.swingSfxVolume);
    }

    /// <summary>
    /// 현재 바닥 재질과 이동 상태에 맞는 발소리를 재생합니다.
    /// Animation Event에서 호출합니다.
    /// </summary>
    public void PlayFootstep(AnimationEvent animationEvent)
    {
        if (footstepAudioData == null || playerMovement == null) return;
        if (SoundManager.Instance == null) return;

        // Blend Tree에서 가중치가 낮은 클립의 이벤트는 무시합니다.
        if (animationEvent != null && animationEvent.isFiredByAnimator && animationEvent.animatorClipInfo.weight < minimumClipWeight)
        {
            return;
        }

        // 같은 시점에 중복 발생하는 발소리 이벤트를 방지합니다.
        if (Time.time - lastFootstepTime < footstepEventInterval)
            return;

        if (!TryGetCurrentOrLastSurfaceAudioSet(out PlayerFootStepAudioSet audioSet))
            return;

        // IsWalk가 true이면 걷기, false이면 달리기 발소리를 사용합니다.
        bool isRunning = !playerMovement.IsWalk;

        AudioClip clip = GetRandomClip(audioSet.GetClips(isRunning));

        if (clip == null) return;

        SoundManager.Instance.PlaySFX(clip, footstepAudioData.Volume);

        lastFootstepClip = clip;
        lastFootstepTime = Time.time;
    }

    /// <summary>
    /// 점프 시작 애니메이션에서 호출합니다.
    /// 마지막으로 정상 판정된 지면의 재질을 사용합니다.
    /// </summary>
    public void PlayJumpStart()
    {
        if (footstepAudioData == null || playerMovement == null) return;
        if (SoundManager.Instance == null) return;

        if (!TryGetSurfaceAudioSet(playerMovement.LastGroundCollider, playerMovement.LastGroundPoint, out PlayerFootStepAudioSet audioSet))
        {
            return;
        }

        PlaySurfaceClip(audioSet.JumpStartClip);
    }

    /// <summary>
    /// 착지 애니메이션에서 호출합니다.
    /// 현재 지면을 우선 확인하고, 없으면 마지막 지면을 사용합니다.
    /// </summary>
    public void PlayLand()
    {
        if (footstepAudioData == null || playerMovement == null) return;
        if (SoundManager.Instance == null) return;

        if (!TryGetCurrentOrLastSurfaceAudioSet(out PlayerFootStepAudioSet audioSet))
            return;

        PlaySurfaceClip(audioSet.LandClip);
    }

    /// <summary>
    /// 현재 지면 정보를 우선 사용하고, 없으면 마지막 지면 정보를 사용합니다.
    /// </summary>
    private bool TryGetCurrentOrLastSurfaceAudioSet(out PlayerFootStepAudioSet audioSet)
    {
        audioSet = null;

        if (TryGetSurfaceAudioSet(playerMovement.CurrentGroundCollider, playerMovement.CurrentGroundPoint, out audioSet))
        {
            return true;
        }

        return TryGetSurfaceAudioSet(playerMovement.LastGroundCollider, playerMovement.LastGroundPoint, out audioSet);
    }

    /// <summary>
    /// Collider와 접촉 위치를 통해 바닥 재질의 오디오 데이터를 찾습니다.
    /// </summary>
    private bool TryGetSurfaceAudioSet(Collider groundCollider, Vector3 groundPoint, out PlayerFootStepAudioSet audioSet)
    {
        audioSet = null;

        if (groundCollider == null || footstepAudioData == null)
            return false;

        if (!TryGetSurfaceType(groundCollider, groundPoint, out PlayerFootStepType surfaceType))
        {
            return false;
        }

        return footstepAudioData.TryGetSurfaceAudioSet(surfaceType, out audioSet);
    }

    /// <summary>
    /// 바닥이 Terrain인지 일반 Collider인지 구분하여 재질을 판별합니다.
    /// </summary>
    private bool TryGetSurfaceType(Collider groundCollider, Vector3 groundPoint, out PlayerFootStepType surfaceType)
    {
        // Terrain인 경우 TerrainLayer의 알파맵으로 재질을 판별합니다.
        TerrainCollider terrainCollider = groundCollider as TerrainCollider;

        if (terrainCollider != null)
        {
            return TryGetTerrainSurfaceType(terrainCollider, groundPoint, out surfaceType);
        }

        // 일반 Collider인 경우 FootstepSurface 컴포넌트에서 재질을 가져옵니다.
        FootstepSurface footstepSurface = groundCollider.GetComponent<FootstepSurface>();

        if (footstepSurface == null)
        {
            footstepSurface = groundCollider.GetComponentInParent<FootstepSurface>();
        }

        if (footstepSurface != null)
        {
            surfaceType = footstepSurface.SurfaceType;
            return true;
        }

        surfaceType = default;
        return false;
    }

    /// <summary>
    /// Terrain의 접촉 위치에서 가장 높은 텍스처 가중치를 가진 TerrainLayer를 찾습니다.
    /// </summary>
    private bool TryGetTerrainSurfaceType(TerrainCollider terrainCollider, Vector3 groundPoint, out PlayerFootStepType surfaceType)
    {
        surfaceType = default;

        Terrain terrain = terrainCollider.GetComponent<Terrain>();

        if (terrain == null)
            terrain = terrainCollider.GetComponentInParent<Terrain>();

        if (terrain == null || terrain.terrainData == null)
            return false;

        TerrainData terrainData = terrain.terrainData;

        TerrainLayer[] terrainLayers = terrainData.terrainLayers;

        if (terrainLayers == null || terrainLayers.Length == 0)
            return false;

        // 월드 좌표를 Terrain의 로컬 좌표로 변환합니다.
        Vector3 localPoint = terrain.transform.InverseTransformPoint(groundPoint);

        Vector3 terrainSize = terrainData.size;

        if (terrainSize.x <= 0f || terrainSize.z <= 0f)
            return false;

        // Terrain 내부 위치를 0~1 범위의 정규화 좌표로 변환합니다.
        float normalizedX = Mathf.Clamp01(localPoint.x / terrainSize.x);
        float normalizedZ = Mathf.Clamp01(localPoint.z / terrainSize.z);

        int alphamapWidth = terrainData.alphamapWidth;
        int alphamapHeight = terrainData.alphamapHeight;

        if (alphamapWidth <= 0 || alphamapHeight <= 0)
            return false;

        // 실제 접촉 위치에 해당하는 알파맵 좌표를 계산합니다.
        int mapX = Mathf.Clamp(Mathf.RoundToInt(normalizedX * (alphamapWidth - 1)), 0, alphamapWidth - 1);

        int mapY = Mathf.Clamp(Mathf.RoundToInt(normalizedZ * (alphamapHeight - 1)), 0, alphamapHeight - 1);

        // 접촉 위치의 모든 TerrainLayer 가중치를 가져옵니다.
        float[,,] alphamaps = terrainData.GetAlphamaps(mapX, mapY, 1, 1);

        int layerCount = Mathf.Min(terrainLayers.Length, terrainData.alphamapLayers);

        if (layerCount <= 0)
            return false;

        // 가중치가 가장 높은 TerrainLayer를 찾습니다.
        int dominantLayerIndex = 0;
        float highestWeight = alphamaps[0, 0, 0];

        for (int i = 1; i < layerCount; i++)
        {
            float weight = alphamaps[0, 0, i];

            if (weight > highestWeight)
            {
                highestWeight = weight;
                dominantLayerIndex = i;
            }
        }

        TerrainLayer dominantLayer = terrainLayers[dominantLayerIndex];

        if (dominantLayer == null)
            return false;

        // 찾은 TerrainLayer를 발소리 재질로 변환합니다.
        return footstepAudioData.TryGetTerrainSurfaceType(dominantLayer, out surfaceType);
    }

    /// <summary>
    /// 여러 발소리 클립 중 하나를 무작위로 선택합니다.
    /// 직전 발소리와 다른 클립을 우선 선택합니다.
    /// </summary>
    private AudioClip GetRandomClip(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0)
            return null;

        int startIndex = Random.Range(0, clips.Length);
        AudioClip fallbackClip = null;

        for (int i = 0; i < clips.Length; i++)
        {
            int index = (startIndex + i) % clips.Length;
            AudioClip candidate = clips[index];

            if (candidate == null)
                continue;

            if (fallbackClip == null)
                fallbackClip = candidate;

            if (candidate != lastFootstepClip)
                return candidate;
        }

        // 사용할 수 있는 클립이 하나뿐이면 해당 클립을 재사용합니다.
        return fallbackClip;
    }

    /// <summary>
    /// 점프 시작 및 착지 사운드를 공통 음량으로 재생합니다.
    /// </summary>
    private void PlaySurfaceClip(AudioClip clip)
    {
        if (clip == null || SoundManager.Instance == null)
            return;

        SoundManager.Instance.PlaySFX(clip, footstepAudioData.Volume);
    }
}