using UnityEngine;

[CreateAssetMenu(fileName = "ItemData", menuName = "Scriptable Objects/ItemData")]
public class ItemData : ScriptableObject
{
    [Header("아이템 정보")]
    [SerializeField] string ItemName;
    [SerializeField] Sprite ItemIcon;
    [TextArea(3, 5)]
    [SerializeField] string ItemInfo;
    [SerializeField] bool IsStackable;
    // 세이브로드 시스템에서 아이템 종류를 식별하기 위한 고유 ID
    // 에디터 도구를 통해 생성하고 관리할 예정
    [ReadOnly, SerializeField] string itemId;

    public string itemName => ItemName;
    public virtual string itemInfo => ItemInfo;
    public Sprite itemIcon => ItemIcon;
    public bool isStackable => IsStackable;
    public string ItemId => itemId;

    public virtual void UseItem(Player_CC player)
    {

    }
}
