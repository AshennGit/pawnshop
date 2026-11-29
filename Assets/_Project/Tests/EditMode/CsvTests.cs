using System.Linq;
using NUnit.Framework;
using Pawnshop.Core;
using Pawnshop.Core.Simulation;

namespace Pawnshop.Tests
{
    public class CsvTests
    {
        [Test]
        public void Parse_HandlesQuotes_CommasAndNewlines()
        {
            var rows = Csv.Parse("﻿a,b,c\r\n1,\"x, y\",\"他说\"\"好\"\"\"\r\n2,\"两\n行\",\r\n");
            Assert.AreEqual(3, rows.Count);
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, rows[0].fields);
            CollectionAssert.AreEqual(new[] { "1", "x, y", "他说\"好\"" }, rows[1].fields);
            CollectionAssert.AreEqual(new[] { "2", "两\n行", "" }, rows[2].fields);
            Assert.AreEqual(3, rows[2].line);
        }

        [Test]
        public void Escape_RoundTrips()
        {
            string[] values = { "plain", "a,b", "say \"hi\"", "line\nbreak", " padded ", "" };
            var parsed = Csv.Parse(Csv.Line(values)).Single().fields;
            CollectionAssert.AreEqual(values, parsed);
        }

        [Test]
        public void ExportThenImport_KeepsAllItems()
        {
            var items = SampleContent.CreateItems();
            var csv = ItemCsv.Export(items.Select(i => (i, "描述，带逗号")));
            var result = ItemCsv.Import(csv);

            Assert.IsTrue(result.Ok, string.Join("\n", result.Errors));
            Assert.AreEqual(items.Count, result.Rows.Count);
            for (int i = 0; i < items.Count; i++)
            {
                var a = items[i];
                var b = result.Rows[i].Definition;
                Assert.AreEqual(a.Id, b.Id);
                Assert.AreEqual(a.DisplayName, b.DisplayName);
                Assert.AreEqual(a.Category, b.Category);
                Assert.AreEqual(a.BasePrice, b.BasePrice);
                Assert.AreEqual(a.Volatility, b.Volatility, 1e-3f);
                Assert.AreEqual(a.IsTreasure, b.IsTreasure);
                Assert.AreEqual(a.FakeValueFactor, b.FakeValueFactor, 1e-3f);
                Assert.AreEqual(a.AppraiseDifficulty, b.AppraiseDifficulty, 1e-3f);
                Assert.AreEqual("描述，带逗号", result.Rows[i].Description);
            }
        }

        [Test]
        public void Import_AcceptsChineseHeaders_AndPartialColumns()
        {
            var result = ItemCsv.Import("id,名称,类别,基础价\nration,口粮,补给,55\n");
            Assert.IsTrue(result.Ok, string.Join("\n", result.Errors));
            var row = result.Rows.Single();
            Assert.AreEqual(55, row.Definition.BasePrice);
            Assert.AreEqual(ItemCategory.Supplies, row.Definition.Category);
            Assert.IsTrue(row.Has(ItemCsv.BasePrice));
            Assert.IsFalse(row.Has(ItemCsv.Volatility), "没给的列不应该被当成 0 写进去");
        }

        [Test]
        public void Import_ReportsBadRows_WithLineNumbers()
        {
            var result = ItemCsv.Import(
                "id,category,basePrice,volatility,isTreasure\n" +
                "a,补给,100,0.1,false\n" +
                "b,不存在,100,0.1,false\n" +
                "c,Tech,abc,0.9,maybe\n" +
                "a,Weapon,10,0,true\n");

            Assert.AreEqual(1, result.Rows.Count);
            Assert.That(result.Errors, Has.Some.StartsWith("第 3 行").And.Contains("类别"));
            Assert.That(result.Errors, Has.Some.StartsWith("第 4 行").And.Contains("不是整数"));
            Assert.That(result.Errors, Has.Some.StartsWith("第 4 行").And.Contains("超出范围"));
            Assert.That(result.Errors, Has.Some.StartsWith("第 4 行").And.Contains("true / false"));
            Assert.That(result.Errors, Has.Some.StartsWith("第 5 行").And.Contains("重复"));
        }

        [Test]
        public void Import_IgnoresUnknownColumns_WithWarning()
        {
            var result = ItemCsv.Import("id,备注,basePrice\nx,随便写,10\n");
            Assert.IsTrue(result.Ok);
            Assert.AreEqual(1, result.Warnings.Count);
            Assert.AreEqual(10, result.Rows.Single().Definition.BasePrice);
        }

        [Test]
        public void Import_RequiresIdColumn()
        {
            Assert.IsFalse(ItemCsv.Import("名称,基础价\n口粮,10\n").Ok);
        }
    }
}
