# Practice - 3D Action RPG

Unity 6 기반으로 제작된 1인 개발 3D 판타지 액션 RPG 포트폴리오 프로젝트입니다.  
플레이어 전투 메커니즘, 장비 인스턴스 및 무기 강화, 보스 AI 패턴 및 컷신/Retry 파이프라인, JSON 기반 세이브/로드 및 데이터 마이그레이션, AudioMixer 연동 사운드 시스템 등 RPG의 핵심 아키텍처를 구현하고 시스템 간 결합도를 낮추는 구조적 설계를 적용했습니다.

---

## 1. Project Overview

- **프로젝트 유형:** 1인 개발 3D 판타지 액션 RPG
- **개발 엔진:** Unity 6 (`6000.3.9f1`)
- **개발 언어:** C#
- **개발 형태:** 개인 포트폴리오 프로젝트
- **핵심 목표:** 
  - 단일 책임 원칙(SRP)에 기반한 플레이어 및 전투 아키텍처 분리
  - ScriptableObject 원본과 런타임 개별 인스턴스 분리를 통한 장비 상태 보존
  - 보스 AI 상태 머신 및 전술적 패턴 연계, 컷신/Retry 세션 라이프사이클 관리
  - 원자적 파일 교체(Atomic Replacement)와 ID 역참조 카탈로그를 활용한 안전한 세이브/로드
  - 씬 전환 비동기 로딩 잠금(Transition Lock) 및 오디오 페이드아웃 안정화

---

## 2. Tech Stack & Environment

| 기술 / 패키지 | 버전 / 사용 목적 |
|---|---|
| **Unity 6** | `6000.3.9f1` — 프로젝트 개발 및 테스트 환경 |
| **C#** | 객체 지향 프로그래밍, 제네릭 오브젝트 풀링, Action 기반 이벤트 드리븐 설계 |
| **Universal Render Pipeline (URP)** | `17.3.0` — 고성능 렌더링 파이프라인 및 광폭화 머터리얼 발광 효과 연출 |
| **New Input System** | `1.18.0` — Input Action 기반 키보드/마우스 입력 관리
| **Cinemachine** | `3.1.7` — 3인칭 추적 카메라, NPC 대화 카메라 및 컷신 연출 전환 제어 |
| **AI Navigation** | `2.0.10` — NavMesh 기반 몬스터/보스 이동, 동적 회피 우선순위, 유효 좌표 샘플링 |
| **Timeline & PlayableDirector** | `1.8.10` — 보스 등장 시네마틱 컷신 연출 및 Signal Receiver 전투 개시 연동 |
| **AudioMixer** | Master, BGM, SFX 그룹 분리, 선형 슬라이더값의 dB 변환 및 사운드 페이드 제어 |
| **TextMeshPro** | UI 텍스트 렌더링, 닉네임 입력 정규식 검증 및 데미지 플로팅 |
| **ScriptableObject** | 아이템, 무기, 강화, 대화, 퀘스트, 오디오 데이터의 에셋 기반 데이터 구동 설계 |

---

## 3. Core Systems

### 3-1. Player System
기존의 모놀리식 컨트롤러 구조를 단일 책임 원칙(SRP)에 따라 기능별 전문 컴포넌트로 분리하고, 상위 컨트롤러가 이를 조율하도록 설계했습니다.

```mermaid
graph TD
    Input[New Input System] --> PlayerCC[Player_CC<br/>코디네이터 & 상태 조율]
    PlayerCC --> Movement[PlayerMovement<br/>이동 / 점프 / 회피 / 앉기]
    PlayerCC --> Combat[PlayerCombat<br/>무기 장착 / 콤보 / 판정]
    PlayerCC --> Health[PlayerHealthController<br/>체력 / 방어력 / 넉백]
    PlayerCC --> Audio[PlayerAudioController<br/>발소리 / 무기 스윙 / 피격음]
    PlayerCC --> VFX[PlayerVfxManager<br/>회복 이펙트 풀링]
```

