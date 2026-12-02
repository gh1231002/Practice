using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class QuestDataIdTools
{
    private const string MenuRoot = "도구/퀘스트 데이터 ID/";

    [MenuItem(MenuRoot + "누락된 ID 생성")]
    private static void GenerateMissingIds()
    {
        List<QuestData> quests = FindAllQuestData();
        int generatedCount = 0;

        foreach (QuestData quest in quests)
        {
            SerializedObject serializedQuest = new SerializedObject(quest);
            SerializedProperty idProperty = serializedQuest.FindProperty("questId");
            if (idProperty == null)
            {
                Debug.LogError($"'{quest.name}' 에셋에 직렬화된 questId 필드가 없습니다.", quest);
                continue;
            }

            if (!string.IsNullOrWhiteSpace(idProperty.stringValue))
                continue;

            Undo.RecordObject(quest, "퀘스트 데이터 ID 생성");
            idProperty.stringValue = Guid.NewGuid().ToString("N");
            serializedQuest.ApplyModifiedProperties();
            EditorUtility.SetDirty(quest);
            generatedCount++;
            Debug.Log($"'{quest.name}' 에셋의 ID를 생성했습니다. 위치: {AssetDatabase.GetAssetPath(quest)}, ID: {quest.QuestId}", quest);
        }

        if (generatedCount > 0)
            AssetDatabase.SaveAssets();

        Debug.Log($"퀘스트 데이터 ID 생성이 완료되었습니다. 생성: {generatedCount}개, 기존 ID 유지: {quests.Count - generatedCount}개");
    }

    [MenuItem(MenuRoot + "누락 및 중복 ID 검사")]
    private static void CheckIds()
    {
        List<QuestData> quests = FindAllQuestData();
        var questsById = new Dictionary<string, List<QuestData>>(StringComparer.Ordinal);
        int missingCount = 0;

        foreach (QuestData quest in quests)
        {
            string path = AssetDatabase.GetAssetPath(quest);
            if (string.IsNullOrWhiteSpace(quest.QuestId))
            {
                missingCount++;
                Debug.LogWarning($"ID 누락: '{quest.name}' 에셋 (위치: {path})", quest);
                continue;
            }

            if (!questsById.TryGetValue(quest.QuestId, out List<QuestData> matchingQuests))
            {
                matchingQuests = new List<QuestData>();
                questsById.Add(quest.QuestId, matchingQuests);
            }

            matchingQuests.Add(quest);
        }

        int duplicateGroupCount = 0;
        foreach (KeyValuePair<string, List<QuestData>> entry in questsById)
        {
            if (entry.Value.Count < 2)
                continue;

            duplicateGroupCount++;
            string locations = string.Join(", ", entry.Value.ConvertAll(quest => $"'{quest.name}' 에셋 (위치: {AssetDatabase.GetAssetPath(quest)})"));
            Debug.LogError($"중복 ID 발견: '{entry.Key}' - {entry.Value.Count}개 에셋: {locations}");
        }

        Debug.Log($"퀘스트 데이터 ID 검사가 완료되었습니다. 전체: {quests.Count}개, ID 누락: {missingCount}개, 중복 ID 그룹: {duplicateGroupCount}개");
    }

    [MenuItem(MenuRoot + "중복 ID 수정")]
    private static void FixDuplicateIds()
    {
        List<QuestData> quests = FindAllQuestData();
        var questsById = new Dictionary<string, List<QuestData>>(StringComparer.Ordinal);
        var usedIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (QuestData quest in quests)
        {
            if (string.IsNullOrWhiteSpace(quest.QuestId))
                continue;

            usedIds.Add(quest.QuestId);

            if (!questsById.TryGetValue(quest.QuestId, out List<QuestData> matchingQuests))
            {
                matchingQuests = new List<QuestData>();
                questsById.Add(quest.QuestId, matchingQuests);
            }

            matchingQuests.Add(quest);
        }

        int fixedCount = 0;
        int duplicateGroupCount = 0;

        foreach (KeyValuePair<string, List<QuestData>> entry in questsById)
        {
            if (entry.Value.Count < 2)
                continue;

            duplicateGroupCount++;

            // 에셋 경로 오름차순으로 정렬하여 첫 번째 에셋의 기존 ID를 유지하고 나머지 중복 에셋만 새 ID를 발급합니다.
            entry.Value.Sort((a, b) => string.Compare(AssetDatabase.GetAssetPath(a), AssetDatabase.GetAssetPath(b), StringComparison.Ordinal));

            QuestData keptQuest = entry.Value[0];
            Debug.Log($"중복 ID '{entry.Key}' 유지: '{keptQuest.name}' 에셋 (위치: {AssetDatabase.GetAssetPath(keptQuest)})", keptQuest);

            for (int i = 1; i < entry.Value.Count; i++)
            {
                QuestData duplicateQuest = entry.Value[i];
                SerializedObject serializedQuest = new SerializedObject(duplicateQuest);
                SerializedProperty idProperty = serializedQuest.FindProperty("questId");
                if (idProperty == null)
                {
                    Debug.LogError($"'{duplicateQuest.name}' 에셋에 직렬화된 questId 필드가 없습니다.", duplicateQuest);
                    continue;
                }

                string newId = CreateUniqueId(usedIds);
                Undo.RecordObject(duplicateQuest, "퀘스트 데이터 중복 ID 수정");
                idProperty.stringValue = newId;
                serializedQuest.ApplyModifiedProperties();
                EditorUtility.SetDirty(duplicateQuest);
                fixedCount++;

                Debug.Log(
                    $"중복 ID 수정: '{duplicateQuest.name}' 에셋 (위치: {AssetDatabase.GetAssetPath(duplicateQuest)}) -> 새 ID: {newId}",
                    duplicateQuest);
            }
        }

        if (fixedCount > 0)
            AssetDatabase.SaveAssets();

        Debug.Log($"퀘스트 데이터 중복 ID 수정이 완료되었습니다. 중복 그룹: {duplicateGroupCount}개, 수정된 에셋: {fixedCount}개");
    }

    private static string CreateUniqueId(HashSet<string> usedIds)
    {
        string newId;
        do
        {
            newId = Guid.NewGuid().ToString("N");
        }
        while (!usedIds.Add(newId));

        return newId;
    }

    private static List<QuestData> FindAllQuestData()
    {
        string[] assetGuids = AssetDatabase.FindAssets("t:QuestData");
        var quests = new List<QuestData>(assetGuids.Length);

        foreach (string assetGuid in assetGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(assetGuid);
            QuestData quest = AssetDatabase.LoadAssetAtPath<QuestData>(path);
            if (quest != null)
                quests.Add(quest);
        }

        return quests;
    }
}
