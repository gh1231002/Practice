using UnityEngine;

public class SettingsController : MonoBehaviour
{
    [Header("설정 화면 패널 UI")]
    [SerializeField] GameObject settingsPanel;

    /// <summary>
    /// 설정 패널이 현재 열려 있는지 여부
    /// </summary>
    public bool IsOpen => settingsPanel != null && settingsPanel.activeInHierarchy;

    /// <summary>
    /// UiManager에서 제어할때 호출하는 변수
    /// </summary>
    public GameObject panel => settingsPanel;

    void Start()
    {
        // 설정 화면 패널 비활성화
        settingsPanel.SetActive(false);
    }

    public void OffSettingsPanel()
    {
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }

        // 열린 패널 목록에도 등록된 루트를 닫아 ESC 입력 상태를 함께 정리한다.
        if (UiManager.Instance != null)
        {
            UiManager.Instance.ClosePanel(gameObject);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    public void OpenSettingsPanel()
    {
        if (settingsPanel == null) return;

        // 루트를 열고 패널 목록에 등록해 같은 부모의 마지막 sibling으로 이동한다.
        if (UiManager.Instance != null)
        {
            UiManager.Instance.OpenPanel(gameObject);
        }
        else
        {
            gameObject.SetActive(true);
        }

        settingsPanel.SetActive(true);
    }
}
