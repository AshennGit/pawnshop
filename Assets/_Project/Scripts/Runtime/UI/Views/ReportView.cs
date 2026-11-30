using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>晚上结算 / 游戏结束界面。结算时右边有一栏店铺升级（旧版界面没有这一栏，相关调用自动忽略）。</summary>
    public sealed class ReportView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private Button nextButton;
        [SerializeField] private TMP_Text nextLabel;
        [SerializeField] private GameObject upgradeGroup;
        [SerializeField] private UpgradeRowView toolRow;
        [SerializeField] private UpgradeRowView promotionRow;

        private Coroutine _sequence;

        public Button NextButton => nextButton;
        public bool HasUpgrades => upgradeGroup != null && toolRow != null && promotionRow != null;
        public UpgradeRowView ToolRow => toolRow;
        public UpgradeRowView PromotionRow => promotionRow;

        public void SetUpgradesVisible(bool visible)
        {
            if (upgradeGroup != null) upgradeGroup.SetActive(visible);
        }
        public bool IsPlaying => _sequence != null;

        public void Set(string title, Color titleColor, string body, string buttonLabel)
        {
            titleText.text = title;
            titleText.color = titleColor;
            bodyText.text = body;
            nextLabel.text = buttonLabel;
        }

        /// <summary>
        /// 逐行显示一段文字（如拘留期间一天天过去），期间按钮不可点；播完后调用 onDone。
        /// 用不受 timeScale 影响的时间，暂停时也能播。
        /// </summary>
        public void PlaySequence(string title, Color titleColor, IReadOnlyList<string> lines, float interval, Action onDone)
        {
            if (_sequence != null) StopCoroutine(_sequence);
            _sequence = StartCoroutine(Sequence(title, titleColor, lines, interval, onDone));
        }

        private IEnumerator Sequence(string title, Color titleColor, IReadOnlyList<string> lines, float interval, Action onDone)
        {
            titleText.text = title;
            titleText.color = titleColor;
            bodyText.text = "";
            nextButton.interactable = false;
            SetUpgradesVisible(false);

            var wait = new WaitForSecondsRealtime(interval);
            for (int i = 0; i < lines.Count; i++)
            {
                bodyText.text += (i > 0 ? "\n" : "") + lines[i];
                yield return wait;
            }

            nextButton.interactable = true;
            _sequence = null;
            onDone?.Invoke();
        }

        private void OnDisable()
        {
            // 界面被隐藏时（例如开了新局）中断动画，并恢复按钮
            if (_sequence == null) return;
            StopCoroutine(_sequence);
            _sequence = null;
            nextButton.interactable = true;
        }
    }
}