- **Player_CC:** 전체 컴포넌트의 생명주기와 전투 모드(`Tab`), 상호작용(`E`), 기능형 오브젝트 액션 등 고수준 상태를 조율하는 중앙 코디네이터 역할을 담당합니다.
- **PlayerMovement:** CharacterController 기반 수평/수직 이동, 카메라 전방향 기준 이동 벡터 계산, 지면 경사각(`SlopeLimitAngle`) 검출 및 슬라이딩 물리, 일반 점프 및 전투 백점프를 처리합니다.
- **PlayerCombat:** 무기 타입별 3D 프리팹 생성 및 소켓 연결, 연속 입력에 따른 콤보 윈도우(`CanCombo`) 제어, 좌우 마우스 동시 입력(0.08초 이내) 시 특수 공격(`WhirlWind`) 및 조기 캔슬, `Physics.OverlapBox/SphereNonAlloc`을 활용하여 반복적인 공격 판정에서 GC Allocation을 최소화합니다.
- **PlayerHealthController:** 방어력 기반 피해 감쇄 공식(`Def / (Def + 300)`), 무적 시간(`Invincible`), 피격 반응 분기(일반 경직 및 넉백 보간 코루틴), 슈퍼아머 상태, 사망 이벤트(`DeathStarted`)를 전담합니다.
- **PlayerAudioController:** 애니메이션 이벤트 기반 발소리/점프/착지 사운드를 재생하며, 바닥 콜라이더의 재질에 맞춘 효과음을 분기 출력합니다.
- **PlayerVfxManager:** Unity 내장 `IObjectPool<ParticleSystem>`을 활용하여 힐링 이펙트를 동적 생성/반납하는 메모리 친화적 구조를 갖췄습니다.

### 3-2. Inventory & Equipment System
- **에셋과 런타임 인스턴스 분리:** 정적 정의 에셋(`ItemData`, `WeaponData`)과 플레이어가 실제로 획득한 런타임 아이템(`InventoryItemInstance`)을 분리하여 개별 아이템 고유 ID(`instanceId`, Guid) 및 강화 수치를 독립 관리합니다.
- **인벤토리 슬롯 및 중첩 관리 (`PlayerInventory`):** 중첩 가능한 소모품/재료와 비중첩 장비류를 구분하며, 공간 사전 검사 후 원자적으로 슬롯 배치를 갱신합니다.
- **장비 장착 및 교체 (`EquipmentSystem`):** 무기 슬롯 클릭 시 동일 인스턴스 재클릭은 해제, 다른 무기 클릭은 즉시 교체하며 `OnWeaponEquippedChanged` 이벤트를 통해 외형 렌더러와 애니메이터 컨트롤러를 실시간 동기화합니다.

### 3-3. Weapon Enhancement System
- **대장간 전용 상호작용 (`EnhancementStation`):** 대화 UI를 거치지 않고 대장간 모루 센서 진입 시 전용 커스텀 액션(`CustomInteractAction`)을 통해 `EnhancementUi`만 단독으로 팝업합니다.
- **단계별 확률 및 비용 (`EnhancementSystem`):** ScriptableObject(`EnhancementData`) 기반으로 최대 10단계까지 강화가 가능하며, 단계별 강화석 소모 및 성공 확률을 판정합니다. 실패 시 파괴나 하락 없이 현재 단계를 유지합니다.
- **공격력 실시간 반영:** `무기 공격력 = 기본 공격력 * (1 + 강화단계 * 0.1)` 공식을 적용하여 장착 중인 무기를 강화하면 플레이어의 최종 공격력과 스탯 UI가 즉시 갱신됩니다.

### 3-4. Monster & Boss Combat System
- **일반 몬스터 AI (`MonsterAIController`, `MonsterDetect`):** NavMeshAgent 기반 순찰/추격 상태 머신으로 구성되며, 정지 상태와 이동 상태에 따라 회피 우선순위(`avoidancePriority`)를 동적으로 변경하여 몬스터 상호 간 끼임 현상을 방지합니다. 이동 불능 감지 타이머를 통해 막힌 경로를 자동 포기하고 새 좌표를 탐색합니다.
- **보스 전투 AI (`BossAIController`, `BossCombat`):**
  - **전술적 패턴 선택:** 플레이어가 보스 등 뒤에 위치할 경우 내적 연산(`Dot < -0.2f`)으로 즉시 360도 회전 공격(`SpinAttack`)을 발동하고, 원거리 이탈 시 콤보를 캔슬하고 점프 공격(`JumpAttack`)으로 빠르게 연계합니다.
  - **광폭화 페이즈 (Enrage):** 체력 50% 이하 도달 시 포효 연출과 함께 이동속도/공격력이 증가하고 쿨타임이 감소합니다. `MaterialPropertyBlock`을 통해 머터리얼 복제 없이 전신 붉은 발광 효과(`_EnrageGlowStrength`)를 연출합니다.
  - **광역 충격파 판정:** 광폭화 점프 공격 착지 시 원기둥 범위의 충격파(`ShockWave`)가 발생하며, 내려찍기 공격 시 바위 파티클 캡슐 충돌 판정(`EarthShatter`)이 추가됩니다.
