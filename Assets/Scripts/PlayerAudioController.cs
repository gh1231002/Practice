using UnityEngine;

/// <summary>
/// 플레이어 전용 효과음(무기 스윙 등) 재생을 담당하는 컴포넌트
/// </summary>
public class PlayerAudioController : MonoBehaviour
{
    /// <summary>
    /// 전달받은 WeaponData에 등록된 무기 스윙 사운드를 재생합니다.
    /// </summary>
    public void PlayWeaponSwing(WeaponData weaponData)
    {
        // 무기 데이터나 스윙 클립이 비어 있으면 예외 없이 종료
        if (weaponData == null || weaponData.swingSfx == null) return;

        // SoundManager가 아직 준비되지 않았거나 누락된 경우 안전하게 종료
        if (SoundManager.Instance == null) return;

        SoundManager.Instance.PlaySFX(weaponData.swingSfx, weaponData.swingSfxVolume);
    }
}
