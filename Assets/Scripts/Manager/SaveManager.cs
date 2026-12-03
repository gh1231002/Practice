using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 저장 데이터를 관리하는 싱글톤 매니저
/// </summary>
public class SaveManager : MonoBehaviour
{
    [SerializeField, Min(1)] int maxSaveSlots = 5;
    [SerializeField] ItemDataCatalog itemDataCatalog;
    [SerializeField] private QuestDataCatalog questDataCatalog;
    
    // 다른 스크립트에서 접근할 수 있는 싱글톤 인스턴스
    public static SaveManager Instance {get; private set;}

    // 저장 데이터 버전
    const int CurrentSaveVersion = 2;

    // 저장 파일이 위치할 폴더
    string SaveFolderPath => Path.Combine(Application.persistentDataPath, "Saves");

    // 현재 메모리에 유지하고 있는 저장 데이터
    public SaveData CurrentData {get; private set;}
    private bool pendingInventoryRestore;
    private bool pendingQuestRestore;
    private string ExpectedRestoreSceneName => CurrentData == null || string.IsNullOrWhiteSpace(CurrentData.CurrentScene)
        ? SceneName.Town.ToString()
        : CurrentData.CurrentScene;

    // Inspector에서 설정된 최대 저장 슬롯 개수
    public int MaxSaveSlots => Mathf.Max(1, maxSaveSlots);

    void Awake()
    {
        // 이미 다른 SaveManager가 존재하면 중복 개체 제거
        if(Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
        // 저장 폴더가 없는 경우 생성
        EnsureSaveFolderExists();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "Loading" ||
            scene.name == "Bootstrap" ||
            scene.name == SceneName.Title.ToString())
        {
            return;
        }

        // 저장 데이터가 가리키는 실제 목적지 씬이 로드된 경우에만 복원을 시작합니다.
        if (CurrentData != null && scene.name != ExpectedRestoreSceneName)
        {
            return;
        }

        StartCoroutine(RestoreAfterSceneInitialization(scene));
    }

    private System.Collections.IEnumerator RestoreAfterSceneInitialization(Scene scene)
    {
        // sceneLoaded는 각 오브젝트의 Start보다 먼저 호출될 수 있어 무기 이벤트 구독까지 기다립니다.
        yield return null;
        if (!scene.IsValid() || !scene.isLoaded || scene.name == "Bootstrap" ||
            CurrentData == null ||
            scene.name != ExpectedRestoreSceneName)
        {
            yield break;
        }

        // 실제 게임 데이터가 저장된 적 없는 신규 슬롯이라면
        // 스탯, 인벤토리, 퀘스트 복원을 모두 건너뜀
        if(!CurrentData.HasPlayerTransform)
        {
            pendingInventoryRestore = false;
            pendingQuestRestore = false;
            yield break;
        }

        if (pendingInventoryRestore && PlayerInventory.Instance != null)
        {
            // 인벤토리 복원 전에 플레이어 스탯을 먼저 복원한다.
            if (RestorePlayerStatsFromLoadedData())
            {
                // 기존 인벤토리 및 장착 무기 복원
                RestoreInventoryFromLoadedData();
                pendingInventoryRestore = false;
            }
        }

        if (pendingQuestRestore)
        {
            TryRestorePendingQuests(scene);
        }
    }

    /// <summary>
    /// 저장 폴더 생성
    /// </summary>
    private void EnsureSaveFolderExists()
    {
        try
        {
            if(!Directory.Exists(SaveFolderPath))
            {
                Directory.CreateDirectory(SaveFolderPath);
            }
        }
        catch(Exception e)
        {
            Debug.LogError($"저장 폴더 생성 실패: {e.Message}");
        }
    }

    /// <summary>
    /// SaveSlotId를 기반으로 저장 파일 경로 반환
    /// </summary>
    private string GetSaveFilePath(string saveSlotId)
    {
        return Path.Combine(SaveFolderPath, $"save_{saveSlotId}.json");
    }

