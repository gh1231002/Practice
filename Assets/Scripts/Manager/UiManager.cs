using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class UiManager : MonoBehaviour
{
    [SerializeField] GameObject InteractPanel;
    [SerializeField] GameObject DialogueUi;
    [SerializeField] GameObject ChoiceUi;
    [SerializeField] GameObject NoticePanel;
    [SerializeField] GameObject InfoPanel;
    [SerializeField] GameObject InventoryPanel;
    [SerializeField] GameObject ShopPanel;
    [SerializeField] GameObject TeleportPanel;
    [SerializeField] GameObject EnhancementPanel;
    [SerializeField] GameObject BossInfoGroup;
    [SerializeField] GameObject MainUiGroup;
    [SerializeField] GameObject EscPanel;
    
    [SerializeField] TextMeshProUGUI InteractText;
    [SerializeField] TextMeshProUGUI NpcNameText;
    [SerializeField] TextMeshProUGUI DialogueText;
    [SerializeField] TextMeshProUGUI NextText;
    [SerializeField] TextMeshProUGUI InfoText;
    [SerializeField] TextMeshProUGUI[] BtnText;
    [SerializeField] TextMeshProUGUI InfoShortCutText;
    [SerializeField] TextMeshProUGUI InventoryShortCutText;
    [SerializeField] TextMeshProUGUI ShopShortCutText;

    [SerializeField] InputActionAsset InputActions;

    [SerializeField] Button[] BtnChoice;
    [SerializeField] Button BtnResume;
    [SerializeField] Button BtnSetting;
    [SerializeField] Button BtnSave;
    [SerializeField] Button BtnEndGame;
    [SerializeField] Button BtnRetry;
    [SerializeField] Button BtnReturnToTitle;

    [SerializeField] InputActionProperty IapCursor;
    [SerializeField] InputActionProperty IapCharacterInfo;
    [SerializeField] InputActionProperty IapInventory;
    [SerializeField] InputActionProperty IapShop;
    [SerializeField] InputActionProperty IapCancel;

    [SerializeField] CanvasGroup FadeCanvasGroup;

    [Header("사망 UI")]
    [SerializeField] GameObject HUD;
    [SerializeField] GameObject Quickslot;
    [SerializeField] GameObject GameOverPanel;

    [Header("Boss Ui")]
    [SerializeField] BossHpBarUi bossHpBarUi;

    [Header("종료 확인 UI")]
    [SerializeField] ExitConfirmPanelController exitConfirmPanelController;
    [Header("설정 화면 UI")]
    [SerializeField] SettingsController settingsController;

    string InteractKey;
    string InventoryKey;
    string ShopKey;
    string CharacterInfoKey;
    string DeviceGroup = "Keyboard&Mouse";
    string[] DialoguesList;

    int DialogueIndex;

    bool isChoice;
    bool isHolding;
    bool isStatPanel;
    bool isCursorLock;
    bool isInventory;
    bool isShop;

    // 사망 UI 정리 중인지 추적하는 플래그
    // true이면 일반 UI 입력으로 인한 패널 열기 및 OnUiStateChanged(false)를 차단해
    // 플레이어 입력이 다시 활성화되는 것을 방지합니다.
    bool isDeathUI = false;

    // UI 페이드 코루틴이 진행 중인지 추적하여 중복 실행을 방지합니다.
    // LoadingSceneManager의 공통 잠금과는 별개의 상태로, UI 페이드 전용입니다.
    private bool isFadeRunning = false;

    Player_CC Player;
    QuestData CurrentQuest;
    CharacterInfoUI characterInfoUI;

    [SerializeField]List<GameObject> PanelList = new List<GameObject>();

    public event Action OffTalk;
    // true: UI 열림 (플레이어 조작 차단), false: UI 닫힘 (플레이어 조작 허용)
    public event Action<bool> OnUiStateChanged;

    public static UiManager Instance { get; private set; }

    public bool HasOpenPanel => PanelList != null && PanelList.Count > 0;

    private void Awake()
    {
        if(Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        else
        {
            Destroy(gameObject);
            return;
        }
        GameObject obj = GameObject.FindWithTag("Player");
        Player = obj.GetComponent<Player_CC>();
        characterInfoUI = FindAnyObjectByType<CharacterInfoUI>(FindObjectsInactive.Include);

        InputSystem.onActionChange += SaveDevice;
        Player.OnDialogue += StartDialoguePanel;

        // 사망 시작 이벤트 구독 (중복 구독 방지)
        if (Player != null)
        {
            Player.DeathStarted -= OnPlayerDeathStarted;
            Player.DeathStarted += OnPlayerDeathStarted;

            // 사망 애니메이션 종료 이벤트 구독 (중복 구독 방지)
            Player.DeathAnimationCompleted -= OnPlayerDeathAnimationCompleted;
            Player.DeathAnimationCompleted += OnPlayerDeathAnimationCompleted;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
        InputSystem.onActionChange -= SaveDevice;
        if(Player != null)
        {
            Player.OnDialogue -= StartDialoguePanel;
            Player.DeathStarted -= OnPlayerDeathStarted;
            Player.DeathAnimationCompleted -= OnPlayerDeathAnimationCompleted;
        }
        if (BtnRetry != null) BtnRetry.onClick.RemoveListener(RetryCurrentScene);
        if (BtnReturnToTitle != null) BtnReturnToTitle.onClick.RemoveListener(ReturnToTitleFromGameOver);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == SceneName.Title.ToString())
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            PanelList.Clear();

            // 인게임 DontDestroyOnLoad 매니저 및 플레이어 관련 객체 일괄 정리
            if (QuestManager.instance != null) Destroy(QuestManager.instance.gameObject);
            if (RewardManager.instance != null) Destroy(RewardManager.instance.gameObject);
            if (DebugManager.Instance != null) Destroy(DebugManager.Instance.gameObject);

            // MiniMapCameraManager는 UiStudio 자식이므로 부모 정리 시 함께 제거됩니다.
            UiStudio uiStudio = FindAnyObjectByType<UiStudio>(FindObjectsInactive.Include);
            if (uiStudio != null)
            {
                uiStudio.gameObject.SetActive(false);
                Destroy(uiStudio.gameObject);
            }

            Player_CC targetPlayer = Player != null
                ? Player
                : FindAnyObjectByType<Player_CC>(FindObjectsInactive.Include);
            if (targetPlayer != null)
            {
                targetPlayer.gameObject.SetActive(false);
                Destroy(targetPlayer.gameObject);
                Player = null;
            }

            Instance = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        // UI 초기화
        InteractPanel.SetActive(false);
        DialogueUi.SetActive(false);
        ChoiceUi.SetActive(false);
        NoticePanel.SetActive(false);
        InfoPanel.SetActive(false);
        InventoryPanel.SetActive(false);
        ShopPanel.SetActive(false);
        TeleportPanel.SetActive(false);
        EnhancementPanel.SetActive(false);
        BossInfoGroup.SetActive(false);
        EscPanel.SetActive(false);
        GameOverPanel.SetActive(false);
        FadeCanvasGroup.gameObject.SetActive(false);
        FadeCanvasGroup.alpha = 0f;

        // InputAction 활성화
        IapCursor.action?.Enable();
        IapCharacterInfo.action?.Enable();
        IapInventory.action?.Enable();
        IapCancel.action?.Enable();
        IapShop.action?.Enable();

        //커서잠금
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        //게임 시작시 기본 디바이스 기준으로 전체 ui 숏컷 텍스트 1회 초기화
        UpdateAllShortcutText();

        // 버튼 이벤트 연결
        BtnResume.onClick.AddListener(ResumeGameButton);
        BtnSetting.onClick.AddListener(SettingButton);
        BtnSave.onClick.AddListener(SaveButtton);
        BtnEndGame.onClick.AddListener(EndGameButton);
        if (BtnRetry != null)
        {
            BtnRetry.onClick.RemoveListener(RetryCurrentScene);
            BtnRetry.onClick.AddListener(RetryCurrentScene);
        }
        else
        {
            Debug.LogWarning("[UiManager] Inspector에서 Retry 버튼을 연결해야 합니다.", this);
        }
        if (BtnReturnToTitle != null)
        {
            BtnReturnToTitle.onClick.RemoveListener(ReturnToTitleFromGameOver);
            BtnReturnToTitle.onClick.AddListener(ReturnToTitleFromGameOver);
        }
        else
        {
            Debug.LogWarning("[UiManager] Inspector에서 Return to Title 버튼을 연결해야 합니다.", this);
        }
    }
    // 숏컷 및 디바이스 관리
    public void UpdateAllShortcutText()
    {
        ShowCharacterInfoKey();
        ShowInteractKey();
        ShowInventoryKey();
        ShowShopKey();
    }

    public void OnInteractPanel()
    {
        InteractPanel.SetActive(true);
    }

    private void ShowInteractKey()
    {
        InteractKey = InputActions.FindActionMap("Player")
            .FindAction("Interact").GetBindingDisplayString(group: DeviceGroup);

        InteractText.text = $"[{InteractKey} 상호작용]";
    }

    private void ShowCharacterInfoKey()
    {
        CharacterInfoKey = InputActions.FindActionMap("Player")
            .FindAction("CharacterInfo").GetBindingDisplayString (group: DeviceGroup);
        InfoShortCutText.text = $"[ {CharacterInfoKey} ]";
    }

    private void ShowInventoryKey()
    {
        InventoryKey = InputActions.FindActionMap("Player")
            .FindAction("Inventory").GetBindingDisplayString(group: DeviceGroup);
        InventoryShortCutText.text = $"[ {InventoryKey} ]";
    }

    private void ShowShopKey()
    {
        ShopKey = InputActions.FindActionMap("Player")
            .FindAction("Shop").GetBindingDisplayString(group: DeviceGroup);
        ShopShortCutText.text = $"[ {ShopKey} ]";
    }

    public void OffInteractPanel()
    {
        InteractPanel.SetActive(false);
    }

    public void StartDialoguePanel()
    {
        InteractPanel.SetActive(false);
        DialogueUi.SetActive(true);
    }

    public void StartDialogue(string name, string[] dialogue, QuestData quest)
    {
        CurrentQuest = quest;
        NpcNameText.text = name;
        DialoguesList = dialogue;
        NextText.text = $"[{InteractKey}] 다음으로";
        DialogueIndex = 0;
        NextDialogueText();
    }

    public void NextDialogueText()
    {
        // 다음 대화를 진행할 때 기본적으로 커서 제어 제한을 해제한다.
        // 선택지가 나타나는 경우 아래에서 다시 true로 설정한다.
        isCursorLock = false;

        if (isChoice)
        {
            StartNoticePanel("선택지를 골라야 다음으로 넘어갈 수 있습니다.");
            return;
        }

        if (DialogueIndex >= DialoguesList.Length)
        {
            EndDialogue();
            return;
        }
        DialogueText.text = DialoguesList[DialogueIndex];

        //만약 선택지가 있는 퀘스트인지 확인
        if(CurrentQuest != null && CurrentQuest.ischoicedialogue == true)
        {
            //선택지로 설정한 대화와 현재 대화가 같은지 확인
            if(CurrentQuest.choiscedialogueindex == DialogueIndex)
            {
                isChoice = true;
                ShowChoices();
                ChoiceUi.SetActive(true);
                // 선택지 UI가 활성화된 동안 OnOffCursor()가
                // 커서를 강제로 잠그거나 숨기지 못하도록 설정한다.
                isCursorLock = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
        DialogueIndex++;
    }

    private void ShowChoices()
    {
        for(int i = 0; i < CurrentQuest.choices.Count; i++)
        {
            //람다 클로저 이슈 방지용 변수 복사
            int index = i;
            //선택지 문구 반영
            BtnText[i].text = CurrentQuest.choices[i].ChoiceText;
            Button btn = BtnChoice[i];
            //기존 이벤트 제거 후 새로 클릭 이벤트 바인딩
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() =>
            {
                // 선택지 UI 종료 후 커서 제한 해제
                isCursorLock = false;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                isChoice = false;
                ChoiceUi.SetActive(false);
                RewardManager.instance.CreateWeapon(index, CurrentQuest);
                NextDialogueText();
            });
        }
    }

    private void EndDialogue()
    {
        DialogueIndex = 0;
        DialoguesList = null;
        DialogueUi.SetActive(false);
        //대화캠 종료 후 플레이어 카메라로 전환
        DialogueCamManager.Instance.EnddialogueCam();
        InteractPanel.SetActive(true);
        OffTalk?.Invoke();
    }

    public void StartNoticePanel(string info)
    {
        NoticePanel.SetActive(true);
        InfoText.text = info;
        Invoke("EndInfoPanel", 1f);
    }

    public void EndInfoPanel()
    {
        NoticePanel.SetActive(false);
    }

    private void SaveDevice(object Obj, InputActionChange Change)
    {
        //버튼이 눌리거나 조작되는 순간인지
        if (Change == InputActionChange.ActionStarted || Change == InputActionChange.ActionPerformed)
        {
            var Action = Obj as InputAction;
            //존재한다면 장치를 분석
            if (Action != null && Action.activeControl != null)
            {
                var DeviceName = Action.activeControl.device.name;
                string newDeviceGroup = DeviceGroup;

                if (DeviceName.Contains("Keyboard") || DeviceName.Contains("Mouse"))
                {
                    DeviceGroup = "Keyboard&Mouse";
                }
                else if (DeviceName.Contains("Gamepad"))
                {
                    DeviceGroup = "Gamepad";
                }
                //장치 그룹이 실제로 변경외었을 때만 ui 전체 갱신
                if(DeviceGroup != newDeviceGroup)
                {
                    DeviceGroup = newDeviceGroup;
                    UpdateAllShortcutText();
                }
            }
        }
    }

    private void Update()
    {
        // 사망 UI 모드에서는 일반 UI 입력(ESC, 인벤토리, 캐릭터 정보, 상점 등)으로
        // 새로운 패널이 열리는 것을 방지합니다.
        if (isDeathUI) return;

        OnOffCursor();
        if(IapCharacterInfo.action.WasPressedThisFrame())
        {
            ToggleCharacterInfo();
        }
        if(IapInventory.action.WasPressedThisFrame())
        {
            ToggleInventory();
        }
        if(IapShop.action.WasPressedThisFrame())
        {
            ToggleShop();
        }
        if(IapCancel.action.WasPressedThisFrame())
        {
            ExitWindow();
        }
    }

    private void OnOffCursor()
    {
        //창이 열려있다면 커서 On/Off 입력 작동안함
        if (isCursorLock == true) return;
        //키 입력 중인지 확인
        isHolding = IapCursor.action.IsPressed();

        //키 입력 중이라면
        if(isHolding)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    public void ToggleCharacterInfo()
    {
        isStatPanel = InfoPanel.activeSelf;
        //닫혀있다면 열기
        if (!isStatPanel)
        {
            InfoPanel.SetActive(true);
            PanelList.Add(InfoPanel);
            InfoPanel.transform.SetAsLastSibling();
            characterInfoUI.SettingStatPanel();
        }
        //열려있다면 닫기
        else
        {
            InfoPanel.SetActive(false);
            PanelList.Remove(InfoPanel);
        }
        RefreshCursorState();
    }
    public void ToggleInventory()
    {
        isInventory = InventoryPanel.activeSelf;
        if(!isInventory)
        {
            InventoryPanel.SetActive(true);
            PanelList.Add(InventoryPanel);
            InventoryPanel.transform.SetAsLastSibling();
        }
        else
        {
            InventoryPanel.SetActive(false);
            PanelList.Remove(InventoryPanel);
        }
        RefreshCursorState();
    }
    public void ToggleShop()
    {
        isShop = ShopPanel.activeSelf;

        if(!isShop)
        {
            ShopPanel.SetActive(true);
            PanelList.Add(ShopPanel);
            ShopPanel.transform.SetAsLastSibling();
        }
        else
        {
            ShopPanel.SetActive(false);
            PanelList.Remove(ShopPanel);
        }
        RefreshCursorState();
    }

    /// <summary>
    /// Portal 스크립트에서 텔레포트 감지 범위에 플레이어가 들어올때 창을 켜고 끔
    /// </summary>
    public void ToggleTeleportPanel(bool isOn)
    {
        if (isOn)
        {
            OpenPanel(TeleportPanel);
        }
        else
        {
            ClosePanel(TeleportPanel);
        }
    }

    /// <summary>
    /// 강화 UI 패널 열기/닫기
    /// </summary>
    public void ToggleEnhancementPanel(bool isOn)
    {
        if (EnhancementPanel != null)
        {
            if (isOn)
            {
                OpenPanel(EnhancementPanel);
            }
            else
            {
                ClosePanel(EnhancementPanel);
            }
        }
    }

    /// <summary>
    /// 지정한 UI 패널을 열고 PanelList에 등록하여 입력 차단 및 커서를 활성화합니다.
    /// </summary>
    public void OpenPanel(GameObject panel)
    {
        if (panel == null) return;

        panel.SetActive(true);
        if (!PanelList.Contains(panel))
        {
            PanelList.Add(panel);
        }
        panel.transform.SetAsLastSibling();
        RefreshCursorState();
    }

    /// <summary>
    /// 지정한 UI 패널을 닫고 PanelList에서 제거하여 상태를 갱신합니다.
    /// </summary>
    public void ClosePanel(GameObject panel)
    {
        if (panel == null) return;

        panel.SetActive(false);
        PanelList.Remove(panel);
        RefreshCursorState();
    }

    /// <summary>
    /// 보스 등장 컷신 종료쯤 호출하여 보스 HUD 키고 끔
    /// </summary>
    public void ToggleBossInfoGroup(bool isOn)
    {
        BossInfoGroup.SetActive(isOn);
    }
    public void ToggleMainUi(bool isOn)
    {
        MainUiGroup.SetActive(isOn);
    }

    /// <summary>
    /// 인게임에서 Esc 패널을 열고 PanelList에 등록합니다.
    /// 커서 활성화 및 플레이어 입력 차단이 자동으로 처리됩니다.
    /// </summary>
    private void OpenEscPanel()
    {
        if(EscPanel == null) return;
        OpenPanel(EscPanel);
        // 패널이 열려있는 동안 시간 멈춤
        Time.timeScale = 0f;
    }

    /// <summary>
    /// 돌아가기 버튼 로직
    /// </summary>
    private void ResumeGameButton()
    {
        // 멈춘 시간을 다시 되돌리고 패널을 닫는다.
        Time.timeScale = 1f;
        ClosePanel(EscPanel);
    }
    /// <summary>
    /// 설정버튼 로직
    /// </summary>
    private void SettingButton()
    {
        // 설정 컨테이너 루트를 맨 앞으로 올려 ESC 패널보다 위에 표시한다.
        if (settingsController != null)
        {
            settingsController.OpenSettingsPanel();
        }
    }
    /// <summary>
    /// 저장버튼 로직
    /// </summary>
    private void SaveButtton()
    {
        // 저장 관리자에서 현재 플레이어 상태를 수집하고 파일 기록까지 완료했는지 확인한다.
        bool saveSucceeded = SaveManager.Instance != null && SaveManager.Instance.SaveCurrentData();

        // 파일 기록 결과에 맞는 안내를 표시한다.
        StartNoticePanel(saveSucceeded ? "저장이 완료되었습니다." : "저장에 실패했습니다.");
    }
    /// <summary>
    /// 게임종료 버튼 로직
    /// </summary>
    private void EndGameButton()
    {
        OpenPanel(exitConfirmPanelController.Panel);
    }

    /// <summary>
    /// 종료 확인 패널을 닫고 페이드 효과 및 로딩 씬을 거쳐 타이틀 씬으로 이동합니다.
    /// </summary>
    public void ReturnToTitleScene()
    {
        if (exitConfirmPanelController != null)
        {
            ClosePanel(exitConfirmPanelController.Panel);
        }
        StartCoroutine(FadeOutAndLoad(SceneName.Title.ToString(), Vector3.zero, false));
    }

    private void ReturnToTitleFromGameOver()
    {
        if (LoadingSceneManager.IsTransitioning || isFadeRunning) return;

        if (BtnReturnToTitle != null) BtnReturnToTitle.interactable = false;
        GameOverPanel?.SetActive(false);
        ReturnToTitleScene();
    }
    /// <summary>
    /// 컷신 종료 시 씬의 보스 MonsterStats를 받아 UI와 연동합니다.
    /// </summary>
    public void InitBossHpUi(MonsterStats bossStats, string bossName)
    {
        if(bossHpBarUi  != null)
        {
            bossHpBarUi.BindBoss(bossStats, bossName);
        }
    }
    /// <summary>
    /// 보스 컷신 진입/종료 시 메인 UI 조절 및 플레이어 입력/커서를 제어합니다.
    /// </summary>
    public void ToggleCutsceneMode(bool isCutscene)
    {
        // 메인 ui 켜기/끄기
        ToggleMainUi(!isCutscene);

        // 컷신 진행 중일 때는 마우스 커스를 항상 숨김 및 잠금
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // 플레이어 입력 차단
        if(Player != null)
        {
            Player.SetInputState(!isCutscene);
        }
    }

    private void ExitWindow()
    {
        // List 목록에 등록된 창이 있는지 확인
        if(PanelList.Count > 0)
        {
            // 목록이 있다면 맨 마지막 창 하나만 닫고 List 목록에서 제거
            int lastIndex = PanelList.Count - 1;
            // 만약 맨 마지막 창이 Esc 패널이라면 멈췄던 시간을 다시 돌림
            if(PanelList[lastIndex] == EscPanel)
            {
                Time.timeScale = 1f;
            }

            // 설정 패널인 경우 오디오 설정값을 디스크에 저장한다.
            // OffSettingsPanel()을 호출하지 않아 ClosePanel() 중복 실행 및 재진입을 방지한다.
            var settingsController = PanelList[lastIndex].GetComponent<SettingsController>();
            if (settingsController != null)
            {
                settingsController.SaveAudioSettings();
            }

            PanelList[lastIndex].gameObject.SetActive(false);
            PanelList.RemoveAt(lastIndex);

            // 남아있는 창의 개수가 0개라면 마우스 커서를 잠그고 플레이어 조작모드로 전환
            if(PanelList.Count == 0)
            {
                RefreshCursorState();
            }
            return;
        }

        // 대화 UI 또는 선택지 UI가 열려있지 않고, 열린 패널이 없을 때만 종료 확인 패널 열기
        if ((DialogueUi != null && DialogueUi.activeSelf) || (ChoiceUi != null && ChoiceUi.activeSelf))
        {
            return;
        }

        // Esc 패널 열기
        OpenEscPanel();
    }

    /// <summary>
    /// 사망 시작 이벤트에 반응해 HUD, Quickslot, 열려 있는 Window 패널을 정리합니다.
    /// Player_CC.DeathStarted 이벤트에서 호출됩니다.
    /// </summary>
    private void OnPlayerDeathStarted()
    {
        // 사망 UI 모드 진입: 일반 UI 입력으로 인한 패널 열기 및 입력 재활성화를 차단
        isDeathUI = true;

        // HUD와 Quickslot 비활성화 (부모 그룹 비활성화로 내부 UI도 함께 숨김)
        HUD?.SetActive(false);
        Quickslot?.SetActive(false);

        // 모든 Window 패널 정리
        CloseAllPanels();

        // GameOverPanel 버튼 입력을 위해 커서 잠금 해제 및 표시
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    /// <summary>
    /// 사망 애니메이션 종료 이벤트에 반응해 GameOverPanel을 표시합니다.
    /// Player_CC.DeathAnimationCompleted 이벤트에서 호출됩니다.
    /// </summary>
    private void OnPlayerDeathAnimationCompleted()
    {
        // 이미 GameOverPanel이 표시되어 있다면 중복 표시 방지
        if (GameOverPanel != null && GameOverPanel.activeSelf) return;

        // GameOverPanel이 연결되지 않았다면 오류 없이 종료
        if (GameOverPanel == null) return;

        // 사망 애니메이션이 종료된 후 GameOverPanel을 활성화합니다.
        // 이 패널은 Overlay 그룹에 속하므로 PanelList에 추가하지 않으며,
        // OpenPanel()을 경유하지 않아 일반 UI 입력 및 커서 상태 관리에 영향을 주지 않습니다.
        GameOverPanel.SetActive(true);
    }

    /// <summary>현재 게임 씬의 진입 위치로 Retry를 요청합니다.</summary>
    public void RetryCurrentScene()
    {
        if (LoadingSceneManager.IsTransitioning || isFadeRunning || Player == null) return;

        string sceneName = SceneManager.GetActiveScene().name;
        if (string.IsNullOrWhiteSpace(sceneName) || sceneName == "Loading" || sceneName == SceneName.Title.ToString()) return;

        Vector3 position;
        Quaternion rotation;
        if (!LoadingSceneManager.TryGetRetryEntry(sceneName, out position, out rotation))
        {
            PlayerMovement movement = Player.GetComponent<PlayerMovement>();
            position = movement != null ? movement.StartPosition : Player.transform.position;
            rotation = Player.transform.rotation;
        }

        StartCoroutine(FadeAndRetry(sceneName, position, rotation));
    }

    private IEnumerator FadeAndRetry(string sceneName, Vector3 position, Quaternion rotation)
    {
        isFadeRunning = true;
        if (FadeCanvasGroup != null)
        {
            FadeCanvasGroup.gameObject.SetActive(true);
            float timer = 0f;
            const float fadeDuration = 0.3f;
            while (timer < fadeDuration)
            {
                timer += Time.unscaledDeltaTime;
                FadeCanvasGroup.alpha = Mathf.Lerp(0f, 1f, timer / fadeDuration);
                yield return null;
            }
            FadeCanvasGroup.alpha = 1f;
        }

        // GameOver UI는 DDOL이라 목적지 씬으로 넘어가기 전에 명시적으로 정리합니다.
        GameOverPanel?.SetActive(false);
        isDeathUI = false;
        PanelList.Clear();
        isHolding = false;
        isCursorLock = false;
        isStatPanel = false;
        isInventory = false;
        isShop = false;
        isChoice = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        LoadingSceneManager.LoadSceneForRetry(sceneName, position, rotation);
        isFadeRunning = false;
    }

    /// <summary>Retry 목적지에 도착한 뒤 DDOL UI의 사망 모드를 해제합니다.</summary>
    public void CompleteRetry()
    {
        isDeathUI = false;
        GameOverPanel?.SetActive(false);
        HUD?.SetActive(true);
        Quickslot?.SetActive(true);
        PanelList.Clear();
        isHolding = false;
        isCursorLock = false;
        isStatPanel = false;
        isInventory = false;
        isShop = false;
        isChoice = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        isFadeRunning = false;
    }

    /// <summary>
    /// PanelList에 등록된 모든 패널을 닫고 목록을 비웁니다.
    /// EscPanel인 경우 Time.timeScale을 복구하고, SettingsController인 경우 오디오 설정을 저장합니다.
    /// PanelList에 등록되지 않은 DialogueUi와 ChoiceUi도 함께 정리합니다.
    /// </summary>
    private void CloseAllPanels()
    {
        // PanelList에 등록된 모든 패널을 역순으로 닫음
        while (PanelList.Count > 0)
        {
            int lastIndex = PanelList.Count - 1;
            GameObject panel = PanelList[lastIndex];

            // EscPanel인 경우 멈췄던 시간을 복구
            if (panel == EscPanel)
            {
                Time.timeScale = 1f;
            }

            // SettingsController인 경우 오디오 설정값을 디스크에 저장
            var settingsController = panel.GetComponent<SettingsController>();
            if (settingsController != null)
            {
                settingsController.SaveAudioSettings();
            }

            panel.SetActive(false);
            PanelList.RemoveAt(lastIndex);
        }

        // PanelList에 등록되지 않은 DialogueUi와 ChoiceUi도 함께 닫음
        if (DialogueUi != null && DialogueUi.activeSelf)
        {
            DialogueUi.SetActive(false);
        }
        if (ChoiceUi != null && ChoiceUi.activeSelf)
        {
            ChoiceUi.SetActive(false);
        }

        // 내부 상태 플래그를 실제 UI 상태와 일치하도록 정리
        isStatPanel = false;
        isInventory = false;
        isShop = false;
        isChoice = false;
    }

    /// <summary>
    /// 열린 UI 패널 및 대화창 상태에 맞춰 마우스 커서 및 플레이어 입력 제어
    /// </summary>
    private void RefreshCursorState()
    {
        // 사망 UI 모드에서는 플레이어 입력을 재활성화하지 않음
        // OnUiStateChanged(false)가 호출되면 Player_CC의 입력이 다시 허용되므로 차단
        if (isDeathUI) return;

        // 열려있는 창이 있다면 커서 보이게, 0개라면 커서 숨기기
        bool hasOpenPanel = PanelList.Count > 0;
        isCursorLock = hasOpenPanel;
        isHolding = hasOpenPanel;

        Cursor.lockState = hasOpenPanel ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = hasOpenPanel;

        // 플레이어 조작 차단/허용 이벤트 발생
        OnUiStateChanged?.Invoke(hasOpenPanel);
    }

    public bool CurrentCursorState()
    {
        return isHolding || isCursorLock;
    }

    /// <summary>
    /// 화면을 먼저 어둡게 만든 뒤 LoadingSceneManager를 호출합니다.
    /// 이미 페이드가 진행 중이거나 다른 씬 전환이 진행 중이면 시작하지 않습니다.
    /// </summary>
    private IEnumerator FadeOutAndLoad(string nextSceneName, Vector3 pos, bool shouldTeleport = true, float fadeDuration = 0.3f)
    {
        // 이미 다른 씬 전환이 진행 중이면 추가 페이드 및 로딩을 수행하지 않습니다.
        if (LoadingSceneManager.IsTransitioning)
        {
            yield break;
        }

        // 이미 페이드 코루틴이 진행 중이면 중복 실행을 방지합니다.
        if (isFadeRunning)
        {
            yield break;
        }

        // 페이드 시작 전에 즉시 진행 상태로 표시하여 중복 호출을 차단합니다.
        isFadeRunning = true;

        try
        {
            if(FadeCanvasGroup != null)
            {
                FadeCanvasGroup.gameObject.SetActive(true);
                float timer = 0f;

                // 화면이 부드럽게 어두워짐 (씬 이동시 멈춤 현상을 가려줌)
                while(timer < fadeDuration)
                {
                    timer += Time.unscaledDeltaTime;
                    FadeCanvasGroup.alpha = Mathf.Lerp(0f, 1f, timer / fadeDuration);
                    yield return null;
                }
                FadeCanvasGroup.alpha = 1f;
            }

            // 화면이 완전히 암전되면 로딩 씬 호출
            if (shouldTeleport)
            {
                LoadingSceneManager.LoadScene(nextSceneName, pos);
            }
            else
            {
                LoadingSceneManager.LoadScene(nextSceneName);
            }
        }
        finally
        {
            // 페이드가 종료되거나 로딩 씬 호출에 실패한 경우 진행 상태를 해제합니다.
            // LoadingSceneManager.LoadScene()이 잠금 획득에 실패한 경우에도
            // 이후 다른 페이드 요청을 받을 수 있도록 상태를 초기화합니다.
            isFadeRunning = false;
        }
    }

    public void LoadSceneWithFade(string sceneName, Vector3 pos)
    {
        StartCoroutine(FadeOutAndLoad(sceneName, pos));
    }

    public void ResetFade()
    {
        if (FadeCanvasGroup != null)
        {
            FadeCanvasGroup.alpha = 0f;
            FadeCanvasGroup.gameObject.SetActive(false);
        }
    }
}
