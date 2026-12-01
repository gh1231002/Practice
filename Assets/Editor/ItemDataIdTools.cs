using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class ItemDataIdTools
{
    private const string MenuRoot = "도구/아이템 데이터 ID/";

    [MenuItem(MenuRoot + "누락된 ID 생성")]
    private static void GenerateMissingIds()
    {
        List<ItemData> items = FindAllItemData();
        int generatedCount = 0;

        foreach (ItemData item in items)
        {
            if (!string.IsNullOrWhiteSpace(item.ItemId))
                continue;

            Undo.RecordObject(item, "아이템 데이터 ID 생성");
            SerializedObject serializedItem = new SerializedObject(item);
            SerializedProperty idProperty = serializedItem.FindProperty("itemId");
            if (idProperty == null)
            {
                Debug.LogError($"'{item.name}' 에셋에 직렬화된 itemId 필드가 없습니다.", item);
                continue;
            }

            idProperty.stringValue = Guid.NewGuid().ToString("N");
            serializedItem.ApplyModifiedProperties();
            EditorUtility.SetDirty(item);
            generatedCount++;
            Debug.Log($"'{item.name}' 에셋의 ID를 생성했습니다. 위치: {AssetDatabase.GetAssetPath(item)}, ID: {item.ItemId}", item);
        }

        if (generatedCount > 0)
            AssetDatabase.SaveAssets();

        Debug.Log($"아이템 데이터 ID 생성이 완료되었습니다. 생성: {generatedCount}개, 기존 ID 유지: {items.Count - generatedCount}개");
    }

    [MenuItem(MenuRoot + "누락 및 중복 ID 검사")]
    private static void CheckIds()
    {
        List<ItemData> items = FindAllItemData();
        var itemsById = new Dictionary<string, List<ItemData>>(StringComparer.Ordinal);
        int missingCount = 0;

        foreach (ItemData item in items)
        {
            string path = AssetDatabase.GetAssetPath(item);
            if (string.IsNullOrWhiteSpace(item.ItemId))
            {
                missingCount++;
                Debug.LogWarning($"ID 누락: '{item.name}' 에셋 (위치: {path})", item);
                continue;
            }

            if (!itemsById.TryGetValue(item.ItemId, out List<ItemData> matchingItems))
            {
                matchingItems = new List<ItemData>();
                itemsById.Add(item.ItemId, matchingItems);
            }

            matchingItems.Add(item);
        }

        int duplicateGroupCount = 0;
        foreach (KeyValuePair<string, List<ItemData>> entry in itemsById)
        {
            if (entry.Value.Count < 2)
                continue;

            duplicateGroupCount++;
            string locations = string.Join(", ", entry.Value.ConvertAll(item => $"'{item.name}' 에셋 (위치: {AssetDatabase.GetAssetPath(item)})"));
            Debug.LogError($"중복 ID 발견: '{entry.Key}' - {entry.Value.Count}개 에셋: {locations}");
        }

        Debug.Log($"아이템 데이터 ID 검사가 완료되었습니다. 전체: {items.Count}개, ID 누락: {missingCount}개, 중복 ID 그룹: {duplicateGroupCount}개");
    }

    private static List<ItemData> FindAllItemData()
    {
        string[] assetGuids = AssetDatabase.FindAssets("t:ItemData");
        var items = new List<ItemData>(assetGuids.Length);

        foreach (string assetGuid in assetGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(assetGuid);
            ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (item != null)
                items.Add(item);
        }

        return items;
    }
}
