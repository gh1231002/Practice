using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LoadingSceneManager : MonoBehaviour
{
    // �ܺο��� �� �̸��� ���޹޾� �����ϴ� static ����
    // static���� �����Ͽ� ���� ����Ǿ �����Ͱ� �޸𸮿� �����˴ϴ�.
    private static string NextSceneName;

    static Vector3 targetPos;
    // �� ��ȯ �� ���� ��ǥ�� �ڷ���Ʈ���� ����
    static bool shouldTeleport;
    static Quaternion targetRotation;
    static bool shouldApplyRotation;

    [Header("UI ����")]
    [SerializeField] TextMeshProUGUI LoadingText;
    [SerializeField] Slider LoadingBar;
    [SerializeField] CanvasGroup loadingCavasGroup;

    [Header("����")]
    [SerializeField, Tooltip("�ּ� �ε� ���� �ð�")] float minLoadingTime = 1.0f;
    [SerializeField, Tooltip("�������� �������� �ӵ�")] float fillSpeed = 1.0f;


    private void Start()
    {
        // ���������� ��ǥ �� �̸��� �ԷµǾ����� Ȯ�� �� �ڷ�ƾ ����
        if(!string.IsNullOrEmpty(NextSceneName))
        {
            StartCoroutine(LoadSceneAsync());
        }
    }
    /// <summary>
    /// �ܺ� ��ũ��Ʈ���� ȣ���Ͽ� �ε� ���� �����ϴ� �Լ� (���� ��ǥ�� �ڷ���Ʈ)
    /// </summary>
    /// <param name="sceneName"></param>
    /// <param name="pos"></param>
    public static void LoadScene(string sceneName, Vector3 pos)
    {
        NextSceneName = sceneName;
        targetPos = pos;
        shouldTeleport = true;
        shouldApplyRotation = false;
        SceneManager.LoadSceneAsync("Loading");
    }

    /// <summary>
    /// 저장 데이터를 이어할 때 대상 씬과 플레이어의 위치·회전을 지정해 씬을 전환한다.
    /// </summary>
    public static void LoadScene(string sceneName, Vector3 pos, Quaternion rotation)
    {
        NextSceneName = sceneName;
        targetPos = pos;
        targetRotation = rotation;
        shouldTeleport = true;
        shouldApplyRotation = true;
        SceneManager.LoadSceneAsync("Loading");
    }

    /// <summary>
    /// �ܺ� ��ũ��Ʈ���� ȣ���Ͽ� �ε� ���� �����ϴ� �Լ� (�ڷ���Ʈ ���� �� �⺻ ��ġ ���)
    /// </summary>
    /// <param name="sceneName"></param>
    public static void LoadScene(string sceneName)
    {
        NextSceneName = sceneName;
        targetPos = Vector3.zero;
        shouldTeleport = false;
        shouldApplyRotation = false;
        SceneManager.LoadSceneAsync("Loading");
    }

    /// <summary>
    /// SceneName ���������� �ε� ���� �����ϴ� �Լ� (�ڷ���Ʈ ���� �� �⺻ ��ġ ���)
    /// </summary>
    public static void LoadScene(SceneName sceneName)
    {
        LoadScene(sceneName.ToString());
    }

    /// <summary>
    /// �� ��ȯ
    /// </summary>
    /// <param name="targetScene"></param>
    /// <returns></returns>
    private IEnumerator LoadSceneAsync()
    {
        // UI�� ���� �ִ� �г��� �ż� �ε�ȭ���� ���̰� ����ϴ�.
        if(UiManager.Instance != null)
        {
            UiManager.Instance.ResetFade();
        }

        if(LoadingBar != null)
        {
            LoadingBar.value = 0f;
        }

        // �ؽ�Ʈ �ʱ�ȭ
        string baseText = "LOADING";
        int dotCount = 1;
        float textTimer = 0f;
        if(LoadingText != null)
        {
            LoadingText.text = baseText + ".";
        }

        // ���ſ� �� �񵿱� �ε��� �ѱ� ��
        // 0% ������ �ε� �� UI�� ȭ�鿡 ���� �׷������� 1������ ���
        yield return new WaitForEndOfFrame();
        yield return null;

        // ���� ���� Additive(��ø) ���� �񵿱� �ε� ����
        // �ε� ���� �ı����� �ʰ� ��ġ�� ���·� ���� ���� �ҷ��ɴϴ�.
        AsyncOperation op = SceneManager.LoadSceneAsync(NextSceneName, LoadSceneMode.Additive);

        // �� �ε��� 100% ������ �ٷ� ȭ���� ��ü���� �ʵ��� �ڵ� Ȱ��ȭ ����
        op.allowSceneActivation = false;

        float timer = 0.0f;
        float displayProgress = 0.0f;

        // �ּ� �ε� �ð� �� �񵿱� ������ ���� ���
        while(displayProgress < 1.0f || timer < minLoadingTime)
        {
            yield return null;
            // �Ͻ����� ������ ���� �ʴ� DeltaTime ����
            // ������ ��� �߻� �� dt ��ġ�� Ƣ�� �������� �����̵��ϴ� �� ����
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
            float realDt = Time.unscaledDeltaTime;
            timer += realDt;

            // �ؽ�Ʈ �ִϸ��̼�Ÿ�̸�
            textTimer += realDt;
            if (textTimer >= 0.3f)
            {
                textTimer = 0f;
                dotCount = (dotCount % 3) + 1;
                if (LoadingText != null)
                {
                    LoadingText.text = baseText + new string('.', dotCount);
                }
            }

            // allowSceneActivation�� false�� �� op.progress�� 0.0 ~ 0.9 ������ ����մϴ�.
            // �̸� 0.0 ~ 1.0(100%) ������ ������ ����ȭ �����մϴ�.
            float realProgress = Mathf.Clamp01(op.progress / 0.9f);

            // �ּ� �ð��� �������� �� �����
            float timerProgress = Mathf.Clamp01(timer / minLoadingTime);

            // ��ǥ ����� : �ε��� ���� Ÿ�̸� ������� ���ְ�,
            // ���� �ε��� �ʾ����� ���� �ε� ������� ���缭 ����ϵ��� ó��
            float targetProgress = Mathf.Min(realProgress, timerProgress);

            // MoveTowards�� ���� �����Ӹ��� ���� ���� �̲������� ������ ä���
            displayProgress = Mathf.MoveTowards(displayProgress, targetProgress, dt * fillSpeed);

            if(LoadingBar != null)
            {
                LoadingBar.value = displayProgress;
            }

            // ���� �� �ε� �Ϸ��̰� �ּ� �ε� �ð��� �����Ǹ� ���� Ż��
            if(op.progress >= 0.9f && timer >= minLoadingTime && displayProgress >= 0.99f)
            {
                if(LoadingBar != null)
                {
                    LoadingBar.value = 1.0f;
                }
                break;
            }
        }

        // ���� �� ����
        op.allowSceneActivation = true;

        // ���� ���� �޸� �ε尡 ������ �������� ������ ���
        while(!op.isDone)
        {
            yield return null;
        }
        
        bool isTitleScene = NextSceneName == SceneName.Title.ToString();

        // Ÿ��Ʋ ���� �ƴ� ���� �÷��̾� ��ġ �̵� �� �Է� ���� ��� Ž��
        GameObject playerobj = isTitleScene ? null : GameObject.FindWithTag("Player");
        Player_CC player = null;

        if(playerobj != null)
        {
            player = playerobj.GetComponent<Player_CC>();
            if (player != null && shouldTeleport)
            {
                // 저장 이어하기 요청일 때만 위치와 회전을 모두 복원한다.
                if (shouldApplyRotation)
                {
                    player.Teleport(targetPos, targetRotation);
                }
                else
                {
                    player.Teleport(targetPos);
                }
            }
        }
        
        // �ҷ��� ���� ����Ƽ�� '�� ��(Active Scene)'���� �����մϴ�.
        // (����, ��ī�̹ڽ�, �׺�޽� ������ ���� ������ �����˴ϴ�.)
        Scene nextScene = SceneManager.GetSceneByName(NextSceneName);
        if(nextScene.IsValid())
        {
            SceneManager.SetActiveScene(nextScene);
        }

        // ���� ���� ù ������ �׷��� ������ �Ϸ� ���
        // ���� ���� ��� ��ũ��Ʈ ������ �Ϸ�ǰ�,
        // �׷��� ������ ������� ȭ�� �����ӿ� �׷��� ������ ����մϴ�.
        yield return new WaitForEndOfFrame();
        yield return null;

        // �ε� ȭ�� ���̵� �ƿ� �� �ε� �� ����
        if(loadingCavasGroup != null)
        {
            float fadeDuration = 0.3f;
            float fadeTimer = 0f;

            while(fadeTimer < fadeDuration)
            {
                fadeTimer += Time.unscaledDeltaTime;
                loadingCavasGroup.alpha = Mathf.Lerp(1f, 0f, fadeTimer / fadeDuration);
                yield return null;
            }
        }
        if(player != null)
        {
            //�÷��̾� �Է� Ȱ��ȭ
            player.SetInputState(true);
        }

        // ���� ���� �������� ������ �������Ƿ� ���� �ε��� ����
        SceneManager.UnloadSceneAsync("Loading");
    }
}
