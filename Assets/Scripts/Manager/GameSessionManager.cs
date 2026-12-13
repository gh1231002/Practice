using UnityEngine;

public class GameSessionManager : MonoBehaviour
{
    public static GameSessionManager Instance {get; private set;}

    // 이번 게임 실행 중 보스 전투를 시작한 적이 있는지 기록한다.
    // 일반 bool이므로 게임을 새로 실행하면 기본값인 false로 시작한다.
    public bool HasBossEncounterStartedThisSession {get; private set;} = false;

    void Awake()
    {
        // 이미 다른 instance가 존재하면 이 객체를 파괴합니다.
        if(Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        // 최초 생성된 객체를 싱글톤으로 등록한다.
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>
    /// 이번 게임 실행에서 보스 전투가 시작되었음을 기록한다.
    /// </summary>
    public void MarkBossEncounterStarted()
    {
        HasBossEncounterStartedThisSession = true;
    }
}
