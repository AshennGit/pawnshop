using System.Collections.Generic;
using System.Text;

namespace Pawnshop.Core
{
    /// <summary>
    /// 最小的 CSV 读写（RFC 4180）：逗号分隔，字段里有逗号 / 引号 / 换行时用双引号包起来，引号写两遍转义。
    /// 兼容 Excel 另存的 UTF-8 BOM 和 \r\n 换行。
    /// </summary>
    public static class Csv
    {
        /// <summary>解析成行列表；每行附带它在文件里的起始行号（从 1 开始，给错误提示用）。空行跳过。</summary>
        public static List<(int line, List<string> fields)> Parse(string text)
        {
            var rows = new List<(int, List<string>)>();
            if (string.IsNullOrEmpty(text)) return rows;
            if (text[0] == '﻿') text = text.Substring(1);

            var field = new StringBuilder();
            var fields = new List<string>();
            bool inQuotes = false, fieldStarted = false;
            int line = 1, rowLine = 1;

            void EndField()
            {
                fields.Add(field.ToString());
                field.Clear();
                fieldStarted = false;
            }

            void EndRow()
            {
                EndField();
                bool empty = fields.Count == 1 && fields[0].Length == 0;
                if (!empty) rows.Add((rowLine, fields));
                fields = new List<string>();
            }

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                        else inQuotes = false;
                    }
                    else
                    {
                        if (c == '\n') line++;
                        field.Append(c);
                    }
                    continue;
                }

                switch (c)
                {
                    case '"' when !fieldStarted:
                        inQuotes = true;
                        fieldStarted = true;
                        break;
                    case ',':
                        EndField();
                        break;
                    case '\r':
                        break;
                    case '\n':
                        EndRow();
                        line++;
                        rowLine = line;
                        break;
                    default:
                        field.Append(c);
                        fieldStarted = true;
                        break;
                }
            }
            if (field.Length > 0 || fields.Count > 0 || fieldStarted) EndRow();
            return rows;
        }

        public static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            bool quote = value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 || value.Trim() != value;
            return quote ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
        }

        public static string Line(IEnumerable<string> fields)
        {
            var sb = new StringBuilder();
            bool first = true;
            foreach (var f in fields)
            {
                if (!first) sb.Append(',');
                sb.Append(Escape(f));
                first = false;
            }
            return sb.ToString();
        }
    }
}
