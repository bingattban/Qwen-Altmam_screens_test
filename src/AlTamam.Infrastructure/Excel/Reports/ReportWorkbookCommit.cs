using System.IO.Compression;
using System.Security.Cryptography;
using System.Xml;

namespace AlTamam.Infrastructure.Excel.Reports;

/// <summary>
/// Phase 09: verify a complete LOCAL OpenXML ZIP while holding an exclusive
/// file handle, flush its bytes to disk, then atomically rename in the SAME
/// directory. A missing/broken workbook is never published as success.
/// </summary>
public static class ReportWorkbookCommit
{
    public static byte[] VerifyFlushAndMove(string temporary,string destination,
        CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        byte[] expectedHash;
        using(var file=new FileStream(temporary,FileMode.Open,FileAccess.ReadWrite,
            FileShare.None))
        {
            ValidateWorkbook(file,cancellation);
            cancellation.ThrowIfCancellationRequested();
            file.Flush(flushToDisk:true);
            file.Position=0;
            expectedHash=SHA256.HashData(file);
        }
        cancellation.ThrowIfCancellationRequested();
        File.Move(temporary,destination,overwrite:false);
        try
        {
            using var published=new FileStream(destination,FileMode.Open,
                FileAccess.Read,FileShare.Read);
            // The original package has already been parsed completely. The
            // exact digest proves that the reopened publication is that package,
            // without decompressing and parsing every XML part a second time.
            byte[] actualHash=SHA256.HashData(published);
            cancellation.ThrowIfCancellationRequested();
            if(!CryptographicOperations.FixedTimeEquals(expectedHash,actualHash))
                throw new InvalidDataException("تغير ملف Excel أثناء النشر.");
        }
        catch
        {
            // Do not delete a different file that appeared at the destination.
            // If the bytes cannot be attributed to this publication, preserve
            // them for explicit operator review instead of guessing ownership.
            if (!TryDeleteMatchingFile(destination, expectedHash))
                System.Diagnostics.Trace.TraceWarning("Workbook publication rollback could not safely remove the destination.");
            throw;
        }
        return expectedHash;
    }

    /// <summary>Best-effort rollback of a verified publication. Refuse changed
    /// bytes, reparse points or inaccessible paths. This is not atomic against
    /// a privileged concurrent rename between verification and deletion.</summary>
    public static bool TryDeleteMatchingFile(string path, byte[] expectedHash)
    {
        if (expectedHash.Length != 32 || !Path.IsPathFullyQualified(path))
            return false;
        try
        {
            for (DirectoryInfo? parent = new FileInfo(path).Directory;
                 parent is not null; parent = parent.Parent)
            {
                var attributes = File.GetAttributes(parent.FullName);
                if ((attributes & FileAttributes.Directory) == 0 ||
                    (attributes & FileAttributes.ReparsePoint) != 0)
                    return false;
            }
            FileAttributes fileAttributes;
            try { fileAttributes = File.GetAttributes(path); }
            catch (FileNotFoundException) { return true; }
            if ((fileAttributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                return false;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] currentHash = SHA256.HashData(stream);
                if (!CryptographicOperations.FixedTimeEquals(expectedHash, currentHash))
                    return false;
            }
            // Recheck the file type immediately before attempting deletion.
            if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                return false;
            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            return false;
        }
    }

    private const string SpreadsheetNs="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string RelationshipNs="http://schemas.openxmlformats.org/package/2006/relationships";
    private const string ContentTypeNs="http://schemas.openxmlformats.org/package/2006/content-types";

    private static bool IsWorksheet(ZipArchiveEntry entry) =>
        entry.FullName.StartsWith("xl/worksheets/sheet",StringComparison.Ordinal) &&
        entry.FullName.EndsWith(".xml",StringComparison.Ordinal);

    private static void ValidateWorkbook(Stream source,CancellationToken cancellation)
    {
        if(source.Length==0)throw new InvalidDataException("ملف Excel فارغ.");
        source.Position=0;
        using var archive=new ZipArchive(source,ZipArchiveMode.Read,leaveOpen:true);
        if(archive.GetEntry("xl/workbook.xml") is null
            || archive.GetEntry("[Content_Types].xml") is null
            || archive.GetEntry("_rels/.rels") is null
            || archive.GetEntry("xl/_rels/workbook.xml.rels") is null
            || !archive.Entries.Any(IsWorksheet))
            throw new InvalidDataException("ملف Excel غير مكتمل، ولن يتم نشره.");

        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in archive.Entries)
        {
            cancellation.ThrowIfCancellationRequested();
            if(!names.Add(entry.FullName))
                throw new InvalidDataException("ملف Excel يحتوي على مكونات مكررة.");
            if(!entry.FullName.EndsWith(".xml",StringComparison.OrdinalIgnoreCase) &&
               !entry.FullName.EndsWith(".rels",StringComparison.OrdinalIgnoreCase))
                continue;

            // Locally generated report parts are XML documents, never DTDs.
            // Stream each part to EOF instead of loading the workbook into RAM.
            using var content=entry.Open();
            using var reader=XmlReader.Create(content,new XmlReaderSettings
            {
                DtdProcessing=DtdProcessing.Prohibit,
                XmlResolver=null,
                ConformanceLevel=ConformanceLevel.Document,
                CloseInput=false
            });
            try
            {
                if(reader.MoveToContent()!=XmlNodeType.Element)
                    throw new InvalidDataException("مكون Excel فارغ.");
                (string Name,string Namespace)? root=entry.FullName switch
                {
                    "[Content_Types].xml" => ("Types",ContentTypeNs),
                    "xl/workbook.xml" => ("workbook",SpreadsheetNs),
                    "_rels/.rels" or "xl/_rels/workbook.xml.rels" => ("Relationships",RelationshipNs),
                    _ when IsWorksheet(entry) => ("worksheet",SpreadsheetNs),
                    _ => null
                };
                if(root is { } expected &&
                    (reader.LocalName!=expected.Name || reader.NamespaceURI!=expected.Namespace))
                    throw new InvalidDataException("مكون Excel له نوع غير صحيح.");
                int nodes=0;
                while(reader.Read())
                    if((++nodes & 1023)==0)cancellation.ThrowIfCancellationRequested();
            }
            catch(XmlException ex)
            {
                throw new InvalidDataException("مكون XML في ملف Excel غير صالح.",ex);
            }
        }
        cancellation.ThrowIfCancellationRequested();
    }
}
