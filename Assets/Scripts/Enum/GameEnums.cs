public enum QuestType
{
    General,//일반
    Hunt,//사냥
    Collect,//수집
    Reward//보상
}

public enum MonsterType
{
    Any,
    Skeleton,
    Boss
}

public enum QuestState
{
    NotStarted,
    InProgress,
    CanComplete,
    Completed
}

public enum TalkType
{
    Start,
    Remind,
    Complete,
    Default
}

// 몬스터 상태 정의
public enum MonsterState
{
    Idle,
    Patrol,
    Chase,
    Attack,
    Hit,
    Die
}

enum TimePhase
{
    Sunrise,
    Day,
    Sunset,
    Night,
    None
}

public enum HitCheckType
{ 
    none,
    Box,
    Sphere
}

/// <summary>
/// 포탈로 이동시켜야 하는 씬 이름들을 ENUM 형태로 정의
/// </summary>
public enum SceneName
{
    Title,
    Town,
    Church,
    Boss
}

public enum BossState
{
    Idle,
    Chase,
    Attack,
    Enrage,
    Die
}

public enum BossAttackPattern
{
    leftHandAttack,
    RightHandAttack,
    SpinAttack,
    JumpAttack,
    StompAttack
}

/// <summary>
/// 공격을 맞았을 때 플레이어에게 적용할 피격 반응을 정의한다.
/// </summary>
public enum HitReactionType
{
    Normal,
    Knockback
}

/// <summary>
/// 플레이어 발소리에 사용할 바닥 재질 종류
/// </summary>
public enum PlayerFootStepType
{
    Dirt,
    Rock,
    Wood,
}