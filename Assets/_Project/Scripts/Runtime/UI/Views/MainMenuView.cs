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
