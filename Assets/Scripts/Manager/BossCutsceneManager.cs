
using UnityEngine;
using UnityEngine.Playables;

public class BossCutsceneManager : MonoBehaviour
{
    [SerializeField] GameObject bossObject;          // 보스 오브젝트
    [SerializeField] GameObject bossRestrictedArea;  // 보스전 시작 시 입구를 차단하는 오브젝트
    [SerializeField] string bossName;                // 보스 HP UI에 표시할 이름
    [SerializeField] PlayableDirector timeLineDirector; // 보스 등장 컷신을 재생하는 Timeline
    [SerializeField] BossAIController aIController;  // 보스 AI를 제어하는 컴포넌트

    [Header("테스트용 셋팅")]
    [SerializeField] Transform debugTargetPoint;     // 디버그 전투에서 보스가 공격할 테스트 대상

    bool isDebugTest;       // 디버그 전투 여부
    bool hasStartCutscene;  // 컷신이 이미 시작되었는지 확인 (일반 진입 컷신 재생 방지 및 Retry 컷신 생략에 사용)
    bool isBossDefeated;    // 보스 사망 처리가 이미 실행되었는지 확인
    bool isRetryWaiting;    // Retry 진입 대기 상태. 플레이어가 보스 방에 진입할 때까지 전투 시작을 대기한다.
    bool hasStartedBattle;  // 전투가 이미 시작되었는지 확인 (중복 실행 방지)

    MonsterStats bossStats; // 보스의 체력 및 사망 이벤트를 관리하는 컴포넌트

    private void Awake()
    {
        // 씬 진입 시 보스전 입구가 열려 있는 상태로 시작하도록 설정한다.
        // 보스전이 시작되기 전에는 입구를 차단하지 않는다.
        if (bossRestrictedArea != null)
            bossRestrictedArea.SetActive(false);
    }

    public void StartBossCutscene()
    {
        // 이미 컷신이 시작되었다면 중복 실행하지 않는다.
        if (hasStartCutscene) return;

        // 컷신이 재생되는 동안 플레이어의 일반 UI를 컷신 모드로 전환한다.
        if (UiManager.Instance != null)
        {
            UiManager.Instance.ToggleCutsceneMode(true);
        }

        // Timeline이 연결되어 있다면 보스 등장 컷신을 재생한다.
        if (timeLineDirector != null)
        {
            timeLineDirector.Play();
        }

        // Timeline이 없더라도 컷신 시작 요청이 처리된 것으로 기록한다.
        hasStartCutscene = true;
    }

    /// <summary>
    /// Retry 진입 시 호출된다. Retry 진입 대기 상태만 설정하고,
    /// Timeline을 평가하거나 재생하지 않으며, 전투를 즉시 시작하지 않는다.
    /// 실제 전투 시작은 플레이어가 보스 방에 진입할 때 Trigger에서 처리한다.
    /// </summary>
    public void StartRetryBattle()
    {
        if (!LoadingSceneManager.IsRetryEntryFor(gameObject.scene.name)) return;

        // Retry 진입 대기 상태를 설정한다.
        // 이 상태는 플레이어가 보스 방 안쪽으로 진입할 때 Trigger에서 소비된다.
        isRetryWaiting = true;

        // 컷신을 재생하지 않으므로 이미 처리된 것으로 기록하여
        // StartBossCutscene()이 호출되어도 컷신이 재생되지 않도록 한다.
        hasStartCutscene = true;

        // 이전 전투에서 남아 있는 보스 HUD를 숨긴다.
        if(UiManager.Instance != null)
        {
            UiManager.Instance.ToggleBossInfoGroup(false);
        }
    }

    /// <summary>
    /// Retry 진입 대기 상태인지 반환한다.
    /// Trigger에서 Retry 진입 여부를 확인하는 데 사용한다.
    /// </summary>
    public bool IsRetryWaiting()
    {
        return isRetryWaiting;
    }

    public void StartBossDebugTest()
    {
        // 이미 컷신 또는 전투 시작 절차가 진행되었다면 중복 실행하지 않는다.
        if (hasStartCutscene) return;

        // 디버그 전투에 사용할 대상이 없으면 실행하지 않는다.
        if (debugTargetPoint == null)
        {
            Debug.LogWarning("[BossDebug] Debug Target Point가 지정되지 않았습니다.", this);
            return;
        }

        // 이후 IntroFinished()에서 플레이어 대신 테스트 대상을 사용하도록 설정한다.
        isDebugTest = true;

        // 일반 보스 컷신 시작 절차를 재사용한다.
        StartBossCutscene();
    }

    /// <summary>
    /// Timeline Signal Receiver에서 호출되는 메서드이다.
    /// 컷신 종료 UI 처리를 수행하고 공통 전투 시작 함수를 호출한다.
    /// 메서드 시그니처와 외부 Signal 연결은 유지한다.
    /// </summary>
    public void IntroFinished()
    {
        // 컷신 모드를 종료하고 UI를 복구한다.
        if (UiManager.Instance != null)
        {
            UiManager.Instance.ToggleCutsceneMode(false);
        }

        // 공통 전투 시작 함수를 호출하여 보스전 준비를 수행한다.
        // 일반 진입과 Retry 진입에서 동일한 로직을 사용한다.
        StartBossBattleCommon();
    }

