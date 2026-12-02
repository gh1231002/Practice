using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "QuestData", menuName = "Scriptable Objects/QuestData")]
public class QuestData : ScriptableObject
{
    [Serializable]
    public class ChoiceData
    {
        public string ChoiceText;
        public WeaponData WeaponDate;
    }

    [Header("퀘스트 기본 정보")]
    [ReadOnly, SerializeField] string questId;
    [SerializeField] string QuestTitle;
    [TextArea(3, 5)]
    [SerializeField] string QuestScription;
    [SerializeField] QuestType Type;
    [SerializeField] MonsterType TargetMonster;
    [SerializeField] int TargetCount;
    [Header("선행 퀘스트 설정, 없으면 null")]
    [SerializeField] QuestData ParentQuest;
    [Header("NPC 정보")]
    [SerializeField] string StartNpcName;
    [SerializeField] string TargetNpcName;
    [Header("대화 스크립트")]
    [TextArea(3, 5)]
    [SerializeField] string[] StartDialogues;
    [TextArea(3, 5)]
    [SerializeField] string[] RemindDialogues;
    [TextArea(3, 5)]
    [SerializeField] string[] CompleteDialogues;
    [Header("선택지 & 보상 무기 설정")]
    [SerializeField] bool isChoiceDialogue;
    [SerializeField] int ChoiceDialogueIndex;
    [SerializeField] List<ChoiceData> Choices;


    public string QuestId => questId;
    public string questTitle => QuestTitle;
    public string qusetScription => QuestScription;
    public string startNpcName => StartNpcName;
    public string targetNpcName => TargetNpcName;
    public QuestType questType => Type;
    public MonsterType targetMonster => TargetMonster;
    public int targetCount => TargetCount;
    public string[] startDialogues => StartDialogues;
    public string[] remindDialogues => RemindDialogues;
    public string[] completeDialogues => CompleteDialogues;
    public QuestData parentQuest => ParentQuest;
    public bool ischoicedialogue => isChoiceDialogue;
    public int choiscedialogueindex => ChoiceDialogueIndex;
    public List<ChoiceData> choices => Choices;
}
