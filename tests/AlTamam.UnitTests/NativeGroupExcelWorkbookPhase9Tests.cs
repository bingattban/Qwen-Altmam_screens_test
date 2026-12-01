using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using AlTamam.Application.Bridge;
using AlTamam.Infrastructure.Excel.Reports;
using Xunit;

namespace AlTamam.UnitTests;

/// <summary>
/// Real OOXML/ZIP evidence: four Arabic worksheets, original source keys and
/// inline-only strings. Never accept formula injection disguised as a name.
/// </summary>
public sealed class NativeGroupExcelWorkbookPhase9Tests
{
    private static JsonObject Canonical(string name = "=SUM(1,2)") => new()
    {
        ["mode"] = "group",
        ["personCount"] = 1,
        ["dateFrom"] = "",
        ["dateTo"] = "",
        ["siteId"] = "",
        ["statusId"] = "",
        ["movementType"] = 0,
        ["attendanceTotal"] = 2L,
        ["movementTotal"] = 1L,
        ["persons"] = new JsonArray(new JsonObject
        {
            ["personId"] = "PER-KEY-01",
            ["name"] = name,
            ["serviceNumberA"] = "00001",
            ["firstRecordedDate"] = "2024-01-01",
            ["organizationalStatus"] = 1,
            ["active"] = true,
            ["attendanceTotal"] = 2L,
            ["movementTotal"] = 1L,
            ["statusTotals"] = new JsonArray(new JsonObject
            {
                ["statusId"] = "STS-01",
                ["statusName"] = "حاضر",
                ["count"] = 2L
            })
        }),
        ["statusTotals"] = new JsonArray(new JsonObject
        {
            ["statusId"] = "STS-01",
            ["statusName"] = "حاضر",
            ["count"] = 2L
        })
    };

    [Fact]
    public void Workbook_is_four_real_RTL_worksheets_and_no_cell_contains_a_formula()
    {
        using var buffer = new MemoryStream();
        PersonnelGroupExcelWorkbook.Write(buffer, Canonical(),
        [
            new JsonObject
            {
                ["date"]="2026-11-10", ["statusId"]="STS-01",
                ["statusName"]="حاضر", ["count"]=2L, ["personCount"]=1L
            }
        ]);
        buffer.Position = 0;
        using var zip = new ZipArchive(buffer, ZipArchiveMode.Read);
        Assert.NotNull(zip.GetEntry("xl/workbook.xml"));
        Assert.NotNull(zip.GetEntry("[Content_Types].xml"));
        Assert.NotNull(zip.GetEntry("xl/styles.xml"));
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        string[] names = ["الأفراد", "الحالات", "الملخص اليومي", "حالات الأفراد"];
        using var workbook = zip.GetEntry("xl/workbook.xml")!.Open();
        var work = XDocument.Load(workbook);
        Assert.Equal(names, work.Descendants(ns + "sheet")
            .Select(x => x.Attribute("name")?.Value).ToArray());
        for (int i = 1; i <= 4; i++)
        {
            using var sheet = zip.GetEntry($"xl/worksheets/sheet{i}.xml")!.Open();
            var doc = XDocument.Load(sheet);
            Assert.Equal("1", doc.Descendants(ns + "sheetView")
                .Single().Attribute("rightToLeft")?.Value);
            Assert.Empty(doc.Descendants(ns + "f")); // No Excel formula cells.
            Assert.All(doc.Descendants(ns + "c"), cell =>
                Assert.Equal("inlineStr", cell.Attribute("t")?.Value));
        }
        using var personSheet = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var text = XDocument.Load(personSheet);
        Assert.Contains("=SUM(1,2)", text.Descendants(ns + "t")
            .Select(element => element.Value));
        Assert.Contains("PER-KEY-01", text.Descendants(ns + "t")
            .Select(element => element.Value));
    }

    [Fact]
    public void Publication_verifies_real_workbook_and_preserves_existing_destination()
    {
        string folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),
            "altamam-workbook-commit-"+Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            string part=Path.Combine(folder,"report.xlsx.part");
            string final=Path.Combine(folder,"report.xlsx");
            using(var stream=File.Create(part))
                PersonnelGroupExcelWorkbook.Write(stream,Canonical(),[]);
            byte[] expected=File.ReadAllBytes(part);
            byte[] digest=ReportWorkbookCommit.VerifyFlushAndMove(part,final,CancellationToken.None);
            Assert.Equal(SHA256.HashData(expected),digest);
            Assert.False(File.Exists(part));
            Assert.Equal(expected,File.ReadAllBytes(final));