    /// <summary>
    /// 일반 진입과 Retry 진입에서 공통으로 사용하는 보스 전투 시작 함수이다.
    /// 중복 실행 방지 처리를 포함하여 전투가 반복 시작되지 않도록 한다.
    /// </summary>
    public void StartBossBattleCommon()
    {
        // 이미 전투가 시작되었다면 중복 실행하지 않는다.
        // Timeline Signal이 중복 발화하거나 Trigger가 반복 호출되어도
        // 전투 준비가 한 번만 수행되도록 한다.
        if (hasStartedBattle) return;

        // 중복 실행 방지: 실제 전투 시작 처리를 수행하기 전에 플래그를 설정하여
        // 재진입을 막는다.
        hasStartedBattle = true;

        // Retry 진입 대기 상태를 소비한다.
        // 전투 시작 처리와 일관되게 상태를 소모하여 다음 진입에 영향을 주지 않는다.
        isRetryWaiting = false;

        // Retry 상태를 정리하여 이후 일반 진입이나 다른 씬 전환에 영향을 주지 않도록 한다.
        LoadingSceneManager.ClearRetryEntry();

        // 컷신이 끝났을 때 보스의 MonsterStats를 가져온다.
        if (bossObject != null)
        {
            bossStats = bossObject.GetComponent<MonsterStats>();

            if (bossStats != null)
            {
                // 같은 이벤트가 중복 등록되는 것을 방지하기 위해
                // 기존 등록을 먼저 해제한 뒤 다시 등록한다.
                bossStats.OnDeath -= OnBossDefeated;
                bossStats.OnDeath += OnBossDefeated;
            }
        }

        // 컷신 모드를 종료하고 보스 HP UI를 표시한다.
        if (UiManager.Instance != null)
        {
            UiManager.Instance.ToggleBossInfoGroup(true);

            // 보스의 체력 정보를 UI에 전달한다.
            if (bossStats != null)
            {
                UiManager.Instance.InitBossHpUi(bossStats, bossName);
            }
        }

        // 컷신이 끝나고 보스전이 시작되는 시점에 입구를 차단한다.
        if (bossRestrictedArea != null)
            bossRestrictedArea.SetActive(true);

        Transform battleTarget = null;
        GameObject playerObject = GameObject.FindWithTag("Player");
        PlayerHealthController playerHealth = playerObject != null
            ? playerObject.GetComponent<PlayerHealthController>()
            : null;
        bool isPlayerDead = playerHealth != null && playerHealth.IsDeath;

        // 디버그 테스트라면 Inspector에 지정한 테스트 대상을 사용한다.
        if (isDebugTest)
        {
            battleTarget = debugTargetPoint;
        }
        else
        {
            // 일반 전투라면 Player 태그가 지정된 오브젝트를 찾는다.
            if (playerObject != null)
            {
                battleTarget = playerObject.transform;
            }
        }

        // 보스 AI에 전투 대상을 전달하고 전투를 시작한다.
        if (!isPlayerDead && aIController != null)
        {
            aIController.StartBossBattle(battleTarget);
            // 이번 게임 실행에서 보스 전투가 시작되었음을 기록한다.
            // 씬을 이동하거나 Retry하더라도 GameSessionManager가 유지하므로
            // 이후 보스 방에 재진입할 때 컷신을 생략할 수 있다.
            GameSessionManager.Instance?.MarkBossEncounterStarted();
        }
    }

    private void OnBossDefeated()
    {
        // 이미 사망 처리가 실행되었다면 중복으로 처리하지 않는다.
        if (isBossDefeated) return;
        isBossDefeated = true;

        // 보스 사망 이벤트 구독을 해제한다.
        UnsubscribeBossDeath();

        // 보스가 사망하면 입구 차단 오브젝트를 비활성화하여 다시 개방한다.
        if (bossRestrictedArea != null)
        {
            bossRestrictedArea.SetActive(false);
        }

        // 보스 HP UI를 숨긴다.
        if (UiManager.Instance != null)
        {
            UiManager.Instance.ToggleBossInfoGroup(false);
        }
    }

    private void OnDisable()
    {
        // 오브젝트가 비활성화될 때 이벤트 구독을 해제하여
        // 비활성화된 매니저가 보스 사망 이벤트를 받지 않도록 한다.
        UnsubscribeBossDeath();
    }

    private void OnDestroy()
    {
        // 오브젝트가 파괴될 때도 이벤트 구독을 해제한다.
        // OnDisable()에서 이미 해제했더라도 중복 해제는 안전하다.
        UnsubscribeBossDeath();
    }

    private void UnsubscribeBossDeath()
    {
        // MonsterStats가 존재할 때만 이벤트 구독을 해제한다.
        if (bossStats != null)
        {
            bossStats.OnDeath -= OnBossDefeated;
        }
    }
}
