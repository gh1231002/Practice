using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayerUi : MonoBehaviour
{
    [SerializeField] Slider HpBar;
    [SerializeField] TextMeshProUGUI HpText;
    [SerializeField] TextMeshProUGUI PlayerNameText;
    Player_CC Player;

    private void OnEnable()
    {
        RefreshPlayerName();

        GameObject obj = GameObject.FindWithTag("Player");
        if (obj != null && obj.TryGetComponent<Player_CC>(out var player))
        {
            // 중복 구독 방지
            player.ChangeHp -= ChangeHpBar;
            player.ChangeHp += ChangeHpBar;

            // 현재 플레이어 체력을 즉시 UI에 반영한다.
            ChangeHpBar(player.ReturnCurHp(), player.ReturnMaxHp());
        }
    }

    /// <summary>
    /// 현재 저장 데이터의 플레이어 닉네임을 HUD에 표시한다.
    /// </summary>
    public void RefreshPlayerName()
    {
        if (PlayerNameText == null) return;

        SaveData currentData = SaveManager.Instance != null
            ? SaveManager.Instance.CurrentData
            : null;
        PlayerNameText.text = currentData != null ? currentData.PlayerName : string.Empty;
    }

    private void OnDestroy()
    {
        GameObject obj = GameObject.FindWithTag("Player");

        if(obj != null && obj.TryGetComponent<Player_CC>(out var player))
        {
            player.ChangeHp -= ChangeHpBar;
        }
    }

    private void ChangeHpBar(float CurHp, float MaxHp)
    {
        // 슬라이더 게이지 비율 계산
        HpBar.value = CurHp / MaxHp;

        // 텍스트 표시는 정수로 변환하여 가독성 확보
        // 0.1이라도 남아있다면 1로 표시
        int displayCurHp = Mathf.CeilToInt(CurHp);
        int displayMaxHp = Mathf.RoundToInt(MaxHp);

        // UI 텍스트 갱신
        HpText.text = $"{displayCurHp} / {displayMaxHp}";
    }
}
