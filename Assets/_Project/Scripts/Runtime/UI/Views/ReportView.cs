using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>晚上结算 / 游戏结束界面。</summary>
    public sealed class ReportView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private Button nextButton;
        [SerializeField] private TMP_Text nextLabel;

        public Button NextButton => nextButton;

        public void Set(string title, Color titleColor, string body, string buttonLabel)
        {
            titleText.text = title;
            titleText.color = titleColor;
            bodyText.text = body;
            nextLabel.text = buttonLabel;
        }
    }
}
