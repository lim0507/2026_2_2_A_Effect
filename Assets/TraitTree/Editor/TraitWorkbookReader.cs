using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using UnityEngine;

namespace SkillTree.Traits.Editor
{
    public sealed class TraitWorkbook
    {
        public int StartingPoints { get; internal set; }
        public float BasePower { get; internal set; } = 10f;
        public float BaseGuard { get; internal set; } = 10f;
        public float BaseFocus { get; internal set; } = 10f;
        public float BaseMobility { get; internal set; } = 10f;
        public float BaseHarvest { get; internal set; } = 10f;
        public List<TraitNode> Traits { get; internal set; }
    }

    /// <summary>Reads and validates workbook values before an importer touches any Unity asset.</summary>
    public static class TraitWorkbookReader
    {
        private const int HeaderRow = 6;
        private const int FirstDataColumn = 1; // Column A is the workbook's visual gutter.
        private const string WorkbookPart = "xl/workbook.xml";
        private const string WorkbookRelationshipsPart = "xl/_rels/workbook.xml.rels";

        private static readonly string[] TraitColumns =
        {
            "Id", "Name", "Branch", "Description", "Cost", "Prerequisites",
            "X", "Y", "Stat", "Mode", "Value", "Icon"
        };

        private static readonly string[] Stats = { "Power", "Guard", "Focus", "Mobility", "Harvest" };

        public static TraitWorkbook Read(string path)
        {
            // Excel can keep the saved workbook open after writing it.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            var workbook = new WorkbookParts(archive);
            var settings = workbook.ReadSheet("Settings", new[] { "Key", "Value" });
            var traits = workbook.ReadSheet("Traits", TraitColumns);
            var result = new TraitWorkbook();
            ReadSettings(settings, result);
            result.Traits = ReadTraits(traits);
            return result;
        }

        private static void ReadSettings(List<SheetRow> rows, TraitWorkbook workbook)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (SheetRow row in rows)
            {
                string key = Required(row, 0, "Key");
                if (!seen.Add(key))
                {
                    throw row.Error("Key", $"Setting '{key}' appears more than once.");
                }

                switch (key.ToUpperInvariant())
                {
                    case "STARTINGPOINTS":
                        workbook.StartingPoints = ReadNonnegativeInteger(row, 1, "Value");
                        break;
                    case "BASEPOWER":
                        workbook.BasePower = ReadBaseStat(row);
                        break;
                    case "BASEGUARD":
                        workbook.BaseGuard = ReadBaseStat(row);
                        break;
                    case "BASEFOCUS":
                        workbook.BaseFocus = ReadBaseStat(row);
                        break;
                    case "BASEMOBILITY":
                        workbook.BaseMobility = ReadBaseStat(row);
                        break;
                    case "BASEHARVEST":
                        workbook.BaseHarvest = ReadBaseStat(row);
                        break;
                    default:
                        throw row.Error("Key",
                            $"Unknown setting '{key}'. Use StartingPoints, BasePower, BaseGuard, BaseFocus, BaseMobility, or BaseHarvest.");
                }
            }

            if (!seen.Contains("StartingPoints"))
            {
                throw new InvalidDataException(
                    "Settings!B7 — add a StartingPoints row with a nonnegative whole number in column C.");
            }
        }

        private static float ReadBaseStat(SheetRow row)
        {
            float value = ReadFloat(row, 1, "Value");
            return value >= 0f ? value : throw row.Error("Value", "Use a nonnegative base stat.");
        }