- **스포너 오브젝트 풀링 (`MonsterSpawner`):** `IObjectPool<GameObject>`을 활용하여 일반 몬스터의 생성, 사망 후 회수 및 재사용을 관리하고 반복적인 객체 생성에 따른 메모리 할당과 GC 부담을
줄입니다.

### 3-5. Boss Cutscene & Retry System
- **Timeline 컷신 및 전투 구역 차단 (`BossCutsceneManager`):** 보스 구역 진입 시 Timeline이 재생되며 메인 HUD를 숨기고 컷신 모드로 전환됩니다. 연출 종료 Signal Receiver를 통해 입구 차단벽이 활성화되고 보스전이 개시됩니다.
- **진입 방향 벡터 판정 (`BossCutsceneTrigger`):** 플레이어가 보스 방 문 콜라이더를 벗어날 때 이동 방향 벡터와 문 전방 벡터의 내적(`Dot > 0`)을 계산하여, **보스 방 안쪽으로 들어갈 때만** 전투를 시작하고 밖으로 물러날 때는 트리거를 보존합니다.
- **세션 내 컷신 재생 관리 (`GameSessionManager`):**
`GameSessionManager`를 통해 동일 게임 실행 중 보스 전투 시작 이력을 유지합니다.
`BossCutsceneManager`의 Retry 대기 상태와 함께 `BossCutsceneTrigger`에서 컷신 생략 여부를 판단합니다.
이를 통해 최초 진입 이후 Retry 및 동일 세션 내 재진입 시 보스 컷신을 생략하고 전투를 시작합니다.
- **사망 및 Retry 복구 파이프라인:** 플레이어 사망 시 `DeathStarted`로 조작을 즉시 차단하고, 사망 애니메이션 종료 시점에 `GameOverPanel`을 팝업합니다. Retry 선택 시 `LoadingSceneManager`를 통해 씬을 재로드하며 장비/인벤토리/퀘스트는 보존한 채 체력과 입력만 안전하게 복구합니다.

### 3-6. Quest & Dialogue System
- **NPC 대화 및 시네머신 연동 (`QuestManager`, `DialogueCamManager`):** NPC 상호작용 시 대화 카메라로 자연스럽게 전환되며, 퀘스트 상태(완료 가능 > 발주자 리마인드 > 신규 수락 가능 > 기본 대사)에 따른 우선순위 분기를 수행합니다.
- **선택지 및 무기 보상 분기 (`RewardManager`):** 선택지 대화를 통해 원하는 무기를 보상으로 선택할 수 있으며, 보상 획득 시 관련 무기 장착 및 상점 판매 항목이 자동 해금됩니다.
- **퀘스트 목표 추적 (`QuestUi`):** 사냥(`Hunt`), 수집(`Collect`), 대화(`General`), 보상 수령(`Reward`) 등 다양한 퀘스트 타입을 실시간 추적하고 완료 조건을 충족하면 상단 알림 패널 및 추적 UI를 갱신합니다.

### 3-7. Save & Load System
- **슬롯 기반 관리 (`SaveManager`, `TitleScreenController`):** 최대 5개의 저장 슬롯을 지원하며, 닉네임 정규식 검사(영문/숫자), 신규 생성, 슬롯 교체(덮어쓰기), 슬롯 삭제 기능을 제공합니다.
- **원자적 파일 교체 (Atomic File Replacement):** 저장 중 예기치 않은 종료로 기존 데이터가 손상될 위험을 줄이기 위해 임시 파일(`.tmp`)에 완전한 JSON 데이터를 기록한 후 `File.Replace`를 통해 원자적으로 교체합니다.
- **ID 카탈로그 역참조 (`ItemDataCatalog`, `QuestDataCatalog`):** ScriptableObject의 JSON 직렬화 한계를 극복하기 위해 저장 데이터에는 고유 문자열 ID(`ItemId`, `QuestId`)만 기록하고, 로드 시 딕셔너리 조회를 통해 원본 에셋 참조를 안전하게 복원합니다.
- **저장 데이터 마이그레이션:** `SaveVersion` 필드를 관리하여 구버전(V1) 세이브 데이터를 최신(V2) 규격으로 안전하게 순차 마이그레이션합니다.
- **복원 대상:** 플레이어 위치/회전, 5종 스탯(`maxHp`, `currentHp`, `atkPower`, `playerDef`, `moveSpeed`), 인벤토리 슬롯 배치 및 강화 단계, 장착 무기 인스턴스 ID, 퀘스트 진행도 및 완료 목록.