            // A collision must not replace or delete a previously published file.
            File.WriteAllBytes(part,expected);
            Assert.ThrowsAny<IOException>(() =>
                ReportWorkbookCommit.VerifyFlushAndMove(part,final,CancellationToken.None));
            Assert.Equal(expected,File.ReadAllBytes(final));
            Assert.True(File.Exists(part));
        }
        finally { Directory.Delete(folder,true); }
    }

    [Fact]
    public void Publication_rejects_malformed_duplicate_and_unsafe_XML_parts_before_move()
    {
        string folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),
            "altamam-workbook-invalid-"+Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            foreach(string fault in new[] {"truncated-sheet","wrong-root","missing-rel",
                "duplicate-part","DTD","malformed-extra"})
            {
                string part=Path.Combine(folder,fault+".xlsx.part");
                string final=Path.Combine(folder,fault+".xlsx");
                using(var stream=File.Create(part))
                    PersonnelGroupExcelWorkbook.Write(stream,Canonical(),[]);
                using(var zip=ZipFile.Open(part,ZipArchiveMode.Update))
                {
                    void Add(string path,string xml)
                    {
                        using var writer=new StreamWriter(zip.CreateEntry(path).Open());
                        writer.Write(xml);
                    }
                    void Replace(string path,string xml)
                    {
                        zip.GetEntry(path)!.Delete();
                        Add(path,xml);
                    }
                    const string ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                    switch(fault)
                    {
                        case "truncated-sheet":
                            Replace("xl/worksheets/sheet1.xml","<worksheet xmlns='"+ns+"'><sheetData>");
                            break;
                        case "wrong-root":
                            Replace("xl/workbook.xml","<worksheet xmlns='"+ns+"'/>");
                            break;
                        case "missing-rel":
                            zip.GetEntry("xl/_rels/workbook.xml.rels")!.Delete();
                            break;
                        case "duplicate-part":
                            Add("XL/WORKBOOK.XML","<workbook xmlns='"+ns+"'/>");
                            break;
                        case "DTD":
                            Replace("xl/worksheets/sheet1.xml",
                                "<!DOCTYPE worksheet [<!ENTITY unsafe 'synthetic'>]><worksheet xmlns='"+ns+"'>&unsafe;</worksheet>");
                            break;
                        case "malformed-extra":
                            Replace("xl/styles.xml","<styleSheet xmlns='"+ns+"'><broken>");
                            break;
                    }
                }
                Assert.Throws<InvalidDataException>(() =>
                    ReportWorkbookCommit.VerifyFlushAndMove(part,final,CancellationToken.None));
                Assert.False(File.Exists(final));
                Assert.True(File.Exists(part)); // Caller retains ownership of its temporary file.
            }
        }
        finally { Directory.Delete(folder,true); }
    }

    [Fact]
    public void Publication_rollback_only_removes_matching_bytes_and_never_a_directory()
    {
        string folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),
            "altamam-workbook-rollback-"+Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            string part=Path.Combine(folder,"report.xlsx.part");
            string final=Path.Combine(folder,"report.xlsx");
            using(var stream=File.Create(part))
                PersonnelGroupExcelWorkbook.Write(stream,Canonical(),[]);
            byte[] digest=ReportWorkbookCommit.VerifyFlushAndMove(part,final,CancellationToken.None);
            byte[] original=File.ReadAllBytes(final);
            byte[] replacement=[1,2,3,4];
            File.WriteAllBytes(final,replacement);
            Assert.False(ReportWorkbookCommit.TryDeleteMatchingFile(final,digest));
            Assert.Equal(replacement,File.ReadAllBytes(final));
            Assert.False(ReportWorkbookCommit.TryDeleteMatchingFile(folder,digest));
            Assert.True(Directory.Exists(folder));
            Assert.False(ReportWorkbookCommit.TryDeleteMatchingFile(final,new byte[31]));
            File.WriteAllBytes(final,original);
            Assert.True(ReportWorkbookCommit.TryDeleteMatchingFile(final,digest));
            Assert.False(File.Exists(final));
            Assert.True(ReportWorkbookCommit.TryDeleteMatchingFile(final,digest));
        }
        finally { Directory.Delete(folder,true); }
    }

    [Fact]
    public void Publication_cancellation_before_move_never_creates_final_file()
    {
        string folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),
            "altamam-workbook-cancel-"+Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            string part=Path.Combine(folder,"report.xlsx.part");
            string final=Path.Combine(folder,"report.xlsx");
            using(var stream=File.Create(part))
                PersonnelGroupExcelWorkbook.Write(stream,Canonical(),[]);
            Assert.ThrowsAny<OperationCanceledException>(() =>
                ReportWorkbookCommit.VerifyFlushAndMove(part,final,new CancellationToken(true)));
            Assert.False(File.Exists(final));
            Assert.True(File.Exists(part));
        }
        finally { Directory.Delete(folder,true); }
    }

    private static JsonObject WithCustomColumns()
    {
        var report = Canonical();
        report["customColumns"] = new JsonArray(
            new JsonObject { ["columnId"]="FIELD-RANK", ["caption"]="الرتبة", ["fieldType"]=1, ["displayOrder"]=1 },
            new JsonObject { ["columnId"]="FIELD-NOTE", ["caption"]="ملاحظة", ["fieldType"]=1, ["displayOrder"]=2 },
            new JsonObject { ["columnId"]="FIELD-EMPTY", ["caption"]="حقل فارغ", ["fieldType"]=1, ["displayOrder"]=3 });
        report["persons"]![0]!["customFields"] = new JsonObject
        {
            ["FIELD-RANK"]="رقيب", ["FIELD-NOTE"]="=1+2"
        };
        return report;
    }

    [Fact]
    public void Workbook_preserves_current_custom_columns_in_metadata_order_without_formulas()
    {
        using var buffer = new MemoryStream();
        PersonnelGroupExcelWorkbook.Write(buffer, WithCustomColumns(), []);
        buffer.Position = 0;
        using var zip = new ZipArchive(buffer, ZipArchiveMode.Read);
        using var sheet = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var doc = XDocument.Load(sheet);
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var rows = doc.Descendants(ns + "row").ToArray();
        var headings = rows[2].Descendants(ns + "t").Select(x => x.Value).ToArray();
        var values = rows[3].Descendants(ns + "t").Select(x => x.Value).ToArray();
        Assert.Equal(new[] { "الرتبة (حالي)", "ملاحظة (حالي)", "حقل فارغ (حالي)" }, headings.TakeLast(3));
        Assert.Equal(new[] { "رقيب", "=1+2", "" }, values.TakeLast(3));
        Assert.Equal(headings.Length, values.Length);
        Assert.Empty(doc.Descendants(ns + "f"));
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("unknown")]
    [InlineData("wrong-type")]
    public void Invalid_custom_projection_is_rejected_before_zip_creation(string fault)
    {
        var report = WithCustomColumns();
        var metadata = (JsonArray)report["customColumns"]!;
        var values = (JsonObject)report["persons"]![0]!["customFields"]!;
        if (fault == "duplicate") metadata.Add(metadata[0]!.DeepClone());
        if (fault == "unknown") values["OTHER"] = "unrecognized";
        if (fault == "wrong-type") values["FIELD-RANK"] = 1;
        using var buffer = new MemoryStream();
        Assert.Throws<InvalidDataException>(() => PersonnelGroupExcelWorkbook.Write(buffer, report, []));
        Assert.Equal(0L, buffer.Length);
    }

    [Fact]
    public void Group_fingerprint_binds_custom_column_metadata_and_current_values()
    {
        var report = WithCustomColumns();
        string original = PersonnelGroupExcelExportService.Fingerprint(report);
        var renamed = (JsonObject)report.DeepClone();
        renamed["customColumns"]![0]!["caption"] = "رتبة جديدة";
        Assert.NotEqual(original, PersonnelGroupExcelExportService.Fingerprint(renamed));
        var changed = (JsonObject)report.DeepClone();
        changed["persons"]![0]!["customFields"]!["FIELD-RANK"] = "جندي";
        Assert.NotEqual(original, PersonnelGroupExcelExportService.Fingerprint(changed));
        var page = (JsonObject)report.DeepClone();
        page["dailyStatusPage"] = 2;
        Assert.Equal(original, PersonnelGroupExcelExportService.Fingerprint(page));
    }

    [Fact]
    public void Group_export_approval_binds_destination_without_changing_canonical_source_hash()
    {
        var report = WithCustomColumns();
        string source = PersonnelGroupExcelExportService.Fingerprint(report);
        string first = PersonnelGroupExcelExportService.ApprovalFingerprint(report, "fixture-directory-a");
        Assert.Equal(64, first.Length);
        Assert.Equal(first, PersonnelGroupExcelExportService.ApprovalFingerprint(report, "fixture-directory-a"));
        Assert.NotEqual(first, PersonnelGroupExcelExportService.ApprovalFingerprint(report, "fixture-directory-b"));
        Assert.Equal(source, PersonnelGroupExcelExportService.Fingerprint(report));
        var changed = (JsonObject)report.DeepClone();
        changed["dateTo"] = "2026-11-30";
        Assert.NotEqual(first, PersonnelGroupExcelExportService.ApprovalFingerprint(changed, "fixture-directory-a"));
    }

    [Fact]
    public void Unsafe_excel_xml_characters_are_rejected_before_any_zip_part_is_written()
    {
        using var buffer = new MemoryStream();
        var error = Assert.Throws<InvalidDataException>(() =>
            PersonnelGroupExcelWorkbook.Write(buffer, Canonical("سجل\u0001فاسد"), []));
        Assert.Contains("text", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, buffer.Length);
    }
}
