using UnityEngine;

public class BossCutsceneTrigger : MonoBehaviour
{
    [SerializeField] BossCutsceneManager cutsceneManager;
    bool hasTriggered;
    // OnTriggerEnter에서 플레이어의 진입 위치를 기록하여
    // OnTriggerExit에서 이동 방향을 판별하는 데 사용한다.
    Vector3? enterPosition;

    private void OnTriggerEnter(Collider other)
    {
        // 플레이어가 Trigger 영역에 진입했을 때의 위치를 기록한다.
        // Retry 시작 위치가 Trigger와 겹치는 경우에도 OnTriggerEnter가 호출되지 않을 수 있으므로,
        // 이 값이 null이면 OnTriggerExit에서 별도로 처리한다.
        if (other.CompareTag("Player"))
        {
            enterPosition = other.transform.position;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (hasTriggered) return;

        if (!other.CompareTag("Player")) return;

        // 진입 방향 판별: 플레이어가 보스 방 안쪽으로 빠져나가는 경우에만 처리한다.
        // 단순히 OnTriggerExit이 호출되었다고 전투를 시작하면 안 되며,
        // 보스 방 바깥쪽으로 나가는 경우에는 처리를 하지 않고 Trigger를 유지한다.
        Vector3 exitPosition = other.transform.position;
        Vector3 referencePosition = enterPosition ?? transform.position;
        Vector3 moveDirection = (exitPosition - referencePosition).normalized;

        // Trigger의 forward 방향을 기준으로 안쪽 방향을 판별한다.
        // 내부적으로 보스 방은 Trigger의 forward 방향(+z)에 위치하므로,
        // 이동 방향이 forward와 유사할 때만 보스 방 안쪽으로 진입한 것으로 간주한다.
        float dot = Vector3.Dot(moveDirection, transform.forward);

        // 안쪽으로 나가지 않으면 아무 처리를 하지 않고 Trigger를 유지한다.
        // 이렇게 하면 보스 방 밖으로 되돌아갈 때 전투가 잘못 시작되지 않는다.
        if (dot <= 0f) return;

        hasTriggered = true;
        enterPosition = null;

        if (cutsceneManager == null) return;

        // Retry 진입이거나 이번 게임 실행에서 이미 보스 전투를 시작했다면
        // 컷신을 생략하고 바로 전투를 시작한다.
        bool shouldSkipCutscene = 
            cutsceneManager.IsRetryWaiting() ||
            (GameSessionManager.Instance != null &&
            GameSessionManager.Instance.HasBossEncounterStartedThisSession);

        if (shouldSkipCutscene)
        {
            cutsceneManager.StartBossBattleCommon();
            // Retry 상태는 StartBossBattleCommon 내부에서 소비되고 정리된다.
            // Trigger는 비활성화하지 않지만 hasTriggered로 중복 실행을 방지한다.
            return;
        }

        // 일반 진입: 기존 StartBossCutscene()을 호출하여 컷신을 재생한다.
        // 컷신이 중복 재생되지 않도록 StartBossCutscene 내부에서 실행 방지 처리를 수행한다.
        cutsceneManager.StartBossCutscene();

        // 트리거 콜라이더 비활성화 (중복 실행 방지)
        Collider triggerCollider = GetComponent<Collider>();
        if (triggerCollider != null) triggerCollider.enabled = false;
    }
}