### 3-8. Audio & Sound System
- **AudioMixer 기반 볼륨 파이프라인 (`SoundManager`, `SettingsController`):** Master, BGM, SFX 그룹별 볼륨 슬라이더(0~1)를 인간 청각 인지에 부합하는 데시벨 로그 곡선(`dB = Log10(volume) * 20`)으로 변환하여 AudioMixer에 전달하고 `PlayerPrefs`에 영구 저장합니다.
- **BGM 페이드아웃 기반 씬 전환:** 씬 이동 시 재생 중이던 BGM을 1초간 페이드아웃시킨 후 완료 콜백을 통해 비동기 로딩 씬(`Loading.unity`)을 호출함으로써 사운드가 갑자기 끊기는 현상을 방지합니다.
- **지형 재질별 발소리 판별 (`PlayerAudioController`, `FootstepSurface`):**
  - **Terrain 지형:** `TerrainData.GetAlphamaps`를 활용해 플레이어 접촉 지점의 가장 높은 가중치를 가진 TerrainLayer를 계산하여 풀, 흙, 돌 등의 발소리를 분기 재생합니다.
  - **일반 Collider:** `FootstepSurface` 컴포넌트의 `SurfaceType`을 판별하여 적합한 발소리를 재생합니다.
- **3D Spatial Audio 풀링:** 몬스터 피격음 및 공격음을 위해 동적 `AudioSource` 풀을 구축하여 3D 위치 기반 음향을 효율적으로 재생합니다.

---

## 4. Technical Challenges & Troubleshooting

### 4-1. Player_CC의 기능별 책임 분리 (SRP 리팩토링)
- **Problem:** 기존 `Player_CC.cs`가 이동, 점프, 지면 판정, 무기 장착, 콤보 공격, 피격, 방어력 연산, 효과음, 파티클 처리를 모두 담당하여 코드 길이가 방대해지고 버그 추적 및 기능 확장이 어려웠습니다.
- **Cause:** 플레이어 액터 하나에 여러 책임이 결합된 전형적인 모놀리식(Monolithic) 구조로 인해 컴포넌트 간 경계가 모호했습니다.
- **Solution:** `PlayerMovement`(이동/물리), `PlayerCombat`(무기/공격/콤보), `PlayerHealthController`(체력/피격/넉백), `PlayerAudioController`(오디오), `PlayerVfxManager`(파티클 풀링)의 5개 컴포넌트로 역할을 분리하고, `Player_CC`는 상위 상태 조율 및 이벤트 중계만 수행하도록 재설계했습니다.
- **Result:** 각 기능의 책임과 의존 관계를 분리하여 유지보수성을 높이고, 특정 시스템 변경이 다른
기능에 미치는 영향 범위를 줄였습니다.

### 4-2. 무기 인스턴스 및 강화 상태 보존
- **Problem:** ScriptableObject 기반 `WeaponData` 에셋을 공유 참조하다 보니, 강화 수치나 고유 상태를 수정하면 원본 프로젝트 에셋이 변조되거나 동일 무기를 여러 개 소지했을 때 개별 수치를 추적할 수 없었습니다.
- **Cause:** ScriptableObject는 공유 데이터 컨테이너로 런타임에 가변적인 개별 아이템 상태를 담기에 부적합했습니다.
- **Solution:** 정적 정의 에셋(`WeaponData`)과 런타임 개별 소지 객체(`InventoryItemInstance`)를 분리하고, 인스턴스마다 고유 ID(`instanceId`, Guid)와 `EnhanceLevel`을 부여했습니다. 강화 시 인스턴스의 수치를 갱신하고 `PlayerCombat`이 `CalculateWeaponAtk` 공식을 통해 실시간 공격력을 재계산하도록 설계했습니다.
- **Result:** 원본 에셋을 변경하지 않고도 개별 무기의 강화 단계를 독립적으로 관리할 수 있도록 구현했으며, 인벤토리 이동 및 세이브/로드 과정에서도 개별 아이템 상태가 유지되도록 구성했습니다.

