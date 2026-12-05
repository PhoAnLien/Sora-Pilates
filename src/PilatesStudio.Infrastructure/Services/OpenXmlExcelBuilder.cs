using System.IO.Compression;
using System.Text;
using System.Xml;

namespace PilatesStudio.Infrastructure.Services;

/// <summary>
/// Tạo tệp Excel (.xlsx) chuẩn OpenXML ECMA-376 bằng ZipArchive thuần (không phụ thuộc thư viện ngoài),
/// hỗ trợ đầy đủ tiếng Việt UTF-8, tiêu đề đậm, độ rộng cột tự động và kiểu ô trạng thái.
/// </summary>
internal static class OpenXmlExcelBuilder
{
    public sealed record ExcelColumn(string Header, double Width, Func<int, object?> ValueSelector, Func<int, int>? StyleSelector = null);

    public static byte[] BuildSingleSheetWorkbook(string sheetName, int rowCount, IReadOnlyList<ExcelColumn> columns)
    {
        var safeSheetName = SanitizeSheetName(sheetName);
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteTextEntry(zip, "[Content_Types].xml", BuildContentTypesXml());
            WriteTextEntry(zip, "_rels/.rels", BuildRootRelsXml());
            WriteTextEntry(zip, "xl/_rels/workbook.xml.rels", BuildWorkbookRelsXml());
            WriteTextEntry(zip, "xl/workbook.xml", BuildWorkbookXml(safeSheetName));
            WriteTextEntry(zip, "xl/styles.xml", BuildStylesXml());
            WriteTextEntry(zip, "xl/worksheets/sheet1.xml", BuildSheetXml(rowCount, columns));
        }
        return ms.ToArray();
    }

    private static string SanitizeSheetName(string name)
    {
        var invalid = new[] { ':', '\\', '/', '?', '*', '[', ']' };
        var cleaned = new string(name.Select(c => invalid.Contains(c) ? ' ' : c).ToArray()).Trim();
        if (string.IsNullOrWhiteSpace(cleaned)) cleaned = "Sheet1";
        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }

    private static void WriteTextEntry(ZipArchive zip, string path, string content)
    {
        var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(content);
    }

    private static string BuildContentTypesXml() => """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
          <Default Extension="rels" ContentType="application/vnd.openxmlformats-officedocument.relationships+xml"/>
          <Default Extension="xml" ContentType="application/xml"/>
          <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
          <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
          <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
        </Types>
        """;

    private static string BuildRootRelsXml() => """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
        </Relationships>
        """;

    private static string BuildWorkbookRelsXml() => """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
          <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
        </Relationships>
        """;

    private static string BuildWorkbookXml(string sheetName)
    {
        var sb = new StringBuilder();
        using (var xw = XmlWriter.Create(sb, new XmlWriterSettings { OmitXmlDeclaration = false, Encoding = Encoding.UTF8 }))
        {
            xw.WriteStartDocument(standalone: true);
            xw.WriteStartElement("workbook", "http://schemas.openxmlformats.org/spreadsheetml/2006/main");
            xw.WriteAttributeString("xmlns", "r", null, "http://schemas.openxmlformats.org/officeDocument/2006/relationships");
            xw.WriteStartElement("sheets");
            xw.WriteStartElement("sheet");
            xw.WriteAttributeString("name", sheetName);
            xw.WriteAttributeString("sheetId", "1");
            xw.WriteAttributeString("r", "id", null, "rId1");
            xw.WriteEndElement();
            xw.WriteEndElement();
            xw.WriteEndElement();
            xw.WriteEndDocument();
        }
        return sb.ToString();
    }

    private static string BuildStylesXml() => """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
          <fonts count="4">
            <font><sz val="11"/><color rgb="FF2C362D"/><name val="Calibri"/></font>
            <font><b/><sz val="11"/><color rgb="FFFFFFFF"/><name val="Calibri"/></font>
            <font><b/><sz val="11"/><color rgb="FF1B5E3A"/><name val="Calibri"/></font>
            <font><b/><sz val="11"/><color rgb="FF8B2635"/><name val="Calibri"/></font>
          </fonts>
          <fills count="5">
            <fill><patternFill patternType="none"/></fill>
            <fill><patternFill patternType="gray125"/></fill>
            <fill><patternFill patternType="solid"><fgColor rgb="FF4A6653"/></patternFill></fill>
            <fill><patternFill patternType="solid"><fgColor rgb="FFE6F4EA"/></patternFill></fill>
            <fill><patternFill patternType="solid"><fgColor rgb="FFFCE8E6"/></patternFill></fill>
          </fills>
          <borders count="2">
            <border><left/><right/><top/><bottom/><diagonal/></border>
            <border>
              <left style="thin"><color rgb="FFD5DDD4"/></left>
              <right style="thin"><color rgb="FFD5DDD4"/></right>
              <top style="thin"><color rgb="FFD5DDD4"/></top>
              <bottom style="thin"><color rgb="FFD5DDD4"/></bottom>
              <diagonal/>
            </border>
          </borders>
          <cellStyleXfs count="1">
            <xf numFmtId="0" fontId="0" fillId="0" borderId="0"/>
          </cellStyleXfs>
          <cellXfs count="4">
            <xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0" applyBorder="1" applyAlignment="1"><alignment vertical="center"/></xf>
            <xf numFmtId="0" fontId="1" fillId="2" borderId="1" xfId="0" applyFont="1" applyFill="1" applyBorder="1" applyAlignment="1"><alignment horizontal="center" vertical="center" wrapText="1"/></xf>
            <xf numFmtId="0" fontId="2" fillId="3" borderId="1" xfId="0" applyFont="1" applyFill="1" applyBorder="1" applyAlignment="1"><alignment horizontal="center" vertical="center"/></xf>
            <xf numFmtId="0" fontId="3" fillId="4" borderId="1" xfId="0" applyFont="1" applyFill="1" applyBorder="1" applyAlignment="1"><alignment horizontal="center" vertical="center"/></xf>
          </cellXfs>
          <cellStyles count="1">
            <cellStyle name="Normal" xfId="0" builtinId="0"/>
          </cellStyles>
        </styleSheet>
        """;

    private static string BuildSheetXml(int rowCount, IReadOnlyList<ExcelColumn> columns)
    {
        const string ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var sb = new StringBuilder();
        using (var xw = XmlWriter.Create(sb, new XmlWriterSettings { OmitXmlDeclaration = false, Encoding = Encoding.UTF8 }))
        {
            xw.WriteStartDocument(standalone: true);
            xw.WriteStartElement("worksheet", ns);

            xw.WriteStartElement("cols");
            for (var c = 0; c < columns.Count; c++)
            {
                xw.WriteStartElement("col");
                xw.WriteAttributeString("min", (c + 1).ToString());
                xw.WriteAttributeString("max", (c + 1).ToString());
                xw.WriteAttributeString("width", columns[c].Width.ToString(System.Globalization.CultureInfo.InvariantCulture));
                xw.WriteAttributeString("customWidth", "1");
                xw.WriteEndElement();
            }
            xw.WriteEndElement();

            xw.WriteStartElement("sheetData");

            // Header row (Row 1)
            xw.WriteStartElement("row");
            xw.WriteAttributeString("r", "1");
            xw.WriteAttributeString("ht", "26");
            xw.WriteAttributeString("customHeight", "1");
            for (var c = 0; c < columns.Count; c++)
            {
                WriteStringCell(xw, ColumnRef(c) + "1", columns[c].Header, styleIndex: 1);
            }
            xw.WriteEndElement();

            // Data rows (Row 2+)
            for (var r = 0; r < rowCount; r++)
            {
                var excelRow = r + 2;
                xw.WriteStartElement("row");
                xw.WriteAttributeString("r", excelRow.ToString());
                xw.WriteAttributeString("ht", "21");
                xw.WriteAttributeString("customHeight", "1");

                for (var c = 0; c < columns.Count; c++)
                {
                    var cellRef = ColumnRef(c) + excelRow;
                    var val = columns[c].ValueSelector(r);
                    var style = columns[c].StyleSelector?.Invoke(r) ?? 0;

                    if (val is int iVal)
                        WriteNumericCell(xw, cellRef, iVal.ToString(System.Globalization.CultureInfo.InvariantCulture), style);
                    else if (val is long lVal)
                        WriteNumericCell(xw, cellRef, lVal.ToString(System.Globalization.CultureInfo.InvariantCulture), style);
                    else
                        WriteStringCell(xw, cellRef, val?.ToString() ?? "", style);
                }

                xw.WriteEndElement();
            }

            xw.WriteEndElement();
            xw.WriteEndElement();
            xw.WriteEndDocument();
        }
        return sb.ToString();
    }

    private static void WriteStringCell(XmlWriter xw, string cellRef, string text, int styleIndex)
    {
        var clean = SanitizeXmlText(text);
        xw.WriteStartElement("c");
        xw.WriteAttributeString("r", cellRef);
        xw.WriteAttributeString("t", "inlineStr");
        xw.WriteAttributeString("s", styleIndex.ToString());
        xw.WriteStartElement("is");
        xw.WriteStartElement("t");
        if (clean.StartsWith(' ') || clean.EndsWith(' '))
            xw.WriteAttributeString("xml", "space", null, "preserve");
        xw.WriteString(clean);
        xw.WriteEndElement();
        xw.WriteEndElement();
        xw.WriteEndElement();
    }

    private static void WriteNumericCell(XmlWriter xw, string cellRef, string numericString, int styleIndex)
    {
        xw.WriteStartElement("c");
        xw.WriteAttributeString("r", cellRef);
        xw.WriteAttributeString("s", styleIndex.ToString());
        xw.WriteElementString("v", numericString);
        xw.WriteEndElement();
    }

    private static string SanitizeXmlText(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (ch == '\t' || ch == '\n' || ch == '\r' || ch >= ' ')
                sb.Append(ch);
        }
        return sb.ToString();
    }

    private static string ColumnRef(int zeroBasedIndex)
    {
        var dividend = zeroBasedIndex + 1;
        var columnName = "";
        while (dividend > 0)
        {
            var modulo = (dividend - 1) % 26;
            columnName = (char)('A' + modulo) + columnName;
            dividend = (dividend - modulo) / 26;
        }
        return columnName;
    }
}