        private static List<TraitNode> ReadTraits(List<SheetRow> rows)
        {
            if (rows.Count == 0)
            {
                throw new InvalidDataException("Traits!B7 — add at least one trait below the headers.");
            }

            var nodes = new List<TraitNode>(rows.Count);
            var byId = new Dictionary<string, TraitNode>(StringComparer.OrdinalIgnoreCase);
            var sourceRows = new Dictionary<string, SheetRow>(StringComparer.Ordinal);
            foreach (SheetRow row in rows)
            {
                string id = Required(row, 0, "Id");
                if (id.Contains(',') || id.Any(char.IsWhiteSpace))
                {
                    throw row.Error("Id", $"'{id}' contains a space or comma. Use a single stable ID.");
                }

                if (byId.ContainsKey(id))
                {
                    throw row.Error("Id", $"Trait ID '{id}' is already used.");
                }

                var node = new TraitNode
                {
                    Id = id,
                    Name = Required(row, 1, "Name"),
                    Branch = Required(row, 2, "Branch"),
                    Description = Required(row, 3, "Description"),
                    Cost = ReadNonnegativeInteger(row, 4, "Cost"),
                    Prerequisites = ReadPrerequisites(row, 5),
                    Position = new Vector2(ReadFloat(row, 6, "X"), ReadFloat(row, 7, "Y")),
                    Stat = ReadStat(row, 8),
                    Mode = ReadMode(row, 9),
                    Value = ReadFloat(row, 10, "Value"),
                    Icon = row.Cells[11]
                };

                nodes.Add(node);
                byId.Add(id, node);
                sourceRows.Add(id, row);
            }

            foreach (TraitNode node in nodes)
            {
                for (int i = 0; i < node.Prerequisites.Count; i++)
                {
                    string dependency = node.Prerequisites[i];
                    if (!byId.TryGetValue(dependency, out TraitNode parent))
                    {
                        throw sourceRows[node.Id].Error("Prerequisites", $"Trait '{dependency}' does not exist.");
                    }

                    node.Prerequisites[i] = parent.Id;
                }
            }

            CheckForCycles(nodes, byId, sourceRows);
            return nodes;
        }

        private static void CheckForCycles(List<TraitNode> nodes, Dictionary<string, TraitNode> byId,
            Dictionary<string, SheetRow> sourceRows)
        {
            var cleared = new HashSet<string>(StringComparer.Ordinal);
            var active = new HashSet<string>(StringComparer.Ordinal);
            var path = new List<TraitNode>();
            foreach (TraitNode node in nodes)
            {
                Visit(node);
            }

            void Visit(TraitNode node)
            {
                if (cleared.Contains(node.Id))
                {
                    return;
                }

                if (!active.Add(node.Id))
                {
                    int cycleStart = path.FindIndex(item => item.Id == node.Id);
                    string cycle = string.Join(" → ", path.Skip(cycleStart).Select(item => item.Id).Append(node.Id));
                    SheetRow source = sourceRows[path[path.Count - 1].Id];
                    throw source.Error("Prerequisites", $"Dependency cycle: {cycle}.");
                }

                path.Add(node);
                foreach (string dependency in node.Prerequisites)
                {
                    Visit(byId[dependency]);
                }
                path.RemoveAt(path.Count - 1);
                active.Remove(node.Id);
                cleared.Add(node.Id);
            }
        }

        private static List<string> ReadPrerequisites(SheetRow row, int index)
        {
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (row.Cells[index].Length == 0)
            {
                return result;
            }

            foreach (string part in row.Cells[index].Split(','))
            {
                string dependency = part.Trim();
                if (dependency.Length == 0)
                {
                    throw row.Error("Prerequisites", "Remove the empty ID or extra comma.");
                }

                if (!seen.Add(dependency))
                {
                    throw row.Error("Prerequisites", $"'{dependency}' is listed twice.");
                }

                result.Add(dependency);
            }

            return result;
        }

        private static string ReadStat(SheetRow row, int index)
        {
            string input = Required(row, index, "Stat");
            return Array.Find(Stats, stat => stat.Equals(input, StringComparison.OrdinalIgnoreCase))
                ?? throw row.Error("Stat", $"Unknown stat '{input}'. Use {string.Join(", ", Stats)}.");
        }

        private static TraitModifierMode ReadMode(SheetRow row, int index)
        {
            string input = Required(row, index, "Mode");
            if (input.Equals("Add", StringComparison.OrdinalIgnoreCase))
            {
                return TraitModifierMode.Add;
            }

            if (input.Equals("Percent", StringComparison.OrdinalIgnoreCase))
            {
                return TraitModifierMode.Percent;
            }

            throw row.Error("Mode", $"Unknown mode '{input}'. Use Add or Percent.");
        }

        private static string Required(SheetRow row, int index, string column)
        {
            string value = row.Cells[index];
            return value.Length != 0 ? value : throw row.Error(column, "A value is required.");
        }