### 4-3. 세이브 파일 안정성 및 데이터 복원 무결성
- **Problem:** 저장 도중 게임이 강제 종료되면 JSON 파일이 깨질 위험이 있었고, Unity ScriptableObject는 직렬화 시 클래스 참조가 소실되어 복원되지 않는 문제가 있었습니다.
- **Cause:** 직접 파일 덮어쓰기 시의 비원자적 I/O 구조와 ScriptableObject의 JSON 직렬화 지원 한계 때문이었습니다.
- **Solution:** 임시 파일(`.tmp`)에 JSON 데이터를 완전히 작성한 뒤 `File.Replace`를 호출하는 원자적 교체 방식을 도입했습니다. 또한 `ItemDataCatalog` 및 `QuestDataCatalog` 에셋을 구축하여 저장 시에는 고유 `itemId`/`questId` 문자열만 저장하고, 로드 시 O(1) 딕셔너리로 에셋 참조를 안전하게 복원하도록 구현했습니다. 구버전 저장을 위한 `SaveVersion` 순차 마이그레이션 파이프라인도 구축했습니다.
- **Result:** 임시 파일 작성 후 기존 파일을 교체하는 방식으로 저장 과정에서 기존 데이터가 직접
덮어써지는 위험을 줄였습니다. 또한 ID 기반 카탈로그를 통해 로드 시 필요한 ScriptableObject 참조를 복원할 수 있도록 구성했습니다.

### 4-4. Animator Controller 교체 중 구르기 상태 고착 문제
- **Problem:** 전투 모드 전환 시 들고 있는 무기 타입(검, 도끼, 비전투)에 맞춰 `RuntimeAnimatorController`를 교체하는 과정에서, 구르기 도중 컨트롤러가 변경되면 구르기 상태가 영구히 풀리지 않는 버그가 발생했습니다.
- **Cause:** 애니메이터 컨트롤러가 교체되면서 이전 컨트롤러에서 실행 중이던 구르기 애니메이션의 종료 이벤트(`EndRoll`)가 유실되어 `isRoll` 플래그가 해제되지 않았기 때문이었습니다.
- **Solution:** `Player_CC.CheckRuntimeAnimator()`에 방어 조건을 추가하여, 플레이어가 구르기 동작을 수행 중(`playerMovement.IsRoll == true`)일 때는 타깃 컨트롤러 교체를 지연시키고 동작이 완전히 끝난 후 1회 교체하도록 수정했습니다.
- **Result:** 구르기 애니메이션이 정상 종료된 후 Animator Controller가 교체되도록 개선했습니다.
비전투 → 전투 및 전투 → 비전투 양방향 전환 테스트에서 이동, 구르기, 공격 입력이 정상 작동하는 것을 확인했습니다.

### 4-5. 보스 Retry 및 Timeline 카메라/시점 고착 문제
- **Problem:** 보스전 패배 후 Retry 시 플레이어가 보스 방 밖 스폰 지점에 배치되었음에도 컷신이 재실행되거나, 보스 전투가 플레이어 진입 전에 시작되고, Timeline 평가로 인해 카메라 시점이 플레이어에게 돌아오지 않는 복합 문제가 발생했습니다.
- **Cause:** Retry와 일반 진입의 처리 흐름이 분리되지 않았고, Timeline을 마지막 프레임까지 평가한 뒤 일시정지하면서 Cinemachine Track의 카메라 제어 상태가 남았습니다. 또한 진입 트리거가 플레이어의 이동 방향을 판별하지 못했습니다.
- **Solution:** 
  1. `GameSessionManager`를 통해 세션 내 보스전 경험 여부를 기억하여 Retry 시 컷신을 자동 생략하도록 분기했습니다.
  2. Retry 시 Timeline을 평가하지 않고 대기 상태(`isRetryWaiting`)로 유지하여 Cinemachine 팔로우 카메라의 제어권을 보존했습니다.
  3. `BossCutsceneTrigger`에서 `OnTriggerExit` 시 플레이어의 이동 벡터와 문 전방 벡터의 내적(`Dot > 0`)을 계산하여 플레이어가 실제로 보스 방 안쪽으로 걸어 들어갈 때만 전투가 개시되도록 개선했습니다.
- **Result:** Retry 후 컷신 카메라가 남는 문제를 해결하고, 플레이어가 보스 방 안쪽으로 진입한
시점에만 전투가 시작되도록 개선했습니다.

