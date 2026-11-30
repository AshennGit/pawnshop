using TMPro;
using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    /// <summary>顶栏：天数、阶段、资金（带滚动动画）、目标、房租、今天还剩几位客人、仓库容量。</summary>
    public sealed class HudView : MonoBehaviour
    {
        [SerializeField] private TMP_Text phaseText;
        [SerializeField] private TMP_Text dayText;
        [SerializeField] private TMP_Text moneyText;
        [SerializeField] private TMP_Text goalText;
        [SerializeField] private TMP_Text rentText;
        [SerializeField] private TMP_Text inventoryText;
        // 字段名沿用以前的「营业时间条」，改名会断开已生成界面里的引用；现在显示的是今天还剩几位客人
        [SerializeField] private GameObject timeGroup;
        [SerializeField] private RectTransform timeFill;
        [SerializeField] private TMP_Text timeText;
        [Tooltip("回主菜单（两步确认）；旧版界面没有这个按钮")]
        [SerializeField] private ConfirmButton menuButton;

        public ConfirmButton MenuButton => menuButton;

        [Tooltip("资金数字滚动到目标值所需时间（秒）")]
        [SerializeField] private float moneyRollDuration = 0.5f;

        private float _displayedMoney;
        private int _targetMoney;
        private float _flashTimer;
        private Color _flashColor;
        private SpringPunch _moneyPunch;

        private void Awake()
        {
            // 运行时补上，不需要在搭界面工具里额外连线；不能用 ??（Unity 的假 null）
            _moneyPunch = moneyText.GetComponent<SpringPunch>();
            if (_moneyPunch == null) _moneyPunch = moneyText.gameObject.AddComponent<SpringPunch>();
        }

        public void SetPhase(string phase) => phaseText.text = phase;
        public void SetDay(int day, int totalDays) => dayText.text = $"第 {day} / {totalDays} 天";
        public void SetGoal(int target) => goalText.text = $"目标 {target}";
        public void SetRent(int rent) => rentText.text = $"房租 {rent}/天";
        public void SetInventory(int count, int capacity) => inventoryText.text = $"仓库 {count}/{capacity}";

        public void SetMoney(int money, bool animate)
        {
            if (animate && money != _targetMoney)
            {
                int delta = money - _targetMoney;
                _flashColor = delta > 0 ? UIColors.Positive : UIColors.Danger;
                _flashTimer = moneyRollDuration;
                // 进账：数字先胀大再回弹；出账：先缩一下再回弹。数额越大弹得越重
                _moneyPunch.Punch(SpringPunch.ImpulseForAmount(delta));
                UISound.Play(delta > 0 ? UISoundType.MoneyUp : UISoundType.MoneyDown);
            }
            else
            {
                _displayedMoney = money;
                _flashTimer = 0f;
            }
            _targetMoney = money;
            RenderMoney();
        }

        public void SetCustomersVisible(bool visible) => timeGroup.SetActive(visible);

        /// <summary>今天还剩几位客人（含柜台前正在接待的这位），进度条随之变短。</summary>
        public void SetCustomers(int left, int total)
        {
            float ratio = total > 0 ? Mathf.Clamp01((float)left / total) : 0f;
            timeFill.anchorMax = new Vector2(ratio, 1f);
            timeText.text = $"还剩 {left}/{total} 位客人";
        }

        private void Update()
        {
            if (Mathf.Approximately(_displayedMoney, _targetMoney) && _flashTimer <= 0f) return;

            // 指数缓出：先快后慢，比匀速滚动更有「落定」感；约 moneyRollDuration 秒后剩 1%
            float k = 4.6f / Mathf.Max(0.01f, moneyRollDuration);
            _displayedMoney = _targetMoney + (_displayedMoney - _targetMoney) * Mathf.Exp(-k * Time.unscaledDeltaTime);
            if (Mathf.Abs(_displayedMoney - _targetMoney) < 0.5f) _displayedMoney = _targetMoney;
            _flashTimer -= Time.unscaledDeltaTime;
            RenderMoney();
        }

        private void RenderMoney()
        {
            moneyText.text = Mathf.RoundToInt(_displayedMoney).ToString("N0");
            float t = moneyRollDuration > 0f ? Mathf.Clamp01(_flashTimer / moneyRollDuration) : 0f;
            moneyText.color = Color.Lerp(UIColors.Accent, _flashColor, t);
        }
    }
}