        private static int ReadNonnegativeInteger(SheetRow row, int index, string column)
        {
            string input = Required(row, index, column);
            if (!decimal.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number)
                || number < 0 || number > int.MaxValue || decimal.Truncate(number) != number)
            {
                throw row.Error(column, "Use a nonnegative whole number.");
            }

            return (int)number;
        }

        private static float ReadFloat(SheetRow row, int index, string column)
        {
            string input = Required(row, index, column);
            if (!float.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out float number)
                || float.IsNaN(number) || float.IsInfinity(number))
            {
                throw row.Error(column, "Use a finite number.");
            }

            return number;
        }

        private sealed class SheetRow
        {
            public string Sheet { get; }
            public int Number { get; }
            public string[] Cells { get; }

            public SheetRow(string sheet, int number, string[] cells)
            {
                Sheet = sheet;
                Number = number;
                Cells = cells;
            }

            public InvalidDataException Error(string column, string message)
            {
                return new InvalidDataException($"{Sheet} row {Number} ({column}) — {message}");
            }
        }

        private sealed class WorkbookParts
        {
            private readonly ZipArchive archive;
            private readonly XDocument workbook;
            private readonly Dictionary<string, XElement> relationships;
            private readonly string[] sharedStrings;

            public WorkbookParts(ZipArchive archive)
            {
                this.archive = archive;
                workbook = ReadXml(WorkbookPart);
                relationships = ReadXml(WorkbookRelationshipsPart).Root.Elements()
                    .Where(element => element.Name.LocalName == "Relationship")
                    .ToDictionary(element => RequiredAttribute(element, "Id"));

                XElement sharedStringsRelation = relationships.Values.FirstOrDefault(
                    relation => RequiredAttribute(relation, "Type").EndsWith("/sharedStrings", StringComparison.Ordinal));

                sharedStrings = sharedStringsRelation == null
                    ? Array.Empty<string>()
                    : ReadXml(PartPath(sharedStringsRelation)).Root.Elements()
                        .Where(element => element.Name.LocalName == "si")
                        .Select(ExcelString)
                        .ToArray();
            }

            public List<SheetRow> ReadSheet(string name, string[] columns)
            {
                XElement sheet = FindChild(workbook.Root, "sheets")?.Elements()
                    .FirstOrDefault(element => element.Name.LocalName == "sheet"
                        && string.Equals((string)element.Attribute("name"), name, StringComparison.Ordinal));

                if (sheet == null)
                {
                    throw new InvalidDataException($"Missing workbook sheet '{name}'.");
                }

                string relationshipId = sheet.Attributes()
                    .FirstOrDefault(attribute => attribute.Name.LocalName == "id")?.Value;
                if (string.IsNullOrEmpty(relationshipId) || !relationships.TryGetValue(relationshipId, out XElement relation)
                    || !RequiredAttribute(relation, "Type").EndsWith("/worksheet", StringComparison.Ordinal))
                {
                    throw new InvalidDataException($"'{name}' does not point to a worksheet.");
                }

                XElement data = FindChild(ReadXml(PartPath(relation)).Root, "sheetData");
                if (data == null)
                {
                    throw new InvalidDataException($"'{name}' does not contain worksheet data.");
                }

                var rows = new List<SheetRow>();
                bool foundHeader = false;
                int previousRow = 0;
                foreach (XElement element in data.Elements().Where(row => row.Name.LocalName == "row"))
                {
                    int number = ReadRowNumber(element, previousRow + 1);
                    previousRow = number;
                    if (number < HeaderRow)
                    {
                        continue;
                    }

                    var values = new string[columns.Length];
                    Array.Fill(values, string.Empty);
                    int nextColumn = 0;
                    foreach (XElement cell in element.Elements().Where(cell => cell.Name.LocalName == "c"))
                    {
                        string reference = (string)cell.Attribute("r");
                        int index = reference == null ? nextColumn : ReadColumnIndex(reference);
                        nextColumn = index + 1;
                        int dataIndex = index - FirstDataColumn;
                        if (dataIndex >= 0 && dataIndex < columns.Length)
                        {
                            values[dataIndex] = ReadCell(cell, name, number, reference ?? columns[dataIndex]).Trim();
                        }
                    }

                    var row = new SheetRow(name, number, values);
                    if (number == HeaderRow)
                    {
                        for (int i = 0; i < columns.Length; i++)
                        {
                            if (!values[i].Equals(columns[i], StringComparison.Ordinal))
                            {
                                throw row.Error($"column {(char)('A' + FirstDataColumn + i)}",
                                    $"Expected header '{columns[i]}'.");
                            }
                        }

                        foundHeader = true;
                    }
                    else if (values.Any(value => value.Length > 0))
                    {
                        rows.Add(row);
                    }
                }

                if (!foundHeader)
                {
                    throw new InvalidDataException($"{name} row {HeaderRow} — required headers are missing.");
                }

                return rows;
            }

            private string ReadCell(XElement cell, string sheet, int row, string reference)
            {
                string type = (string)cell.Attribute("t");
                string value = FindChild(cell, "v")?.Value;
                if (type == "s")
                {
                    if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int index)
                        && index < sharedStrings.Length)
                    {
                        return sharedStrings[index];
                    }

                    throw new InvalidDataException($"{sheet} row {row} ({reference}) — invalid shared string.");
                }

                if (type == "inlineStr")
                {
                    XElement inline = FindChild(cell, "is");
                    return inline == null ? string.Empty : ExcelString(inline);
                }

                if (type == "e")
                {
                    throw new InvalidDataException($"{sheet} row {row} ({reference}) — Excel error {value}.");
                }

                if (value == null && FindChild(cell, "f") != null)
                {
                    throw new InvalidDataException(
                        $"{sheet} row {row} ({reference}) — formula has no saved value. Recalculate and save it in Excel.");
                }

                return value ?? string.Empty;
            }

            private static int ReadColumnIndex(string reference)
            {
                int index = 0;
                int letterCount = 0;
                foreach (char character in reference)
                {
                    char letter = char.ToUpperInvariant(character);
                    if (letter < 'A' || letter > 'Z')
                    {
                        break;
                    }

                    index = checked(index * 26 + letter - 'A' + 1);
                    letterCount++;
                }

                if (letterCount == 0 || letterCount == reference.Length)
                {
                    throw new InvalidDataException($"Invalid Excel cell reference '{reference}'.");
                }

                return index - 1;
            }

            private static int ReadRowNumber(XElement row, int fallback)
            {
                var value = (string)row.Attribute("r");
                if (value == null)
                {
                    return fallback;
                }

                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number) || number < fallback)
                {
                    throw new InvalidDataException($"Invalid Excel row number '{value}'.");
                }

                return number;
            }

            private XDocument ReadXml(string path)
            {
                ZipArchiveEntry entry = archive.GetEntry(path)
                    ?? throw new InvalidDataException($"The workbook package is missing '{path}'.");

                using Stream stream = entry.Open();
                using XmlReader reader = XmlReader.Create(stream, new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null
                });
                return XDocument.Load(reader);
            }

            private static string PartPath(XElement relation)
            {
                if (string.Equals((string)relation.Attribute("TargetMode"), "External", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("Workbook worksheets and shared strings must be saved in this file.");
                }

                string target = RequiredAttribute(relation, "Target");
                return Uri.UnescapeDataString(new Uri(new Uri("https://workbook.invalid/" + WorkbookPart), target)
                    .AbsolutePath.TrimStart('/'));
            }

            private static string RequiredAttribute(XElement element, string name)
            {
                return (string)element.Attribute(name) ?? throw new InvalidDataException(
                    $"Workbook element '{element.Name.LocalName}' is missing its '{name}' attribute.");
            }

            private static XElement FindChild(XElement element, string name)
            {
                return element.Elements().FirstOrDefault(child => child.Name.LocalName == name);
            }

            private static string ExcelString(XElement element)
            {
                // Concatenate rich-text runs, excluding phonetic (furigana) annotation runs.
                return string.Concat(element.Elements().Select(child => child.Name.LocalName switch
                {
                    "t" => child.Value,
                    "r" => FindChild(child, "t")?.Value ?? string.Empty,
                    _ => string.Empty
                }));
            }
        }
    }
}
