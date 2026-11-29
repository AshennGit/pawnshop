using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>存档列表中的一行：摘要信息 + 加载 + 删除（两步确认）。</summary>
    public sealed class SaveRowView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text detailText;
        [SerializeField] private TMP_Text statusText;
        [Tooltip("保存时间；旧版界面没有这一项时，时间拼到详情行末尾")]
        [SerializeField] private TMP_Text savedTimeText;
        [SerializeField] private Button loadButton;
        [SerializeField] private Button deleteButton;
        [SerializeField] private TMP_Text deleteLabel;

        private Action _onLoad;
        private ConfirmButton _delete;

        private void Awake() => EnsureInit();

        // 父节点未激活时 Awake 不会执行，所以 Set 里也要保证初始化过
        private void EnsureInit()
        {
            if (_delete != null) return;
            loadButton.onClick.AddListener(() => _onLoad?.Invoke());

            _delete = deleteButton.GetComponent<ConfirmButton>();
            if (_delete == null)
            {
                _delete = deleteButton.gameObject.AddComponent<ConfirmButton>();
                _delete.Setup(deleteLabel, "确认删除？");
            }
        }

        public void Set(string title, string detail, string savedTime, string status, Color statusColor,
            bool canLoad, Action onLoad, Action onDelete)
        {
            EnsureInit();
            titleText.text = title;
            if (savedTimeText != null)
            {
                savedTimeText.text = savedTime;
                detailText.text = detail;
            }
            else detailText.text = $"{detail}　·　保存于 {savedTime}";
            statusText.text = status;
            statusText.color = statusColor;

            _onLoad = onLoad;
            loadButton.interactable = canLoad;
            _delete.SetOnConfirmed(onDelete);
        }
    }
}