### 4-6. 씬 전환 비동기 로딩 잠금 및 BGM 페이드 연계
- **Problem:** 포탈이나 UI 버튼 연타 시 비동기 씬 로딩 코루틴이 중복 실행되어 씬이 겹쳐 로드되거나, 씬 전환 시 BGM이 뚝 끊기며 로딩 화면이 나타나는 어색함이 있었습니다.
- **Cause:** 씬 로딩 진입 지점의 상호 배제 잠금 장치 부재 및 사운드 전환과의 비동기 시퀀싱 부재 때문이었습니다.
- **Solution:** `LoadingSceneManager`에 정적 소유권 기반 `lockOwnerId` 시스템을 도입하여 단일 씬 전환만 배타적으로 실행되도록 제어했습니다. 씬 로딩 시작 전 `SoundManager`의 BGM을 1초간 페이드아웃시키고 완료된 후 로딩 씬(`Loading.unity`)을 호출하도록 연계했습니다. 또한 공통 매니저 초기화를 담당하는 `Bootstrap` 씬을 중간 단계로 로드하여 인게임 매니저 의존성을 안정적으로 확보했습니다.
- **Result:** 입력 연타 시에도 씬 로딩 충돌이 발생하지 않으며, 청각적으로 자연스러운 BGM 페이드와 함께 안정적인 씬 전환이 이루어집니다.

---

## 5. Architecture & Scene Flow

본 프로젝트는 단일 씬 중심 개발이 아닌, 역할에 따라 분리된 6개의 빌드 씬과 싱글톤 라이프사이클을 통해 세션을 운영합니다.

```mermaid
sequenceDiagram
    autonumber
    actor Player as 플레이어
    participant Title as Title 씬
    participant Loading as Loading 씬 (Additive)
    participant Bootstrap as Bootstrap 씬
    participant InGame as Town / Church / Boss 씬
    participant SaveMgr as SaveManager (DDOL)

    Player->>Title: 게임 시작 (New Game / Continue)
    Title->>Loading: BGM 페이드아웃 후 비동기 로드
    Loading->>Bootstrap: 공통 매니저(DDOL) 인스턴스 초기화
    Loading->>InGame: 목적지 씬 Additive 비동기 로드
    InGame->>SaveMgr: 플레이어 스탯 / 인벤토리 / 퀘스트 복원
    Loading->>InGame: 위치/회전 텔레포트 & 페이드인 완료
    InGame->>Player: 플레이어 입력 활성화
```

### 빌드 씬 구성 및 역할
1. **Title (`Assets/Resources/Scenes/Title.unity`):** 게임의 시작 씬 (인덱스 0). 닉네임 입력, 슬롯별 세이브 데이터 관리, 오디오 설정 UI를 제공합니다.
2. **Loading (`Assets/Resources/Scenes/Loading.unity`):** 비동기 씬 로드 중간 단계. 최소 로딩 시간 및 로딩 바 애니메이션을 처리하며 Additive 방식으로 다음 씬을 중첩 로드합니다.
3. **Bootstrap (`Assets/Resources/Scenes/Bootstrap.unity`):** 게임 플레이에 필요한 핵심 매니저(UiManager, QuestManager 등)를 DontDestroyOnLoad 영역에 배치하는 공통 초기화 씬입니다.
4. **Town (`Assets/Resources/Scenes/Town.unity`):** 시작 마을 씬. NPC 대화, 퀘스트 수락, 대장간 무기 강화 상호작용, 포탈 이동을 지원합니다.
5. **Church (`Assets/Resources/Scenes/Church.unity`):** 던전 진입 전 필드 씬. 일반 몬스터(스켈레톤 등) 스폰 및 사냥 퀘스트를 수행합니다.
6. **Boss (`Assets/Resources/Scenes/Boss.unity`):** 보스 골렘과의 전투 씬. 등장 시네마틱 컷신, 보스 패턴 전투, Retry 파이프라인이 동작합니다.

### 런타임 세션과 영구 세이브 분리
- **`GameSessionManager` (런타임 세션):** DontDestroyOnLoad로 관리되지만 디스크에 저장되지 않으며, 현재 게임 실행 중 보스 전투 시작 이력(`HasBossEncounterStartedThisSession`) 등 일회성 세션 상태를 관리합니다. 게임을 재실행하면 깨끗이 초기화됩니다.
- **`SaveManager` (영구 데이터):** 플레이어의 진행도(스탯, 인벤토리, 강화 수치, 퀘스트)를 디스크(JSON)에 기록하고 관리하는 영구 저장소 역할을 담당합니다.

---

## 6. Controls

프로젝트의 New Input System에 등록된 기본 키 바인딩 기준입니다.

