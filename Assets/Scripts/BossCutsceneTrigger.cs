using UnityEngine;

public class BossCutsceneTrigger : MonoBehaviour
{
    [SerializeField] BossCutsceneManager cutsceneManager;
    bool hasTriggered;

    
    private void OnTriggerExit(Collider other)
    {
        if (hasTriggered) return;

        if (other.CompareTag("Player"))
        {
            hasTriggered = true;

            // Boss Retry는 이미 등장 Timeline 마지막 상태를 준비하므로 다시 재생하지 않습니다.
            if (LoadingSceneManager.IsRetryEntryFor(gameObject.scene.name))
            {
                Collider retryTrigger = GetComponent<Collider>();
                if (retryTrigger != null) retryTrigger.enabled = false;
                return;
            }

            if (cutsceneManager != null)
            {
                cutsceneManager.StartBossCutscene();
            }
            // 트리거 콜라이더 비활성화 (중복 실행 방지)
            GetComponent<Collider>().enabled = false;
        }
    }
}
