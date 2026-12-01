using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ItemData 에셋 목록을 보관하고, 고유 ID로 런타임 조회할 수 있게 합니다.
/// </summary>
[CreateAssetMenu(fileName = "ItemDataCatalog", menuName = "Scriptable Objects/ItemData Catalog")]
public sealed class ItemDataCatalog : ScriptableObject
{
    [SerializeField] private List<ItemData> items = new List<ItemData>();

    // ID가 고유한 ItemData만 런타임 조회 대상으로 보관합니다.
    private Dictionary<string, ItemData> itemsById;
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
    /// ID가 유효하고 중복되지 않는 ItemData를 반환합니다. 찾지 못하면 null을 반환합니다.
    /// </summary>
    public ItemData GetItemById(string itemId)
    {
        return TryGetItemById(itemId, out ItemData item) ? item : null;
    }

    /// <summary>
    /// ID에 해당하는 ItemData가 있으면 true와 함께 반환합니다.
    /// 누락되거나 중복된 ID는 조회되지 않습니다.
    /// </summary>
    public bool TryGetItemById(string itemId, out ItemData item)
    {
        EnsureInitialized();

        item = null;
        if (string.IsNullOrWhiteSpace(itemId) || duplicateIds.Contains(itemId))
            return false;

        return itemsById.TryGetValue(itemId, out item);
    }

    private void EnsureInitialized()
    {
        if (!isInitialized)
            BuildLookup();
    }

    private void BuildLookup()
    {
        itemsById = new Dictionary<string, ItemData>();
        duplicateIds = new HashSet<string>();

        if (items != null)
        {
            foreach (ItemData item in items)
            {
                if (item == null)
                    continue;

                string itemId = item.ItemId;
                if (string.IsNullOrWhiteSpace(itemId))
                {
                    Debug.LogWarning($"ID가 없어 Catalog에 등록하지 않았습니다: '{item.name}'", item);
                    continue;
                }

                if (duplicateIds.Contains(itemId))
                {
                    Debug.LogWarning($"중복 ID '{itemId}'를 가진 '{item.name}' 에셋은 Catalog 조회에서 제외했습니다.", item);
                    continue;
                }

                if (itemsById.TryGetValue(itemId, out ItemData existingItem))
                {
                    // 어느 에셋도 임의로 선택하지 않도록 중복이 확인된 ID 전체를 조회에서 제외합니다.
                    itemsById.Remove(itemId);
                    duplicateIds.Add(itemId);
                    Debug.LogWarning(
                        $"중복 ID '{itemId}'가 발견되어 두 에셋 모두 Catalog 조회에서 제외했습니다: " +
                        $"'{existingItem.name}', '{item.name}'",
                        this);
                    continue;
                }

                itemsById.Add(itemId, item);
            }
        }

        isInitialized = true;
    }
}
