using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Pawnshop.Core
{
    /// <summary>CSV 里的一行商品：解析好的数值 + 这一行实际给了哪些列（没给的列在更新已有商品时保持原值）。</summary>
    public sealed class ItemCsvRow
    {
        public int Line;
        public ItemDefinition Definition = new ItemDefinition();
        public string Description = "";
        public readonly HashSet<string> Columns = new HashSet<string>();

        public bool Has(string column) => Columns.Contains(column);
    }

    public sealed class ItemCsvResult
    {
        public readonly List<ItemCsvRow> Rows = new List<ItemCsvRow>();
        public readonly List<string> Errors = new List<string>();

        /// <summary>不影响导入的提示（例如不认识的列被忽略）。</summary>
        public readonly List<string> Warnings = new List<string>();
        public bool Ok => Errors.Count == 0;
    }

    /// <summary>
    /// 商品配置表和 CSV 互转，策划可以在 Excel 里批量改数值再导回来。
    /// 表头用英文字段名或中文列名都可以（见 <see cref="Aliases"/>）；类别可以写「补给」或「Supplies」。
    /// 数值范围和 ScriptableObject 上的 Range 一致，越界的行整行报错，不会写进资源。
    /// </summary>
    public static class ItemCsv
    {
        public const string Id = "id";
        public const string Name = "displayName";
        public const string Category = "category";
        public const string BasePrice = "basePrice";
        public const string Volatility = "volatility";
        public const string FakeChance = "fakeChance";
        public const string Rarity = "rarity";
        public const string IsTreasure = "isTreasure";
        public const string FakeValueFactor = "fakeValueFactor";
        public const string AppraiseDifficulty = "appraiseDifficulty";
        public const string Description = "description";

        /// <summary>导出时的列顺序。</summary>
        public static readonly string[] Columns =
        {
            Id, Name, Category, BasePrice, Volatility, FakeChance, Rarity, IsTreasure, FakeValueFactor, AppraiseDifficulty, Description,
        };

        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["id"] = Id, ["名称"] = Name, ["类别"] = Category, ["基础价"] = BasePrice, ["波动"] = Volatility,
            ["赝品率"] = FakeChance, ["稀有度"] = Rarity, ["珍品"] = IsTreasure, ["赝品价值系数"] = FakeValueFactor,
            ["鉴定难度"] = AppraiseDifficulty, ["描述"] = Description,
        };

        private static readonly string[] CategoryNames = { "补给", "武器", "科技", "医疗", "古物" };

        public static string CategoryName(ItemCategory c) => (int)c < CategoryNames.Length ? CategoryNames[(int)c] : c.ToString();

        // ---------------- 导出 ----------------

        public static string Export(IEnumerable<(ItemDefinition definition, string description)> items)
        {
            var sb = new StringBuilder();
            sb.Append(Csv.Line(Columns)).Append("\r\n");
            foreach (var (d, description) in items)
            {
                sb.Append(Csv.Line(new[]
                {
                    d.Id, d.DisplayName, CategoryName(d.Category), F(d.BasePrice), F(d.Volatility), F(d.FakeChance), F(d.Rarity),
                    d.IsTreasure ? "true" : "false", F(d.FakeValueFactor), F(d.AppraiseDifficulty), description ?? "",
                })).Append("\r\n");
            }
            return sb.ToString();
        }

        private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        private static string F(int v) => v.ToString(CultureInfo.InvariantCulture);

        // ---------------- 导入 ----------------

        public static ItemCsvResult Import(string text)
        {
            var result = new ItemCsvResult();
            var table = Csv.Parse(text);
            if (table.Count == 0)
            {
                result.Errors.Add("文件是空的");
                return result;
            }

            // 表头
            var header = new List<string>();
            var seenColumns = new HashSet<string>();
            foreach (var raw in table[0].fields)
            {
                string key = raw.Trim();
                string column = Aliases.TryGetValue(key, out var alias) ? alias : Columns.FirstOrDefault(c => c.Equals(key, StringComparison.OrdinalIgnoreCase));
                if (column == null) result.Warnings.Add($"第 1 行：不认识的列「{key}」，已忽略");
                else if (!seenColumns.Add(column)) result.Errors.Add($"第 1 行：列「{key}」重复");
                header.Add(column);
            }
            if (!seenColumns.Contains(Id)) result.Errors.Add("第 1 行：缺少 id 列");
            if (!result.Ok) return result;

            var ids = new HashSet<string>();
            for (int r = 1; r < table.Count; r++)
            {
                var (line, fields) = table[r];
                var row = new ItemCsvRow { Line = line };
                var errors = new List<string>();

                if (fields.Count > header.Count) errors.Add($"有 {fields.Count} 列，比表头多");
                for (int c = 0; c < header.Count && c < fields.Count; c++)
                    if (header[c] != null) ParseField(row, header[c], fields[c].Trim(), errors);

                string id = row.Definition.Id;
                if (string.IsNullOrWhiteSpace(id)) errors.Add("id 为空");
                else if (!ids.Add(id)) errors.Add($"id「{id}」在文件里重复");

                if (errors.Count > 0) result.Errors.AddRange(errors.Select(e => $"第 {line} 行：{e}"));
                else result.Rows.Add(row);
            }
            return result;
        }

        private static void ParseField(ItemCsvRow row, string column, string value, List<string> errors)
        {
            var d = row.Definition;
            row.Columns.Add(column);
            switch (column)
            {
                case Id: d.Id = value; break;
                case Name: d.DisplayName = value; break;
                case Description: row.Description = value; break;
                case Category:
                    int index = Array.IndexOf(CategoryNames, value);
                    if (index >= 0) d.Category = (ItemCategory)index;
                    else if (Enum.TryParse(value, true, out ItemCategory parsed) && Enum.IsDefined(typeof(ItemCategory), parsed)) d.Category = parsed;
                    else errors.Add($"类别「{value}」不存在（可选：{string.Join("、", CategoryNames)}）");
                    break;
                case BasePrice: d.BasePrice = Int(value, column, 1, int.MaxValue, errors); break;
                case Rarity: d.Rarity = Int(value, column, 1, 5, errors); break;
                case Volatility: d.Volatility = Float(value, column, 0f, 0.5f, errors); break;
                case FakeChance: d.FakeChance = Float(value, column, 0f, 1f, errors); break;
                case FakeValueFactor: d.FakeValueFactor = Float(value, column, 0.01f, 1f, errors); break;
                case AppraiseDifficulty: d.AppraiseDifficulty = Float(value, column, 0f, 0.9f, errors); break;
                case IsTreasure:
                    switch (value.ToLowerInvariant())
                    {
                        case "true": case "1": case "是": case "yes": d.IsTreasure = true; break;
                        case "false": case "0": case "否": case "no": case "": d.IsTreasure = false; break;
                        default: errors.Add($"珍品列应为 true / false，现在是「{value}」"); break;
                    }
                    break;
            }
        }

        private static int Int(string value, string column, int min, int max, List<string> errors)
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
            {
                errors.Add($"{column}「{value}」不是整数");
                return min;
            }
            if (v < min || v > max) errors.Add($"{column} = {v} 超出范围 [{min}, {max}]");
            return v;
        }

        private static float Float(string value, string column, float min, float max, List<string> errors)
        {
            if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
            {
                errors.Add($"{column}「{value}」不是数字");
                return min;
            }
            if (v < min || v > max) errors.Add($"{column} = {v} 超出范围 [{min}, {max}]");
            return v;
        }
    }
}
