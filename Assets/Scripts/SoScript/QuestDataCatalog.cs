using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// QuestData 에셋 목록을 보관하고, 고유 ID로 런타임 조회할 수 있게 합니다.
/// </summary>
[CreateAssetMenu(fileName = "QuestDataCatalog", menuName = "Scriptable Objects/QuestData Catalog")]
public sealed class QuestDataCatalog : ScriptableObject
{
    [SerializeField] private List<QuestData> quests = new List<QuestData>();

    // ID가 고유한 QuestData만 런타임 조회 대상으로 보관합니다.
    private Dictionary<string, QuestData> questsById;
    private HashSet<string> duplicateIds;
    private bool isInitialized;

    /// <summary>
    /// 에셋이 로드될 때 조회용 Dictionary를 준비합니다.
    /// </summary>
    private void OnEnable()
    {
        BuildLookup();
    }

    /// <summary>
    /// ID가 유효하고 중복되지 않는 QuestData를 반환합니다. 찾지 못하면 null을 반환합니다.
    /// </summary>
    public QuestData GetQuestById(string questId)
    {
        return TryGetQuestById(questId, out QuestData quest) ? quest : null;
    }

    /// <summary>
    /// ID에 해당하는 QuestData가 있으면 true와 함께 반환합니다.
    /// 누락되거나 중복된 ID는 조회되지 않습니다.
    /// </summary>
    public bool TryGetQuestById(string questId, out QuestData quest)
    {
        EnsureInitialized();

        quest = null;
        if (string.IsNullOrWhiteSpace(questId) || duplicateIds.Contains(questId))
            return false;

        return questsById.TryGetValue(questId, out quest);
    }

    private void EnsureInitialized()
    {
        if (!isInitialized)
            BuildLookup();
    }

    private void BuildLookup()
    {
        questsById = new Dictionary<string, QuestData>();
        duplicateIds = new HashSet<string>();

        if (quests != null)
        {
            foreach (QuestData quest in quests)
            {
                if (quest == null)
                    continue;

                string questId = quest.QuestId;
                if (string.IsNullOrWhiteSpace(questId))
                {
                    Debug.LogWarning($"ID가 없어 Catalog에 등록하지 않았습니다: '{quest.name}'", quest);
                    continue;
                }

                if (duplicateIds.Contains(questId))
                {
                    Debug.LogWarning($"중복 ID '{questId}'를 가진 '{quest.name}' 에셋은 Catalog 조회에서 제외했습니다.", quest);
                    continue;
                }

                if (questsById.TryGetValue(questId, out QuestData existingQuest))
                {
                    // 어느 에셋도 임의로 선택하지 않도록 중복이 확인된 ID 전체를 조회에서 제외합니다.
                    questsById.Remove(questId);
                    duplicateIds.Add(questId);
                    Debug.LogWarning(
                        $"중복 ID '{questId}'가 발견되어 두 에셋 모두 Catalog 조회에서 제외했습니다: " +
                        $"'{existingQuest.name}', '{quest.name}'",
                        this);
                    continue;
                }

                questsById.Add(questId, quest);
            }
        }

        isInitialized = true;
    }
}
