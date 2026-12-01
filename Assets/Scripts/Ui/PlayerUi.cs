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
            // �ߺ� ���� ����
            player.ChangeHp -= ChangeHpBar;
            player.ChangeHp += ChangeHpBar;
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
        // �����̴� ������ ���� ����
        HpBar.value = CurHp / MaxHp;

        // �ؽ�Ʈ ǥ�ô� ������ ��ȯ�Ͽ� ������ Ȯ��
        // 0.1�̶� ����ִٸ� 1�� ǥ��
        int displayCurHp = Mathf.CeilToInt(CurHp);
        int displayMaxHp = Mathf.RoundToInt(MaxHp);

        // UI �ؽ�Ʈ ����
        HpText.text = $"{displayCurHp} / {displayMaxHp}";
    }
}
