using UnityEngine;

public class Tutorial : MonoBehaviour
{
    [Header("키 가이드 패널")]
    [SerializeField] GameObject GuidePanel;

    private void Start()
    {
        // 가이드 패널은 Bootstrap의 UiManager 캔버스 계층에 있으므로 초기화가 끝난 뒤 찾아 연결합니다.
        if (GuidePanel == null && UiManager.Instance != null)
        {
            Transform[] uiChildren = UiManager.Instance.GetComponentsInChildren<Transform>(true);
            foreach (Transform child in uiChildren)
            {
                if (child.name == "KeyGuidePanel")
                {
                    GuidePanel = child.gameObject;
                    break;
                }
            }
        }

        if (GuidePanel != null)
        {
            GuidePanel.SetActive(false);
        }
        else
        {
            Debug.LogWarning("Tutorial의 KeyGuidePanel을 UiManager 하위에서 찾을 수 없습니다.", this);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (GuidePanel != null && other.CompareTag("Player"))
        {
            GuidePanel.SetActive(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (GuidePanel != null && other.CompareTag("Player"))
        {
            GuidePanel.SetActive(false);
        }
    }
}
