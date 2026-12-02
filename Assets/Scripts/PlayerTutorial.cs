using TMPro;
using UnityEngine;

public class PlayerTutorial : MonoBehaviour
{
    [SerializeField] private PlayerController player;
    [SerializeField] private TMP_Text hintText;

    [SerializeField] private float moveRequiredTime = 2f;
    [SerializeField] private float runRequiredTime = 2f;
    [SerializeField] private float completedDisplayTime = 3f;

    private int stage;
    private float progress;

    private void Start()
    {
        // 这个组件挂在界面预制体（D225_Canvas）上，而玩家在关卡场景里，
        // 预制体没法拖场景对象的引用，所以进场景时自己找一次。
        if (player == null)
        {
            player = FindObjectOfType<PlayerController>();
        }

        if (hintText == null)
        {
            hintText = GetComponent<TMP_Text>();
        }

        // 主菜单、读取中等没有玩家的场景：把提示收起来就好，
        // 不要报错、也不要把整段逻辑永久禁用——等界面在关卡里重建时会重新启动。
        // 以前这里直接 LogError 并禁用，于是文字变成一段永远显示的静态英文。
        if (player == null || hintText == null)
        {
            if (hintText != null)
            {
                hintText.enabled = false;
            }

            enabled = false;
            return;
        }

        stage = 0;
        progress = 0f;
        hintText.enabled = true;
        hintText.text = "移动：A / D 或方向键";
    }

    private void Update()
    {
        // 暂停时不推进教学
        if (Time.timeScale == 0f)
        {
            return;
        }

        switch (stage)
        {
            case 0:
                if (player.IsMoving)
                {
                    progress += Time.deltaTime;
                }

                if (progress >= moveRequiredTime)
                {
                    stage = 1;
                    progress = 0f;
                    hintText.text = "奔跑：移动时按住左 Shift";
                }
                break;

            case 1:
                if (player.IsMoving && player.IsRunning)
                {
                    progress += Time.deltaTime;
                }

                if (progress >= runRequiredTime)
                {
                    stage = 2;
                    progress = 0f;
                    hintText.text = "教学完成，保持警惕。";
                }
                break;

            case 2:
                progress += Time.deltaTime;

                if (progress >= completedDisplayTime)
                {
                    hintText.enabled = false;
                    enabled = false;
                }
                break;
        }
    }
}