using System;
using System.Collections.Generic;
using Pawnshop.Core;
using UnityEditor.Experimental.GraphView;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pawnshop.Editor.Incidents
{
    /// <summary>节点视图修改数据时回调编辑器：先记录 Undo，改完标记脏并重新校验；结构变化（增删输出口）时整张图重建。</summary>
    internal interface IIncidentGraphEditor
    {
        void Record(string undoName);
        void Changed();
        void Reload();
        IReadOnlyList<string> ItemIds { get; }
    }

    /// <summary>
    /// 一个事件节点的视图，直接读写 <see cref="IncidentNode"/>（资源里的那个对象，所以改动立即进资源）。
    /// 不同节点类型显示不同的字段；每个输出口的 userData 存它在 Outputs 里的下标。
    /// </summary>
    internal sealed class IncidentNodeView : Node
    {
        private static readonly string[] ConditionNames =
            { "资金 ≥ 数值", "天数 ≥ 数值", "仓库里有某类物品", "仓库物品数 ≥ 数值", "仓库里有珍品", "随机（概率 = 数值）" };
        private static readonly string[] EffectNames =
            { "资金变化", "行情冲击", "获得物品", "失去某类物品", "今天多来顾客" };
        private static readonly string[] CategoryNames = { "补给", "武器", "科技", "医疗", "古物" };

        private readonly IIncidentGraphEditor _editor;

        public IncidentNodeView(IncidentNode data, IIncidentGraphEditor editor)
        {
            Data = data;
            _editor = editor;
            viewDataKey = data.Id;
            AddToClassList("incident-node");
            AddToClassList("incident-" + data.Type.ToString().ToLowerInvariant());

            EnsureOutputCount();
            title = TitleOf(data.Type);
            titleContainer.style.backgroundColor = ColorOf(data.Type);

            if (data.Type == IncidentNodeType.Start) capabilities &= ~Capabilities.Deletable;
            else
            {
                Input = InstantiatePort(Orientation.Horizontal, Direction.Input, Port.Capacity.Multi, typeof(bool));
                Input.portName = "";
                inputContainer.Add(Input);
            }

            BuildFields();
            BuildOutputs();
            RefreshExpandedState();
            RefreshPorts();
        }

        public IncidentNode Data { get; }
        public Port Input { get; }
        public List<Port> Outputs { get; } = new List<Port>();

        public static string TitleOf(IncidentNodeType type)
        {
            switch (type)
            {
                case IncidentNodeType.Start: return "开始";
                case IncidentNodeType.Dialogue: return "对话";
                case IncidentNodeType.Condition: return "条件";
                case IncidentNodeType.Effect: return "效果";
                default: return "结束";
            }
        }

        private static Color ColorOf(IncidentNodeType type)
        {
            switch (type)
            {
                case IncidentNodeType.Start: return new Color(0.20f, 0.45f, 0.25f);
                case IncidentNodeType.Dialogue: return new Color(0.15f, 0.38f, 0.48f);
                case IncidentNodeType.Condition: return new Color(0.55f, 0.40f, 0.12f);
                case IncidentNodeType.Effect: return new Color(0.40f, 0.25f, 0.50f);
                default: return new Color(0.50f, 0.20f, 0.20f);
            }
        }

        /// <summary>保证输出口数量和节点类型匹配（条件 2 个、开始 / 效果 1 个、结束 0 个；对话由玩家选项决定）。</summary>
        private void EnsureOutputCount()
        {
            int want;
            switch (Data.Type)
            {
                case IncidentNodeType.Start:
                case IncidentNodeType.Effect: want = 1; break;
                case IncidentNodeType.Condition: want = 2; break;
                case IncidentNodeType.End: want = 0; break;
                default: return;
            }
            while (Data.Outputs.Count < want) Data.Outputs.Add(new IncidentPort());
            if (Data.Outputs.Count > want) Data.Outputs.RemoveRange(want, Data.Outputs.Count - want);
        }

        // ---------------- 字段 ----------------

        private void BuildFields()
        {
            var box = new VisualElement();
            box.AddToClassList("incident-fields");
            extensionContainer.Add(box);

            switch (Data.Type)
            {
                case IncidentNodeType.Dialogue:
                    box.Add(Text("说话人", Data.Speaker, false, v => Data.Speaker = v));
                    box.Add(Text("内容", Data.Text, true, v => Data.Text = v));
                    var add = new Button(AddChoice) { text = "+ 添加选项" };
                    box.Add(add);
                    break;

                case IncidentNodeType.Condition:
                {
                    var category = Popup("类别", CategoryNames, (int)Data.Category, i => Data.Category = (ItemCategory)i);
                    var value = Float("数值", Data.Value, v => Data.Value = v);
                    void Refresh()
                    {
                        Show(category, Data.Condition == IncidentCondition.HasCategory);
                        Show(value, Data.Condition != IncidentCondition.HasCategory && Data.Condition != IncidentCondition.HasTreasure);
                    }
                    box.Add(Popup("条件", ConditionNames, (int)Data.Condition, i => { Data.Condition = (IncidentCondition)i; Refresh(); }));
                    box.Add(category);
                    box.Add(value);
                    Refresh();
                    break;
                }

                case IncidentNodeType.Effect:
                {
                    var amount = Int("数量", Data.Amount, v => Data.Amount = v);
                    var value = Float("系数", Data.Value, v => Data.Value = v);
                    var category = Popup("类别", CategoryNames, (int)Data.Category, i => Data.Category = (ItemCategory)i);
                    var ids = new List<string>(_editor.ItemIds);
                    if (!string.IsNullOrEmpty(Data.ItemId) && !ids.Contains(Data.ItemId)) ids.Add(Data.ItemId); // 保留不存在的 Id，校验会报出来
                    if (ids.Count == 0) ids.Add("");
                    var item = new PopupField<string>("物品", ids, Math.Max(0, ids.IndexOf(Data.ItemId ?? "")));
                    item.RegisterValueChangedCallback(e => Commit("修改物品", () => Data.ItemId = e.newValue));
                    var appraised = new Toggle("已鉴定正品") { value = Data.Appraised };
                    appraised.RegisterValueChangedCallback(e => Commit("修改鉴定", () => Data.Appraised = e.newValue));

                    void Refresh()
                    {
                        var e = Data.Effect;
                        amount.label = e == IncidentEffect.GiveItem ? "入手成本" : e == IncidentEffect.ExtraCustomers ? "顾客数" : "金额";
                        Show(amount, e == IncidentEffect.Money || e == IncidentEffect.GiveItem || e == IncidentEffect.ExtraCustomers);
                        Show(value, e == IncidentEffect.MarketShock);
                        Show(category, e == IncidentEffect.MarketShock || e == IncidentEffect.LoseItem);
                        Show(item, e == IncidentEffect.GiveItem);
                        Show(appraised, e == IncidentEffect.GiveItem);
                    }
                    box.Add(Popup("效果", EffectNames, (int)Data.Effect, i => { Data.Effect = (IncidentEffect)i; Refresh(); }));
                    box.Add(amount);
                    box.Add(value);
                    box.Add(category);
                    box.Add(item);
                    box.Add(appraised);
                    Refresh();
                    break;
                }
            }
        }

        private static void Show(VisualElement e, bool visible) => e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>所有修改都走这里：记录 Undo → 改数据 → 通知编辑器。</summary>
        private void Commit(string undoName, Action apply)
        {
            _editor.Record(undoName);
            apply();
            _editor.Changed();
        }

        private TextField Text(string label, string value, bool multiline, Action<string> set)
        {
            // isDelayed：回车或失去焦点时才提交，避免每敲一个字就记一步 Undo
            var field = new TextField(label) { value = value ?? "", multiline = multiline, isDelayed = true };
            if (multiline)
            {
                field.AddToClassList("incident-multiline");
                field.style.whiteSpace = WhiteSpace.Normal;
            }
            field.RegisterValueChangedCallback(e => Commit("修改" + label, () => set(e.newValue)));
            return field;
        }

        private FloatField Float(string label, float value, Action<float> set)
        {
            var field = new FloatField(label) { value = value, isDelayed = true };
            field.RegisterValueChangedCallback(e => Commit("修改" + label, () => set(e.newValue)));
            return field;
        }

        private IntegerField Int(string label, int value, Action<int> set)
        {
            var field = new IntegerField(label) { value = value, isDelayed = true };
            field.RegisterValueChangedCallback(e => Commit("修改" + label, () => set(e.newValue)));
            return field;
        }

        private PopupField<string> Popup(string label, string[] names, int index, Action<int> set)
        {
            var list = new List<string>(names);
            var field = new PopupField<string>(label, list, Mathf.Clamp(index, 0, list.Count - 1));
            field.RegisterValueChangedCallback(e => Commit("修改" + label, () => set(list.IndexOf(e.newValue))));
            return field;
        }

        // ---------------- 输出口 ----------------

        private void BuildOutputs()
        {
            for (int i = 0; i < Data.Outputs.Count; i++)
            {
                var port = InstantiatePort(Orientation.Horizontal, Direction.Output, Port.Capacity.Single, typeof(bool));
                port.userData = i;
                Outputs.Add(port);

                switch (Data.Type)
                {
                    case IncidentNodeType.Dialogue:
                        port.portName = "";
                        AddChoiceEditor(port, i);
                        break;
                    case IncidentNodeType.Condition:
                        port.portName = i == 0 ? "是" : "否";
                        break;
                    default:
                        port.portName = "下一步";
                        break;
                }
                outputContainer.Add(port);
            }
        }

        /// <summary>对话节点的选项：输出口里放一个可编辑的选项文字和删除按钮。</summary>
        private void AddChoiceEditor(Port port, int index)
        {
            var label = port.contentContainer.Q<Label>("type");
            if (label != null) label.style.display = DisplayStyle.None;

            var remove = new Button(() => RemoveChoice(index)) { text = "×", tooltip = "删除这个选项" };
            remove.AddToClassList("incident-remove");
            var text = new TextField { value = Data.Outputs[index].Label ?? "", isDelayed = true };
            text.AddToClassList("incident-choice");
            text.RegisterValueChangedCallback(e => Commit("修改选项", () => Data.Outputs[index].Label = e.newValue));

            // 输出口的内容从右往左排：圆点在最右，前面是文字和删除按钮
            port.contentContainer.Add(text);
            port.contentContainer.Add(remove);
        }

        private void AddChoice()
        {
            _editor.Record("添加选项");
            Data.Outputs.Add(new IncidentPort { Label = $"选项 {Data.Outputs.Count + 1}" });
            _editor.Changed();
            _editor.Reload();
        }

        private void RemoveChoice(int index)
        {
            if (index < 0 || index >= Data.Outputs.Count) return;
            _editor.Record("删除选项");
            Data.Outputs.RemoveAt(index);
            _editor.Changed();
            _editor.Reload();
        }

        /// <summary>试运行时高亮当前停留的节点。</summary>
        public void SetRunning(bool running)
        {
            if (running) AddToClassList("running");
            else RemoveFromClassList("running");
        }
    }
}
