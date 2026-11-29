using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>主菜单：开始新游戏 / 加载存档 / 退出游戏；「加载存档」打开存档列表子菜单。</summary>
    public sealed class MainMenuView : MonoBehaviour
    {
        [Header("主菜单")]
        [SerializeField] private GameObject mainGroup;
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button loadButton;
        [SerializeField] private TMP_Text loadLabel;
        [SerializeField] private Button quitButton;
        [SerializeField] private TMP_Text messageText;
        [Header("背景音乐（右下角音符按钮 + 悬浮窗；旧版界面没有时忽略）")]
        [SerializeField] private Button musicButton;
        [Tooltip("悬浮窗：曲名、下一首、音量")]
        [SerializeField] private GameObject musicPanel;
        [Tooltip("悬浮窗下面的全屏透明层：点悬浮窗外面任何地方就关掉")]
        [SerializeField] private Button musicCloseArea;
        [Tooltip("悬浮窗里的当前曲名")]
        [SerializeField] private TMP_Text musicLabel;
        [SerializeField] private Button nextTrackButton;
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private TMP_Text volumeText;

        [Header("存档列表")]
        [SerializeField] private GameObject loadGroup;
        [SerializeField] private SaveRowView rowTemplate;
        [SerializeField] private TMP_Text emptyText;
        [SerializeField] private TMP_Text loadMessageText;
        [SerializeField] private Button backButton;

        private UIList<SaveRowView> _rows;

        public UIList<SaveRowView> Rows => _rows ??= new UIList<SaveRowView>(rowTemplate);
        public Button NewGameButton => newGameButton;
        public Button LoadButton => loadButton;
        public Button QuitButton => quitButton;
        public Button BackButton => backButton;
        public Button MusicButton => musicButton;
        public Button MusicCloseArea => musicCloseArea;
        public Button NextTrackButton => nextTrackButton;
        public Slider VolumeSlider => volumeSlider;

        public bool MusicPanelOpen => musicPanel != null && musicPanel.activeSelf;

        public void ShowMusicPanel(bool show)
        {
            if (musicPanel != null) musicPanel.SetActive(show);
            if (musicCloseArea != null) musicCloseArea.gameObject.SetActive(show);
        }

        /// <summary>title 为空 = 没有音乐，隐藏整个音乐入口；canSwitch = 不止一首时「下一首」才可用。</summary>
        public void SetMusic(string title, bool canSwitch)
        {
            if (musicButton == null) return;
            bool show = !string.IsNullOrEmpty(title);
            musicButton.gameObject.SetActive(show);
            if (!show) ShowMusicPanel(false);
            if (musicLabel != null) musicLabel.text = title;
            if (nextTrackButton != null) nextTrackButton.interactable = canSwitch;
        }

        /// <summary>显示音量（不触发滑条的 onValueChanged，避免和玩家拖动互相回调）。</summary>
        public void SetVolume(float volume)
        {
            if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(volume);
            SetVolumeText(volume);
        }

        public void SetVolumeText(float volume)
        {
            if (volumeText != null) volumeText.text = $"{Mathf.RoundToInt(volume * 100)}%";
        }

        public void Show(bool show) => gameObject.SetActive(show);

        public void ShowLoadPanel(bool show)
        {
            mainGroup.SetActive(!show);
            loadGroup.SetActive(show);
        }

        public void SetLoadButton(int saveCount)
        {
            loadButton.interactable = saveCount > 0;
            loadLabel.text = saveCount > 0 ? $"加载存档（{saveCount}）" : "加载存档（无）";
        }

        public void SetMessage(string text, Color color)
        {
            messageText.text = text;
            messageText.color = color;
        }

        public void SetLoadMessage(string text, Color color)
        {
            loadMessageText.text = text;
            loadMessageText.color = color;
        }

        public void SetEmpty(bool empty) => emptyText.gameObject.SetActive(empty);
    }
}