    public bool CreateNewSave(string playerName, string initialScene = "")
    {
        // 닉네임이 비어있는 경우 생성 거부
        if (string.IsNullOrWhiteSpace(playerName))
        {
            Debug.LogWarning("플레이어 닉네임이 비어 있습니다.");
            return false;
        }

        if (IsPlayerNameDuplicate(playerName))
        {
            Debug.LogWarning("이미 사용 중인 플레이어 닉네임입니다.");
            return false;
        }

        // 최대 저장 슬롯 개수 도달 시 신규 생성 거부
        if (!CanCreateNewSave())
        {
            Debug.LogWarning($"최대 저장 슬롯 개수({MaxSaveSlots})에 도달하여 새 저장 데이터를 생성할 수 없습니다.");
            return false;
        }

        try
        {
            EnsureSaveFolderExists();

            // 기존 파일과 충돌하지 않는 고유 ID 생성
            string saveSlotId;

            do
            {
                saveSlotId = Guid.NewGuid().ToString("N");
            }
            while (File.Exists(GetSaveFilePath(saveSlotId)));

            // 신규 저장 데이터 구성
            SaveData newData = new SaveData
            {
                SaveSlotId = saveSlotId,
                PlayerName = playerName,
                CreatedAt = DateTime.UtcNow.ToString("O"),
                LastSavedAt = DateTime.UtcNow.ToString("O"),
                SaveVersion = CurrentSaveVersion,
                CurrentScene = initialScene,
                PlayerPos = Vector3.zero,
                PlayerRot = Quaternion.identity,
                HasPlayerTransform = false
            };

            // 생성한 데이터를 파일로 저장
            if (!WriteSaveFile(newData))
            {
                return false;
            }

            // 저장 성공 후 현재 데이터 갱신
            CurrentData = newData;
            // 이전 저장 데이터의 복원 대기 상태를 초기화한다.
            pendingQuestRestore = false;
            pendingInventoryRestore = false;

            Debug.Log($"신규 저장 데이터 생성 성공: {saveSlotId}");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"신규 저장 데이터 생성 실패: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// 지정한 저장 슬롯을 새 게임 데이터로 교체한다.
    /// </summary>
    public bool ReplaceSaveData(string saveSlotId, string playerName, string initialScene = "")
    {
        if (string.IsNullOrWhiteSpace(saveSlotId) || string.IsNullOrWhiteSpace(playerName))
        {
            return false;
        }

        List<SaveData> saveDataList = GetSaveDataList();
        bool targetExists = saveDataList.Exists(data => data.SaveSlotId == saveSlotId);
        if (!targetExists)
        {
            Debug.LogWarning("교체할 저장 데이터를 찾을 수 없습니다.");
            return false;
        }

        if (IsPlayerNameDuplicate(playerName, saveSlotId))
        {
            Debug.LogWarning("이미 사용 중인 플레이어 닉네임입니다.");
            return false;
        }

        try
        {
            string now = DateTime.UtcNow.ToString("O");
            SaveData replacementData = new SaveData
            {
                SaveSlotId = saveSlotId,
                PlayerName = playerName.Trim(),
                CreatedAt = now,
                LastSavedAt = now,
                SaveVersion = CurrentSaveVersion,
                CurrentScene = initialScene,
                PlayerPos = Vector3.zero,
                PlayerRot = Quaternion.identity,
                HasPlayerTransform = false
            };

            if (!WriteSaveFile(replacementData))
            {
                return false;
            }

            CurrentData = replacementData;
            // 이전 저장 데이터의 복원 대기 상태를 초기화한다.
            pendingQuestRestore = false;
            pendingInventoryRestore = false;
            Debug.Log($"저장 데이터 교체 성공: {saveSlotId}");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"저장 데이터 교체 실패: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// 현재 씬의 플레이어 위치와 회전을 수집한 뒤 현재 저장 데이터를 파일에 기록한다.
    /// </summary>
    public bool SaveCurrentData()
    {
        if (CurrentData == null)
        {
            Debug.LogWarning("현재 저장 데이터가 존재하지 않습니다.");
            return false;
        }

        // 저장 파일을 쓰기 전에 현재 씬과 플레이어의 월드 변환을 데이터에 반영한다.
        GameObject playerObject = GameObject.FindWithTag("Player");
        if (playerObject == null)
        {
            Debug.LogWarning("저장할 플레이어를 찾을 수 없습니다.");
            return false;
        }

        CurrentData.CurrentScene = SceneManager.GetActiveScene().name;
        CurrentData.PlayerPos = playerObject.transform.position;
        CurrentData.PlayerRot = playerObject.transform.rotation;
        CurrentData.HasPlayerTransform = true;

        // 현재 플레이어의 스탯 정보를 저장 데이터에 반영한다.
        Player_CC playerController = playerObject.GetComponent<Player_CC>();
        if(playerController == null)
        {
            Debug.LogWarning("플레이어 스탯을 수집할 Player스크립트를 찾을 수 없습니다.");
            return false;
        }
        CurrentData.playerStats = playerController.GetPlayerStatsForSave();

        // 저장 파일을 쓰기 전에 현재 인벤토리 상태를 저장 데이터에 반영한다.
        PlayerInventory inventory = PlayerInventory.Instance;
        CurrentData.inventorySlots = inventory != null
            ? inventory.CaptureInventoryForSave()
            : new List<InventorySlotSaveData>();

        // 현재 장착 중인 무기의 InstanceId를 저장 데이터에 반영한다
        EquipmentSystem equipment = playerObject.GetComponent<EquipmentSystem>();
        CurrentData.EquippedWeaponInstanceId = equipment != null
            ? equipment.GetEquippedWeaponInstaceId()
            : string.Empty;

        // 현재 퀘스트 진행 상태를 저장 데이터에 반영한다.
        CollectQuestDataForSave();

        // 마지막 저장 시각과 버전을 파일 기록에 앞서 갱신한다.
        CurrentData.LastSavedAt = DateTime.UtcNow.ToString("O");
        CurrentData.SaveVersion = CurrentSaveVersion;

        return WriteSaveFile(CurrentData);
    }

    /// <summary>
    /// QuestManager의 진행 중/완료 퀘스트 정보를 CurrentData에 수집한다.
    /// QuestManager 인스턴스가 없으면 기존 퀘스트 저장 데이터를 유지한다.
    /// </summary>
    private void CollectQuestDataForSave()
    {
        if (CurrentData == null)
        {
            return;
        }

        QuestManager questManager = QuestManager.instance;
        if (questManager == null)
        {
            CurrentData.activeQuests ??= new List<QuestProgressSaveData>();
            CurrentData.completedQuestIds ??= new List<string>();
            return;
        }

        List<QuestProgressSaveData> savedActiveQuests = new List<QuestProgressSaveData>();
        if (questManager.ActiveQuestList != null)
        {
            foreach (QuestProgress progress in questManager.ActiveQuestList)
            {
                if (progress == null || progress.questData == null)
                {
                    Debug.LogWarning("[SaveManager] QuestData가 비어 있는 진행 중 퀘스트 항목을 저장에서 제외했습니다.");
                    continue;
                }

                string questId = progress.questData.QuestId;
                if (string.IsNullOrWhiteSpace(questId))
                {
                    Debug.LogWarning($"[SaveManager] QuestId가 비어 있어 진행 중 퀘스트를 저장에서 제외했습니다: '{progress.questData.name}'", progress.questData);
                    continue;
                }

                savedActiveQuests.Add(new QuestProgressSaveData
                {
                    questId = questId,
                    questState = progress.questState,
                    currentCount = progress.currentCount
                });
            }
        }

        List<string> savedCompletedQuestIds = new List<string>();
        if (questManager.CompletedQuestList != null)
        {
            foreach (QuestData questData in questManager.CompletedQuestList)
            {
                if (questData == null)
                {
                    Debug.LogWarning("[SaveManager] null인 완료 퀘스트 항목을 저장에서 제외했습니다.");
                    continue;
                }

                string questId = questData.QuestId;
                if (string.IsNullOrWhiteSpace(questId))
                {
                    Debug.LogWarning($"[SaveManager] QuestId가 비어 있어 완료 퀘스트를 저장에서 제외했습니다: '{questData.name}'", questData);
                    continue;
                }

                savedCompletedQuestIds.Add(questId);
            }
        }

        CurrentData.activeQuests = savedActiveQuests;
        CurrentData.completedQuestIds = savedCompletedQuestIds;
    }

    /// <summary>
    /// 저장 데이터를 JSON 파일로 기록
    /// </summary>
    private bool WriteSaveFile(SaveData data)
    {
        if (data == null)
        {
            Debug.LogWarning("유효하지 않은 저장 데이터입니다.");
            return false;
        }

        if (data.SaveVersion > CurrentSaveVersion)
        {
            Debug.LogWarning($"현재 게임 버전({CurrentSaveVersion})보다 높은 저장 데이터({data.SaveVersion})는 기록할 수 없습니다.");
            return false;
        }

        data.SaveVersion = CurrentSaveVersion;

        if (!IsValidSaveData(data))
        {
            Debug.LogWarning("유효하지 않은 저장 데이터입니다.");
            return false;
        }

        try
        {
            EnsureSaveFolderExists();

            string filePath = GetSaveFilePath(data.SaveSlotId);
            string tempPath = filePath + ".tmp";

            // Unity JsonUtility를 이용해 JSON 변환
            string json = JsonUtility.ToJson(data, true);

            // 임시 파일에 먼저 기록
            File.WriteAllText(tempPath, json);

            // 임시 파일 기록 완료 후 기존 파일을 교체하거나 신규 파일 이동
            if (File.Exists(filePath))
            {
                File.Replace(tempPath, filePath, null);
            }
            else
            {
                File.Move(tempPath, filePath);
            }

            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"저장 파일 기록 실패: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// 지정한 저장 슬롯의 데이터 불러오기
    /// </summary>
    public bool LoadSaveData(string saveSlotId)
    {
        if (string.IsNullOrWhiteSpace(saveSlotId))
        {
            return false;
        }

        try
        {
            string filePath = GetSaveFilePath(saveSlotId);

            if (!File.Exists(filePath))
            {
                Debug.LogWarning("해당 저장 파일이 존재하지 않습니다.");
                return false;
            }

            string json = File.ReadAllText(filePath);
            SaveData loadedData = JsonUtility.FromJson<SaveData>(json);

            if (loadedData == null)
            {
                Debug.LogWarning("저장 데이터가 손상되었거나 유효하지 않습니다.");
                return false;
            }

            // 현재 게임 버전보다 높은 미래 버전의 저장 데이터는 로드를 거부하고 원본 파일을 유지한다.
            if (loadedData.SaveVersion > CurrentSaveVersion)
            {
                Debug.LogWarning($"현재 게임 버전({CurrentSaveVersion})보다 높은 저장 데이터 버전({loadedData.SaveVersion})은 불러올 수 없습니다: {saveSlotId}");
                return false;
            }

            if (loadedData.SaveVersion <= 0)
            {
                Debug.LogWarning($"지원하지 않는 저장 데이터 버전입니다({loadedData.SaveVersion}): {saveSlotId}");
                return false;
            }

            // 구버전 저장 데이터는 현재 버전으로 순차 마이그레이션한다.
            if (loadedData.SaveVersion < CurrentSaveVersion)
            {
                if (!MigrateSaveData(loadedData))
                {
                    Debug.LogWarning($"저장 데이터 마이그레이션에 실패했습니다: {saveSlotId}");
                    return false;
                }
            }

            // 마이그레이션 완료 후 최종 데이터 유효성 및 버전 일치 여부 검증
            if (!IsValidSaveData(loadedData) || loadedData.SaveVersion != CurrentSaveVersion)
            {
                Debug.LogWarning("저장 데이터가 손상되었거나 유효하지 않습니다.");
                return false;
            }

            // 파일 이름과 데이터 내부 ID가 일치하는지 확인
            if (loadedData.SaveSlotId != saveSlotId)
            {
                Debug.LogWarning("저장 파일 ID가 일치하지 않습니다.");
                return false;
            }

            // 누락된 퀘스트 리스트 필드를 방어 초기화한다.
            loadedData.activeQuests ??= new List<QuestProgressSaveData>();
            loadedData.completedQuestIds ??= new List<string>();

            CurrentData = loadedData;
            // 이어하기 대상 씬에서 PlayerInventory와 QuestManager가 준비된 뒤 각각 독립적으로 복원한다.
            pendingInventoryRestore = true;
            pendingQuestRestore = true;

            Debug.Log($"저장 데이터 불러오기 성공: {saveSlotId}");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"저장 데이터 불러오기 실패: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// 저장된 플레이어 스탯을 플레이어에게 복원한다.
    /// </summary>
    /// <returns></returns>
    private bool RestorePlayerStatsFromLoadedData()
    {
        if(CurrentData == null) return false;

        // 기존 저장 데이터에 스탯 정보가 없다면
        // Inspector 초기값을 유지하고 스탯 복원만 건너뛴다.
        if(CurrentData.playerStats == null) return true;

        GameObject playerObject = GameObject.FindWithTag("Player");

        if(playerObject == null)
        {
            Debug.LogWarning("플레이어 스탯 복원할 플레이어를 찾을 수 없습니다.");
            return false;
        }
        Player_CC playerController = playerObject.GetComponent<Player_CC>();
        if (playerController == null)
        {
            Debug.LogWarning("플레이어의 Player_CC 컴포넌트를 찾을 수 없습니다.");
            return false;
        }

        playerController.RestorePlayerStats(CurrentData.playerStats);

        return true;
    }

    /// <summary>
    /// 현재 CurrentData의 인벤토리 데이터를 PlayerInventory에 복원합니다.
    /// ItemDataCatalog 에셋을 로드하여 고유 ID 기반으로 아이템을 매칭합니다.
    /// </summary>
    private void RestoreInventoryFromLoadedData()
    {
        if (CurrentData == null) return;

        PlayerInventory inventory = PlayerInventory.Instance;
        if (inventory == null)
        {
            // 인벤토리가 아직 생성되지 않았거나 씬에 없을 경우 (예: 타이틀 씬 등) 
            // 씬 로드 후 인벤토리 초기화 시점에 복원할 수 있도록 대기하거나 건너뜁니다.
            return;
        }

        // ItemDataCatalog 에셋 로드 (Resources 폴더 또는 지정된 경로)
        // 여기서는 Resources/ItemDataCatalog 또는 Resources 폴더 내의 ItemDataCatalog를 로드하거나,
        // 혹은 직접 에셋 경로로부터 로드합니다. 프로젝트 내에 ItemDataCatalog 에셋이 SoData에 있으므로 
        // 런타임 조회를 위해 Resources에 두거나 에셋 경로로 로드합니다.
        ItemDataCatalog catalog = itemDataCatalog;
        if (catalog == null)
        {
            catalog = Resources.Load<ItemDataCatalog>("ItemDataCatalog");
        }
        if (catalog == null)
        {
            catalog = Resources.Load<ItemDataCatalog>("SoData/ItemDataCatalog");
        }

#if UNITY_EDITOR
        if (catalog == null)
        {
            // 에디터에서는 Resources 외부에 있는 Catalog도 찾아 복원할 수 있도록 보완한다.
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:ItemDataCatalog");
            if (guids.Length > 0)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemDataCatalog>(path);
            }
        }
#endif

        if (catalog == null)
        {
            // 프로젝트 내 모든 ItemDataCatalog 검색 시도 (Unity 런타임에서는 Resources 외에 직접 참조가 어려우므로 
            // Resources 폴더 경로 검토 필요)
            Debug.LogWarning("[SaveManager] ItemDataCatalog를 Resources 폴더에서 찾을 수 없습니다. 인벤토리 복원을 수행할 수 없습니다.");
            inventory.RestoreInventoryFromSave(null, null);
            return;
        }

        inventory.RestoreInventoryFromSave(CurrentData.inventorySlots, catalog);
        // 인벤토리 복원 후 장착 상태 복원
        RestoreEquippedWeaponFromLoadedData(inventory);

    }

    /// <summary>
    /// 저장된 무기 InstanceId를 이용해 장착 상태를 복원한다
    /// 인벤토리 복원 완료된 후 호출
    /// </summary>
    /// <param name="inventory"></param>
    private void RestoreEquippedWeaponFromLoadedData(PlayerInventory inventory)
    {
        EquipmentSystem equipment = inventory.GetComponent<EquipmentSystem>();

        if(equipment == null)
        {
            Debug.LogWarning("[SaveManager] EquipmentSystem을 찾을 수 없습니다.");
            return;
        }
        string savedInstanceId = CurrentData.EquippedWeaponInstanceId;
        // 저장된 장착 무기가 없는 경우 장착 해제 상태로 복원
        if(string.IsNullOrEmpty(savedInstanceId))
        {
            equipment.RestoreEquippedWeapon(null);
            return;
        }

        // 복원된 인벤토리에서 저장된 InstacneId를 가진 아이템을 찾는다
        for (int i = 0; i < inventory.GetMaxCapacity(); i++)
        {
            var slot = inventory.Getslot(i);

            if (slot == null || slot.IsEmpty || slot.ItemInstance == null)
                continue;

            if (slot.ItemInstance.InstanceId == savedInstanceId)
            {
                equipment.RestoreEquippedWeapon(slot.ItemInstance);
                return;
            }
        }

        // 저장된 InstanceId가 인벤토리에 존재하지 않는 경우
        Debug.LogWarning("[SaveManager] 저장된 장착 무기 InstanceId를 인벤토리에서 찾을 수 없습니다.");

        equipment.RestoreEquippedWeapon(null);
    }

    /// <summary>
    /// 대기 중인 퀘스트 복원이 있고 대상 씬, QuestManager, QuestDataCatalog가 준비되었다면 복원을 실행한다.
    /// 준비되지 않은 경우 pendingQuestRestore를 유지하여 다음 적절한 시점에 재시도할 수 있게 한다.
    /// </summary>
    public void TryRestorePendingQuests(Scene targetScene)
    {
        if (!pendingQuestRestore || CurrentData == null)
        {
            return;
        }

        if (!targetScene.IsValid() || !targetScene.isLoaded)
        {
            return;
        }

        if (targetScene.name == "Loading" || targetScene.name == SceneName.Title.ToString())
        {
            return;
        }

        if (targetScene.name != ExpectedRestoreSceneName)
        {
            return;
        }

        QuestManager questManager = QuestManager.instance;
        if (questManager == null)
        {
            return;
        }

        QuestDataCatalog catalog = ResolveQuestDataCatalog();
        if (catalog == null)
        {
            Debug.LogWarning("[SaveManager] QuestDataCatalog를 찾을 수 없어 퀘스트 복원을 대기 상태로 유지합니다.");
            return;
        }

        questManager.RestoreQuestsFromSave(
            CurrentData.activeQuests,
            CurrentData.completedQuestIds,
            catalog);
        pendingQuestRestore = false;
    }

    private QuestDataCatalog ResolveQuestDataCatalog()
    {
        QuestDataCatalog catalog = questDataCatalog;
        if (catalog == null)
        {
            catalog = Resources.Load<QuestDataCatalog>("QuestDataCatalog");
        }
        if (catalog == null)
        {
            catalog = Resources.Load<QuestDataCatalog>("SoData/QuestDataCatalog");
        }

#if UNITY_EDITOR
        if (catalog == null)
        {
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:QuestDataCatalog");
            if (guids.Length > 0)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<QuestDataCatalog>(path);
            }
        }
#endif

        return catalog;
    }

    /// <summary>
    /// 가장 최근에 저장된 데이터 불러오기
    /// </summary>
    public bool LoadLatestSave()
    {
        List<SaveData> saveDataList = GetSaveDataList();

        if (saveDataList.Count == 0)
        {
            Debug.LogWarning("불러올 저장 데이터가 없습니다.");
            return false;
        }

        // 마지막 저장 날짜 기준으로 최신 데이터 선택
        SaveData latestData = saveDataList[0];

        for (int i = 1; i < saveDataList.Count; i++)
        {
            if (DateTime.TryParse(
                    saveDataList[i].LastSavedAt,
                    out DateTime currentDate) &&
                DateTime.TryParse(
                    latestData.LastSavedAt,
                    out DateTime latestDate))
            {
                if (currentDate > latestDate)
                {
                    latestData = saveDataList[i];
                }
            }
        }

        return LoadSaveData(latestData.SaveSlotId);
    }

     /// <summary>
     /// 저장 데이터 목록 반환
     /// </summary>
    public List<SaveData> GetSaveDataList()
    {
        List<SaveData> saveDataList = new List<SaveData>();

        try
        {
            EnsureSaveFolderExists();

            string[] filePaths = Directory.GetFiles(SaveFolderPath, "save_*.json");

            foreach (string filePath in filePaths)
            {
                try
                {
                    string json = File.ReadAllText(filePath);
                    SaveData data = JsonUtility.FromJson<SaveData>(json);

                    if (IsValidSaveData(data))
                    {
                        // 파일명과 데이터 내부 ID 일치 여부도 확인
                        string expectedPath = GetSaveFilePath(data.SaveSlotId);

                        if (Path.GetFullPath(filePath) ==
                            Path.GetFullPath(expectedPath))
                        {
                            saveDataList.Add(data);
                        }
                    }
                }
                catch (Exception e)
                {
                    // 개별 파일 오류가 다른 저장 데이터 조회에 영향을 주지 않도록 처리
                    Debug.LogWarning(
                        $"저장 파일 조회 실패: {Path.GetFileName(filePath)} - {e.Message}");
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"저장 데이터 목록 조회 실패: {e.Message}");
        }

        // 마지막 저장 날짜 기준 내림차순(최신순) 정렬
        saveDataList.Sort(CompareByLastSavedDescending);

        return saveDataList;
    }

    /// <summary>
    /// 현재 유효한 저장 데이터 개수 반환
    /// </summary>
    public int GetSaveCount()
    {
        return GetSaveDataList().Count;
    }

    /// <summary>
    /// 최대 저장 슬롯 제한 기준으로 신규 저장 데이터 생성 가능 여부 반환
    /// </summary>
    public bool CanCreateNewSave()
    {
        return GetSaveCount() < MaxSaveSlots;
    }

    /// <summary>
    /// 기존 저장 데이터 중 동일한 플레이어 닉네임 존재 여부 확인 (대소문자 구분 없음)
    /// </summary>
    public bool IsPlayerNameDuplicate(string playerName, string exceptSaveSlotId = null)
    {
        if (string.IsNullOrWhiteSpace(playerName))
        {
            return false;
        }

        string trimmedName = playerName.Trim();
        List<SaveData> saveDataList = GetSaveDataList();

        for (int i = 0; i < saveDataList.Count; i++)
        {
            if (saveDataList[i].SaveSlotId == exceptSaveSlotId)
            {
                continue;
            }

            if (string.Equals(
                    saveDataList[i].PlayerName?.Trim(),
                    trimmedName,
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 저장 데이터를 마지막 저장 시각 기준 최신순으로 정렬하기 위한 비교자
    /// </summary>
    private static int CompareByLastSavedDescending(SaveData a, SaveData b)
    {
        bool hasDateA = DateTime.TryParse(
            a.LastSavedAt,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out DateTime dateA);
        bool hasDateB = DateTime.TryParse(
            b.LastSavedAt,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out DateTime dateB);

        if (hasDateA && hasDateB)
        {
            return dateB.CompareTo(dateA);
        }

        if (hasDateA != hasDateB)
        {
            return hasDateB.CompareTo(hasDateA);
        }

        return string.CompareOrdinal(b.LastSavedAt, a.LastSavedAt);
    }

    /// <summary>
    /// 저장 데이터 존재 여부 확인
    /// </summary>
    public bool HasAnySaveData()
    {
        return GetSaveDataList().Count > 0;
    }

    /// <summary>
    /// 지정한 저장 데이터 삭제
    /// </summary>
    public bool DeleteSaveData(string saveSlotId)
    {
        if (string.IsNullOrWhiteSpace(saveSlotId))
        {
            return false;
        }

        try
        {
            string filePath = GetSaveFilePath(saveSlotId);

            if (!File.Exists(filePath))
            {
                Debug.LogWarning("삭제할 저장 파일이 존재하지 않습니다.");
                return false;
            }

            File.Delete(filePath);

            // 현재 사용 중인 데이터가 삭제된 경우 메모리에서도 초기화
            if (CurrentData != null && CurrentData.SaveSlotId == saveSlotId)
            {
                CurrentData = null;
                pendingQuestRestore = false;
            }

            Debug.Log($"저장 데이터 삭제 성공: {saveSlotId}");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"저장 데이터 삭제 실패: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// 구버전 저장 데이터를 현재 버전으로 순차 마이그레이션한다.
    /// </summary>
    private bool MigrateSaveData(SaveData data)
    {
        if (data == null)
        {
            return false;
        }

        if (data.SaveVersion > CurrentSaveVersion)
        {
            Debug.LogWarning($"현재 게임 버전({CurrentSaveVersion})보다 높은 저장 데이터 버전({data.SaveVersion})은 마이그레이션할 수 없습니다.");
            return false;
        }

        if (data.SaveVersion <= 0)
        {
            Debug.LogWarning($"지원하지 않는 저장 데이터 버전입니다: {data.SaveVersion}");
            return false;
        }

        if (data.SaveVersion == CurrentSaveVersion)
        {
            return true;
        }

        while (data.SaveVersion < CurrentSaveVersion)
        {
            switch (data.SaveVersion)
            {
                case 1:
                    if (!MigrateV1ToV2(data))
                    {
                        return false;
                    }
                    break;

                default:
                    Debug.LogWarning($"지원하지 않는 저장 데이터 버전입니다: {data.SaveVersion}");
                    return false;
            }
        }

        return data.SaveVersion == CurrentSaveVersion;
    }

    /// <summary>
    /// V1 저장 데이터를 V2 저장 데이터로 변환한다.
    /// 기존 퀘스트 데이터와 기타 플레이어/인벤토리 데이터는 보존한다.
    /// </summary>
    private bool MigrateV1ToV2(SaveData data)
    {
        if (data == null)
        {
            return false;
        }

        data.activeQuests ??= new List<QuestProgressSaveData>();
        data.completedQuestIds ??= new List<string>();

        data.SaveVersion = 2;
        return true;
    }

    /// <summary>
    /// 저장 데이터 기본 검증 (구조적 유효성 및 지원 가능한 버전 확인)
    /// </summary>
    private bool IsValidSaveData(SaveData data)
    {
        return IsValidSaveDataStructure(data) && IsSupportedSaveVersion(data.SaveVersion);
    }

    /// <summary>
    /// 저장 데이터의 필수 필드와 날짜 형식 등 구조적 유효성을 검사한다.
    /// </summary>
    private bool IsValidSaveDataStructure(SaveData data)
    {
        if (data == null)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(data.SaveSlotId) ||
            string.IsNullOrWhiteSpace(data.PlayerName) ||
            string.IsNullOrWhiteSpace(data.CreatedAt) ||
            string.IsNullOrWhiteSpace(data.LastSavedAt))
        {
            return false;
        }

        // 날짜 문자열이 정상적으로 파싱되는지 확인
        if (!DateTime.TryParse(data.CreatedAt, out _) ||
            !DateTime.TryParse(data.LastSavedAt, out _))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// 현재 게임에서 지원 가능한 저장 데이터 버전인지 확인한다.
    /// </summary>
    private bool IsSupportedSaveVersion(int saveVersion)
    {
        return saveVersion > 0 && saveVersion <= CurrentSaveVersion;
    }
}
