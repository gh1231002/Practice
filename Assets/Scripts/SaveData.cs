using UnityEngine;
using System;
using System.Collections.Generic;

/// <summary>
/// 개별 인벤토리 슬롯의 저장 상태를 나타내는 직렬화 가능 클래스
/// </summary>
[Serializable]
public class InventorySlotSaveData
{
    // 슬롯 인덱스
    public int slotIndex;
    // ItemData 고유 ID (ItemId)
    public string itemId;
    // 아이템 수량
    public int amount;
    // InventoryItemInstance의 고유 ID
    public string instanceId;
    // 무기 강화 단계
    public int enhanceLevel;
}

/// <summary>
/// 개별 퀘스트의 진행 상태를 나타내는 직렬화 가능 클래스
/// </summary>
[Serializable]
public class QuestProgressSaveData
{
    // 퀘스트 고유 ID (QuestId)
    public string questId;
    // 현재 퀘스트 상태
    public QuestState questState;
    // 현재 진행 수량
    public int currentCount;
}

/// <summary>
/// 플레이어의 스탯 저장 상태를 나타내는 직렬화 가능 클래스
/// </summary>
[Serializable]
public class PlayerStatsSaveData
{
    public float maxHp;
    public float currentHp;
    public float atkPower;
    public float playerDef;
    public float moveSpeed;
}

// 저장 파일에 기록될 데이터만 관리하는 클래스
[Serializable]
public class SaveData
{
    // 저장 슬롯을 구분하기 위한 고유 ID
    public string SaveSlotId;

    // 플레이어가 입력한 닉네임
    public string PlayerName;

    // 저장 데이터가 최초 생성된 날짜
    public string CreatedAt;

    // 마지막으로 저장된 날짜
    public string LastSavedAt;

    // 저장 데이터 구조 버전
    public int SaveVersion;

    // 저장 당시 씬 이름
    public string CurrentScene;

    // 저장 당시 플레이어 위치
    public Vector3 PlayerPos;

    // 저장 당시 플레이어 회전
    public Quaternion PlayerRot;

    // 플레이어 위치와 회전이 실제로 저장되었는지 여부
    public bool HasPlayerTransform;

    // 플레이어 스탯 저장 데이터
    public PlayerStatsSaveData playerStats;

    // 인벤토리 슬롯 저장 데이터 목록
    public List<InventorySlotSaveData> inventorySlots = new List<InventorySlotSaveData>();

    // 현재 장착 중인 무기 인스턴스의 고유 ID
    // 장착 무기가 없으면 빈 문자열로 지정
    public string EquippedWeaponInstanceId;

    // 진행 중인 퀘스트 목록
    public List<QuestProgressSaveData> activeQuests = new List<QuestProgressSaveData>();

    // 완료된 퀘스트 ID 목록
    public List<string> completedQuestIds = new List<string>();
    
}