| 동작 | 키보드 & 마우스 |
|---|---|
| **이동** | `W` `A` `S` `D` 또는 방향키 |
| **카메라 회전** | 마우스 이동 |
| **기본 공격 (약공격)** | 마우스 왼쪽 버튼 (`LMB`) |
| **강공격 (도끼 등)** | 마우스 오른쪽 버튼 (`RMB`) |
| **특수 공격 (휠윈드)** | 마우스 양클릭 동시 입력 (`LMB + RMB`) |
| **점프** | `Space` |
| **회피 (구르기)** | `Left Shift` |
| **걷기 전환** | `Left Ctrl` |
| **웅크리기** | `C` |
| **상호작용 / 대화 진행** | `E` |
| **전투 상태 전환** | `Tab` |
| **캐릭터 정보** | `P` |
| **인벤토리** | `I` |
| **상점** | `B` |
| **퀵슬롯** | `1` `2` `3` `4` |
| **커서 표시 전환** | `Left Alt` (홀드) |
| **UI 닫기 / ESC 메뉴** | `Escape` |

---

## 7. How to Play

1. Git LFS를 설치합니다.
2. 터미널에서 Git LFS를 초기화합니다.

   ```bash
   git lfs install
   ```
3. 저장소를 로컬 환경에 클론합니다.
   ```bash
   git clone https://github.com/gh1231002/Practice.git
   ```
4. 프로젝트 폴더에서 LFS 파일을 가져옵니다.
   ```bash
   cd Practice
   git lfs pull
   ```
4. Unity Hub를 실행하고 **Unity 6000.3.9f1** 버전을 선택하여 프로젝트를 엽니다.
5. Build Settings의 첫 번째 시작 씬인 **`Assets/Resources/Scenes/Title.unity`**를 엽니다.
6. Unity 에디터의 **Play** 버튼을 누릅니다.
7. 타이틀 화면에서 아무 키나 누른 후, [새 게임]을 선택하여 닉네임을 입력하거나 [이어하기]로 기존 저장 슬롯을 불러와 플레이합니다.

---

## 8. Project Structure

핵심 스크립트가 위치한 `Assets/Scripts/` 디렉토리 구조입니다.

```text
Assets/Scripts/
├── Animation/                    # Root Motion 및 슈퍼아머 StateMachineBehaviour
├── Attributes/                   # 인스펙터 커스텀 어트리뷰트 (ReadOnly 등)
├── Enhancement/                  # 무기 강화 시스템, 강화 UI 및 모루 상호작용
│   ├── EnhancementStation.cs
│   ├── EnhancementSystem.cs
│   ├── EnhancementUi.cs
│   └── EnhanceWeaponSlotUi.cs
├── Enum/                         # 게임 공통 열거형 (퀘스트, 몬스터, 씬 이름 등)
├── Manager/                      # 핵심 싱글톤 관리자
│   ├── BossCutsceneManager.cs    # 보스 컷신 및 전투 구역 개폐
│   ├── DamageTextManager.cs      # 데미지 플로팅 텍스트
│   ├── DialogueCamManager.cs     # NPC 대화 카메라 제어
│   ├── GameSessionManager.cs     # 런타임 세션 상태 관리 (컷신 생략 플래그)
│   ├── LoadingSceneManager.cs    # 비동기 씬 로딩 잠금 및 페이드 연계
│   ├── PlayerVfxManager.cs       # 플레이어 파티클 풀링
│   ├── QuestManager.cs           # 퀘스트 수락/진행/완료 관리
│   ├── QuickSlotManager.cs       # 퀵슬롯 단축키 아이템 사용
│   ├── RewardManager.cs          # 퀘스트 보상 무기 지급
│   ├── SaveManager.cs            # JSON 세이브/로드 및 마이그레이션
│   ├── SoundManager.cs           # AudioMixer 기반 볼륨 및 3D 사운드 풀링
│   └── UiManager.cs              # 인게임 전체 UI 스택 및 팝업 제어
├── Monster/                      # 몬스터 & 보스 AI 및 전투 판정
│   ├── BossAIController.cs       # 보스 행동 패턴 및 광폭화 FSM
│   ├── BossCombat.cs             # 보스 타격 및 광폭화 충격파 판정
│   ├── MonsterAIController.cs    # 일반 몬스터 순찰/추격/회피 AI
│   ├── MonsterCombat.cs          # 몬스터 공격 히트박스
│   ├── MonsterDetect.cs          # 플레이어 감지 센서 연동
│   ├── MonsterSpawner.cs         # 오브젝트 풀 기반 몬스터 스폰
│   └── MonsterStats.cs           # 몬스터 체력, 스탯 및 피격 이벤트
├── Npc/                          # NPC 순찰, 상호작용 및 감지 센서
├── SoScript/                     # ScriptableObject 클래스 정의
│   ├── ItemData.cs               # 아이템 기본 데이터
│   ├── ItemDataCatalog.cs        # 세이브 복원용 아이템 카탈로그
│   ├── QuestData.cs              # 퀘스트 데이터
│   ├── QuestDataCatalog.cs       # 세이브 복원용 퀘스트 카탈로그
│   └── WeaponData.cs             # 무기 공격력, 히트박스, 사운드 데이터
├── Ui/                           # 개별 UI 패널 컨트롤러
│   ├── BossHpBarUi.cs            # 보스 체력 바 UI
│   ├── CharacterInfoUI.cs        # 캐릭터 스탯 정보창 UI
│   ├── InventoryUi.cs            # 인벤토리 UI
│   ├── SettingsController.cs     # 오디오 볼륨 설정 UI
│   └── TitleScreenController.cs  # 타이틀 메뉴 및 세이브 슬롯 UI
├── EquipmentSystem.cs            # 장비 장착 상태 관리
├── InventoryItemInstance.cs      # 런타임 개별 아이템 인스턴스 (ID, 강화단계)
├── PlayerAudioController.cs      # 지형 재질별 발소리 및 사운드
├── PlayerCombat.cs               # 플레이어 무기 장착, 공격, 콤보 연산
├── PlayerHealthController.cs     # 플레이어 체력, 방어력, 넉백
├── PlayerMovement.cs             # 플레이어 이동, 점프, 회피, CharacterController
├── Player_CC.cs                  # 플레이어 고수준 코디네이터
├── BossCutsceneTrigger.cs        # 보스 방 진입 방향 판별
├── SaveData.cs                   # 저장 데이터 구조
├── SceneAudioController.cs       # 씬별 BGM 설정
├── MonsterAudioController.cs     # 몬스터 전투 사운드
└── FootstepSurface.cs            # 일반 지면 재질 판별
```

