using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// 早上的事件弹窗：全屏压暗 + 居中对话框。正文用打字机效果逐字显示（点正文可以直接显示全部），
    /// 选项按钮由 Presenter 按当前对话节点生成；事件结束后只剩「知道了」。
    /// </summary>
    public sealed class IncidentView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text speakerText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private TMP_Text outcomeText;
        [SerializeField] private Button choiceTemplate;
        [SerializeField] private Button closeButton;
        [Tooltip("点击跳过打字机效果的区域（通常是正文）")]
        [SerializeField] private Button skipArea;
        [SerializeField, Min(1f)] private float charsPerSecond = 45f;

        private UIList<Button> _choices;
        private Coroutine _typing;

        public UIList<Button> Choices => _choices ??= new UIList<Button>(choiceTemplate);
        public Button CloseButton => closeButton;

        private void Awake()
        {
            if (skipArea != null) skipArea.onClick.AddListener(FinishTyping);
        }

        public void Show(bool show)
        {
            if (gameObject.activeSelf != show) gameObject.SetActive(show);
        }

        public void SetTitle(string title) => titleText.text = title;

        public void SetDialogue(string speaker, string body)
        {
            speakerText.text = speaker ?? "";
            speakerText.gameObject.SetActive(!string.IsNullOrEmpty(speaker));
            bodyText.text = body ?? "";

            if (_typing != null) StopCoroutine(_typing);
            _typing = isActiveAndEnabled ? StartCoroutine(TypeWriter()) : null;
            if (_typing == null) bodyText.maxVisibleCharacters = int.MaxValue;
        }

        public void SetOutcomes(string text)
        {
            outcomeText.text = text ?? "";
            outcomeText.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        public void SetChoiceLabel(int index, string label)
        {
            var text = Choices[index].GetComponentInChildren<TMP_Text>(true);
            if (text != null) text.text = label;
        }

        public void ShowClose(bool show) => closeButton.gameObject.SetActive(show);

        private IEnumerator TypeWriter()
        {
            bodyText.ForceMeshUpdate();
            int total = bodyText.textInfo.characterCount;
            float shown = 0f;
            bodyText.maxVisibleCharacters = 0;
            while (shown < total)
            {
                shown += charsPerSecond * Time.unscaledDeltaTime;
                bodyText.maxVisibleCharacters = Mathf.Min(total, Mathf.FloorToInt(shown));
                yield return null;
            }
            _typing = null;
        }

        private void FinishTyping()
        {
            if (_typing == null) return;
            StopCoroutine(_typing);
            _typing = null;
            bodyText.maxVisibleCharacters = int.MaxValue;
        }

        private void OnDisable()
        {
            _typing = null;
            bodyText.maxVisibleCharacters = int.MaxValue;
        }
    }
}