---

## 9. AI-Assisted Development

본 프로젝트는 시스템 설계, 코드 분석, 디버깅 및 코드 검토 과정에서 AI 도구를 보조적으로 활용한
1인 개발 프로젝트입니다. 개발자가 최종 설계와 구현 방향을 결정하고, 실제 Unity 환경에서 동작을
검증하는 방식으로 개발을 진행했습니다.

- **시스템 아키텍처 및 데이터 흐름 설계 검토:**
  - ScriptableObject 원본 에셋과 런타임 `InventoryItemInstance` 분리 패턴 설계 시 메모리 효율성과 직렬화 구조에 대한 아키텍처 피드백을 수렴했습니다.
  - 모놀리식 `Player_CC`를 SRP 원칙에 맞추어 5개 컴포넌트로 책임 분리하는 리팩토링 과정에서 결합도 완화 구조를 설계하고 검토했습니다.
- **원인 분석 및 트러블슈팅:**
  - `RuntimeAnimatorController` 동적 교체 중 애니메이션 이벤트 유실로 발생하는 구르기 상태 고착 문제의 원인을 애니메이터 생명주기 관점에서 추적했습니다.
  - 보스전 Retry 시 발생하는 Timeline 카메라 고착 및 조기 전투 개시 문제를 해결하기 위해, 문 통과 벡터 내적 판정(`Dot > 0`)과 세션 상태 분리 아이디어를 도출했습니다.
- **코드 품질 및 안전한 패턴 구현 보조:**
  - 가비지 컬렉션을 최소화하기 위한 `OverlapNonAlloc` 버퍼 자동 확장 기법, 제네릭 `IObjectPool`, 원자적 파일 교체(`.tmp` -> `File.Replace`) 등 안정적인 C# 패턴을 구현하는 데 활용했습니다.
- **개발자 주도 검증 및 플레이 테스트:**
  - AI가 제안한 로직은 즉시 적용하지 않고 실제 Unity 인스펙터 바인딩, 컴포넌트 생명주기 타이밍(`Awake`/`Start`), 실제 인게임 플레이 테스트를 거쳐 조작감과 버그 유무를 개발자가 직접 검증하고 완성했습니다.

---

## 10. Repository

- **GitHub 저장소:** [https://github.com/gh1231002/Practice](https://github.com/gh1231002/Practice)

