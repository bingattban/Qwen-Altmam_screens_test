using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json.Nodes;
using AlTamam.Application.Bridge;
using AlTamam.Contracts.Bridge;
using AlTamam.Domain.Enums;
using AlTamam.Infrastructure.Persistence;

namespace AlTamam.NativeWindowsProbe;

// Separate test executable mode only. The child performs a genuine export
// and pauses at a live-principal callback; parent kills ONLY its own child.
internal static class ExportCrashProbe
{
    private const string RootPrefix = "altamam-export-crash-probe-";
    private const string RootVariable = "ALTAMAM_TEST_CRASH_ROOT";
    private const string KeyVariable = "ALTAMAM_TEST_CRASH_KEY";
    private const string Ready = "EXPORT CRASH CHILD READY:";
    private static readonly BridgePrincipal Actor = new("CRASH-FIXTURE-ACTOR","crash-fixture",
        UserRole.GeneralAdministration, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");

    // Test-only Windows hard-link fixture; do not open SQLCipher through the
    // alias (SQLite sidecar paths would differ). Exercise only the OS lease.
    [DllImport("kernel32.dll", EntryPoint="CreateHardLinkW", CharSet=CharSet.Unicode,
        ExactSpelling=true, SetLastError=true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLink(string linkName,string existingName,IntPtr securityAttributes);

    private static string HardLinkPath(string root)=>Path.Combine(root,"data","fixture-alias.db");

    private static string[] LeaseAliases(string root)=>[
        Path.Combine(root,"data","FIXTURE.DB"),
        Path.Combine(root,"data","..","data","fixture.db"),
        HardLinkPath(root)
    ];

    private static void RequireAliasesBlocked(string root,CancellationToken ct)
    {
        foreach(string alias in LeaseAliases(root))
        {
            // Only ERROR_LOCK_VIOLATION is evidence of genuine contention;
            // a missing alias or access-denied error must fail this test.
            bool locked=false;
            try
            {
                using var unexpected=ExportDatabaseLease.Acquire(alias,ct);
            }
            catch(IOException ex) when((ex.HResult & 0xffff)==33)
            {
                locked=true;
            }
            Require(locked,"same-file alias rejected with ERROR_LOCK_VIOLATION");
        }
    }

    private static void RequireAliasesReacquirable(string root,CancellationToken ct)
    {
        foreach(string alias in LeaseAliases(root))
        {
            using var lease=ExportDatabaseLease.Acquire(alias,ct);
        }
    }

    // Negative cases on the same synthetic database, while no export is active.
    // Use a real Windows directory junction and a real incompatible file handle;
    // do not simulate either failure, open SQLite via aliases or alter file ACLs.
    private static async Task VerifyUnsafeLeasePathsAsync(string root,string key)
    {
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        CancellationToken ct=timeout.Token;
        string data=Path.Combine(root,"data");
        string path=Path.Combine(data,"fixture.db");
        string junction=Path.Combine(root,"lease-reparse");
        var before=await CaptureAsync(root,key,ct);
        try
        {
            var start=new ProcessStartInfo
            {
                FileName=Path.Combine(Environment.SystemDirectory,"cmd.exe"),
                Arguments=$"/d /c mklink /J \"{junction}\" \"{data}\"",
                UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardError=true
            };
            using(var command=Process.Start(start) ??
                throw new InvalidOperationException("Cannot create lease junction fixture"))
            {
                Task<string> output=command.StandardOutput.ReadToEndAsync();
                Task<string> errors=command.StandardError.ReadToEndAsync();
                try { await command.WaitForExitAsync(ct); }
                finally
                {
                    if(!command.HasExited)
                    {
                        command.Kill(entireProcessTree:true);
                        Require(command.WaitForExit(10000),"junction command cleanup bounded");
                    }
                }
                await output.WaitAsync(TimeSpan.FromSeconds(5));
                await errors.WaitAsync(TimeSpan.FromSeconds(5));
                Require(command.ExitCode==0,"lease junction creation succeeds");
            }
            string redirected=Path.Combine(junction,"fixture.db");
            Require((File.GetAttributes(junction)&FileAttributes.ReparsePoint)!=0 &&
                File.Exists(redirected),"real database ancestor junction exists");
            bool reparseRejected=false;
            try { using var unexpected=ExportDatabaseLease.Acquire(redirected,ct); }
            catch(IOException ex) when(ex.Message=="Reparse paths are not supported for export exclusion.")
            { reparseRejected=true; }
            Require(reparseRejected,"database reparse ancestor rejected explicitly while idle");
        }
        finally
        {
            // Remove only the fixture junction, never recurse through its target.
            if(Directory.Exists(junction)) Directory.Delete(junction,recursive:false);
        }
        Require(File.Exists(path),"junction removal preserves original database");
        using(var blocker=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            bool sharingRejected=false;
            try { using var unexpected=ExportDatabaseLease.Acquire(path,ct); }
            catch(IOException ex) when((ex.HResult&0xffff)==32) { sharingRejected=true; }
            Require(sharingRejected,"incompatible database handle rejected with ERROR_SHARING_VIOLATION");
        }
        using(var recovered=ExportDatabaseLease.Acquire(path,ct)) { }
        RequireSameEvidence(before,await CaptureAsync(root,key,ct),
            "unsupported paths and unavailable handles preserve exact evidence");
    }

    // Test path admission before opening any unsupported remote/device path.
    // No share is contacted or created, and no physical disk is modified.
    private static async Task VerifyStorageBoundariesAsync(string root,string key)
    {
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        CancellationToken ct=timeout.Token;
        string path=Path.Combine(root,"data","fixture.db");
        var before=await CaptureAsync(root,key,ct);
        byte[] hash=SHA256.HashData(await File.ReadAllBytesAsync(path,ct));
        string driveRoot=Path.GetPathRoot(path)!;
        var drive=new DriveInfo(driveRoot);
        Require(drive.DriveType==DriveType.Fixed &&
            string.Equals(drive.DriveFormat,"NTFS",StringComparison.OrdinalIgnoreCase),
            "storage fixture resides on fixed NTFS");
        // The UNC forms must be rejected before contacting any network share.
        string unc=@"\\localhost\"+driveRoot[0]+@"$\"+path[driveRoot.Length..];
        string extended=@"\\?\"+path;
        string extendedUnc=@"\\?\UNC\"+unc[2..];
        foreach(string unsupported in new[]{unc,extended,extendedUnc})
        {
            bool rejected=false;
            try { using var unexpected=ExportDatabaseLease.Acquire(unsupported,ct); }
            catch(IOException ex) when(ex.Message=="Native export exclusion requires a local database.")
            { rejected=true; }
            Require(rejected,"UNC and extended namespace rejected before opening");
        }
        string empty=Path.Combine(root,"data","empty-boundary.db");
        string missing=Path.Combine(root,"data","missing-boundary.db");
        Require(!File.Exists(empty) && !File.Exists(missing),"storage boundary files initially absent");
        try
        {
            await File.WriteAllBytesAsync(empty,Array.Empty<byte>(),ct);
            bool emptyRejected=false;
            try { using var unexpected=ExportDatabaseLease.Acquire(empty,ct); }
            catch(IOException ex) when(ex.Message=="Invalid database size for native export exclusion.")
            { emptyRejected=true; }
            Require(emptyRejected && new FileInfo(empty).Length==0,"zero-length database rejected without growth");
            // Confirm the failure closed its handle; no deletion or replacement
            // of the empty test file is allowed to conceal a leaked handle.
            using(var reopened=new FileStream(empty,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                Require(reopened.Length==0,"empty fixture failure releases handle");
            bool missingRejected=false;
            try { using var unexpected=ExportDatabaseLease.Acquire(missing,ct); }
            catch(IOException) { missingRejected=true; }
            Require(missingRejected && !File.Exists(missing),"missing database rejected without creating file");
            using var cancelled=new CancellationTokenSource();
            cancelled.Cancel();
            bool cancellationObserved=false;
            try { using var unexpected=ExportDatabaseLease.Acquire(path,cancelled.Token); }
            catch(OperationCanceledException ex) when(ex.CancellationToken==cancelled.Token)
            { cancellationObserved=true; }
            Require(cancellationObserved,"pre-cancelled lease acquisition fails closed");
            using(var recovered=ExportDatabaseLease.Acquire(path,ct)) { }
            RequireAliasesReacquirable(root,ct);
        }
        finally { if(File.Exists(empty)) File.Delete(empty); }
        Require(!File.Exists(missing),"missing fixture stays absent");
        Require(SHA256.HashData(await File.ReadAllBytesAsync(path,ct)).SequenceEqual(hash),
            "storage boundary rejection preserves original database bytes");
        RequireSameEvidence(before,await CaptureAsync(root,key,ct),"storage boundary rejection preserves exact export evidence");
    }

    // A genuine mounted FAT32 VHD, created and owned by the CI fixture.
    internal static async Task RunFat32StorageAsync()
    {
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        CancellationToken ct=timeout.Token;
        string path=Environment.GetEnvironmentVariable("ALTAMAM_TEST_FAT32_PATH")??"";
        Require(Path.IsPathFullyQualified(path) && Path.GetFileName(path)=="altamam-fat32-fixture.db" &&
            File.Exists(path),"mounted FAT32 fixture exists");
        var drive=new DriveInfo(Path.GetPathRoot(path)!);
        Require(drive.DriveType==DriveType.Fixed && drive.DriveFormat=="FAT32" &&
            drive.VolumeLabel=="ALTAMAMTEST","actual fixed FAT32 test volume verified");
        byte[] before=await File.ReadAllBytesAsync(path,ct);
        Require(before.SequenceEqual(new byte[]{1,2,3,4,5,6,7,8}),"FAT32 fixture sentinel");
        bool rejected=false;
        try { using var unexpected=ExportDatabaseLease.Acquire(path,ct); }
        catch(IOException ex) when(ex.Message=="Native export exclusion requires a fixed NTFS volume.")
        { rejected=true; }
        Require(rejected,"actual fixed FAT32 volume rejected by production lease");
        // Complete asynchronous IO before constructing any comparison span.
        byte[] after=await File.ReadAllBytesAsync(path,ct);
        Require(before.SequenceEqual(after),"FAT32 rejection preserves bytes");
        using(var reopened=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            Require(reopened.Length==before.Length,"FAT32 rejection leaves no open handle");
        Console.WriteLine("NATIVE FAT32 STORAGE PASS");
    }

    // Real NTFS VHD: positive admission, OS write protection, and recovery.
    internal static async Task RunReadOnlyNtfsStorageAsync()
    {
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        CancellationToken ct=timeout.Token;
        string path=Environment.GetEnvironmentVariable("ALTAMAM_TEST_READONLY_NTFS_PATH")??"";
        string mode=Environment.GetEnvironmentVariable("ALTAMAM_TEST_READONLY_NTFS_MODE")??"";
        Require(mode is "writable" or "readonly" or "restored","valid NTFS fixture mode");
        Require(Path.IsPathFullyQualified(path) && Path.GetFileName(path)=="altamam-readonly-ntfs-fixture.db" &&
            File.Exists(path),"mounted NTFS fixture exists");
        var drive=new DriveInfo(Path.GetPathRoot(path)!);
        Require(drive.DriveType==DriveType.Fixed && drive.DriveFormat=="NTFS" &&
            drive.VolumeLabel=="ALTAMAMRO","actual fixed NTFS test volume verified");
        byte[] before=await File.ReadAllBytesAsync(path,ct);
        Require(before.SequenceEqual(new byte[]{1,2,3,4,5,6,7,8}),"NTFS fixture sentinel");
        if(mode=="readonly")
        {
            // An open alone may succeed on a read-only VHD. Independently
            // attempt a real write and disk flush on the disposable sentinel,
            // never on a production database.
            int osError=0;
            try
            {
                using var direct=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.ReadWrite,1,FileOptions.WriteThrough);
                direct.WriteByte((byte)(before[0]^0xff));
                direct.Flush(flushToDisk:true);
                Console.WriteLine("READONLY NTFS OS WRITE: unexpectedly succeeded");
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
            {
                osError=ex.HResult&0xffff;
                Console.WriteLine("READONLY NTFS OS WRITE: error="+osError);
                Require(osError is (5 or 19),"expected access denied or write-protect OS error");
            }
            Require(osError!=0,"OS denies write access on read-only NTFS");
            bool denied=false;
            try { using var unexpected=ExportDatabaseLease.Acquire(path,ct); }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
            {
                int leaseError=ex.HResult&0xffff;
                Console.WriteLine("READONLY NTFS LEASE: error="+leaseError);
                // Explicit volume protection yields ERROR_WRITE_PROTECT even if
                // the independent write reports ERROR_ACCESS_DENIED.
                denied=leaseError==osError || leaseError==19;
            }
            Require(denied,"lease rejected with independently observed write denial");
            using(var reopened=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None))
                Require(reopened.Length==before.Length,"readonly rejection releases handle");
        }
        else
        {
            using(var accepted=ExportDatabaseLease.Acquire(path,ct)) { }
            using(var reopened=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                Require(reopened.Length==before.Length,"writable NTFS admission releases handle");
        }
        byte[] after=await File.ReadAllBytesAsync(path,ct);
        Require(before.SequenceEqual(after),"NTFS fixture bytes preserved in every mode");
        Console.WriteLine("NATIVE READONLY NTFS PASS: "+mode);
    }

    // Change only the DACL of the parent-owned synthetic fixture, never production.
    private static async Task VerifyAclDenialAsync(string root,string key)
    {
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        CancellationToken ct=timeout.Token;
        string path=Path.Combine(root,"data","fixture.db");
        var before=await CaptureAsync(root,key,ct);
        byte[] originalHash=SHA256.HashData(await File.ReadAllBytesAsync(path,ct));
        var file=new FileInfo(path);
        using var identity=WindowsIdentity.GetCurrent();
        SecurityIdentifier sid=identity.User ?? throw new InvalidOperationException("Missing fixture user SID");
        const AccessControlSections section=AccessControlSections.Access;
        // NTFS can recompute inherited ACEs and inheritance control flags on
        // a DACL write. Define an explicit, protected baseline on this disposable
        // fixture only, then read back what Windows actually persisted.
        var baseline=new FileSecurity();
        baseline.SetAccessRuleProtection(isProtected:true,preserveInheritance:false);
        baseline.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,AccessControlType.Allow));
        file.SetAccessControl(baseline);
        FileSecurity acl=file.GetAccessControl(section);
        Require(acl.AreAccessRulesProtected && acl.AreAccessRulesCanonical,
            "fixture DACL baseline protected and canonical");
        string originalDacl=acl.GetSecurityDescriptorSddlForm(section);
        using(var initialLease=ExportDatabaseLease.Acquire(path,ct)) { }
        try
        {
            acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.WriteData,AccessControlType.Deny));
            file.SetAccessControl(acl);
            // Reading must still work; the denial must be specifically write access.
            Require(SHA256.HashData(await File.ReadAllBytesAsync(path,ct)).SequenceEqual(originalHash),
                "ACL fixture remains readable and unchanged");
            bool denied=false;
            try { using var unexpected=ExportDatabaseLease.Acquire(path,ct); }
            catch(UnauthorizedAccessException ex) when((ex.HResult&0xffff)==5) { denied=true; }
            Require(denied,"database write DACL rejected with ERROR_ACCESS_DENIED");
        }
        finally
        {
            // Restore from the persisted baseline in a fresh descriptor, not
            // the modified deny-rule object. Keep inheritance disabled.
            var restore=new FileSecurity();
            restore.SetSecurityDescriptorSddlForm(originalDacl,section);
            restore.SetAccessRuleProtection(isProtected:true,preserveInheritance:false);
            file.SetAccessControl(restore);
        }
        FileSecurity restored=file.GetAccessControl(section);
        Require(restored.AreAccessRulesProtected && restored.AreAccessRulesCanonical &&
            restored.GetSecurityDescriptorSddlForm(section)==originalDacl,
            "original database DACL restored exactly");
        using(var recovered=ExportDatabaseLease.Acquire(path,ct)) { }
        Require(SHA256.HashData(await File.ReadAllBytesAsync(path,ct)).SequenceEqual(originalHash),
            "ACL denial and lease retry preserve database bytes");
        RequireSameEvidence(before,await CaptureAsync(root,key,ct),"ACL denial preserves exact export evidence");
    }

    // Exercise real inherited NTFS permissions on a separate disposable child.
    // Never modify the ACL of the live database or its containing directory.
    private static async Task VerifyInheritedAclDenialAsync(string root,string key)
    {
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        CancellationToken ct=timeout.Token;
        var evidence=await CaptureAsync(root,key,ct);
        string folder=Path.Combine(root,"inherited-acl-"+Guid.NewGuid().ToString("N"));
        Require(!Directory.Exists(folder),"inherited ACL fixture initially absent");
        var parent=Directory.CreateDirectory(folder);
        using var identity=WindowsIdentity.GetCurrent();
        SecurityIdentifier sid=identity.User ?? throw new InvalidOperationException("Missing fixture user SID");
        const AccessControlSections section=AccessControlSections.Access;
        string path=Path.Combine(folder,"inherited-fixture.db");
        byte[] sentinel=[11,22,33,44,55,66,77,88];
        try
        {
            var baseline=new DirectorySecurity();
            baseline.SetAccessRuleProtection(isProtected:true,preserveInheritance:false);
            baseline.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,
                PropagationFlags.None,AccessControlType.Allow));
            parent.SetAccessControl(baseline);
            string parentDacl=parent.GetAccessControl(section).GetSecurityDescriptorSddlForm(section);
            await File.WriteAllBytesAsync(path,sentinel,ct);
            var file=new FileInfo(path);
            var original=file.GetAccessControl(section);
            Require(!original.AreAccessRulesProtected && original.AreAccessRulesCanonical,
                "child inherits canonical parent ACL");
            string childDacl=original.GetSecurityDescriptorSddlForm(section);
            using(var accepted=ExportDatabaseLease.Acquire(path,ct)) { }
            try
            {
                var deniedParent=parent.GetAccessControl(section);
                deniedParent.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.WriteData,
                    InheritanceFlags.ObjectInherit,PropagationFlags.InheritOnly,AccessControlType.Deny));
                parent.SetAccessControl(deniedParent);
                // Require actual propagation to the already existing child.
                var child=file.GetAccessControl(section);
                Require(!child.AreAccessRulesProtected && child.AreAccessRulesCanonical &&
                    child.GetAccessRules(false,true,typeof(SecurityIdentifier)).OfType<FileSystemAccessRule>()
                        .Any(rule=>rule.IsInherited && rule.IdentityReference.Equals(sid) &&
                            rule.AccessControlType==AccessControlType.Deny &&
                            (rule.FileSystemRights&FileSystemRights.WriteData)!=0),
                    "inherited write deny ACE propagated to existing child");
                byte[] readable=await File.ReadAllBytesAsync(path,ct);
                Require(sentinel.SequenceEqual(readable),"inherited ACL denial preserves read access");
                bool osDenied=false;
                try { using var direct=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.ReadWrite); }
                catch(UnauthorizedAccessException ex) when((ex.HResult&0xffff)==5) { osDenied=true; }
                Require(osDenied,"independent inherited ACL OS write open denied");
                bool leaseDenied=false;
                try { using var unexpected=ExportDatabaseLease.Acquire(path,ct); }
                catch(UnauthorizedAccessException ex) when((ex.HResult&0xffff)==5) { leaseDenied=true; }
                Require(leaseDenied,"inherited ACL lease denied with ERROR_ACCESS_DENIED");
                using(var readOnly=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None))
                    Require(readOnly.Length==sentinel.Length,"inherited ACL denial releases handle");
            }
            finally
            {
                var restoreParent=new DirectorySecurity();
                restoreParent.SetSecurityDescriptorSddlForm(parentDacl,section);
                restoreParent.SetAccessRuleProtection(isProtected:true,preserveInheritance:false);
                parent.SetAccessControl(restoreParent);
            }
            Require(parent.GetAccessControl(section).GetSecurityDescriptorSddlForm(section)==parentDacl,
                "inherited ACL parent DACL restored exactly");
            Require(file.GetAccessControl(section).GetSecurityDescriptorSddlForm(section)==childDacl,
                "inherited ACL child DACL restored exactly");
            using(var recovered=ExportDatabaseLease.Acquire(path,ct)) { }
            using(var exclusive=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                Require(exclusive.Length==sentinel.Length,"inherited ACL restored admission releases handle");
            byte[] restoredBytes=await File.ReadAllBytesAsync(path,ct);
            Require(sentinel.SequenceEqual(restoredBytes),"inherited ACL recovery preserves sentinel bytes");
        }
        finally { Directory.Delete(folder,recursive:true); }
        RequireSameEvidence(evidence,await CaptureAsync(root,key,ct),
            "inherited ACL fixture preserves exact export evidence");
        Console.WriteLine("NATIVE INHERITED ACL PASS");
    }

    // Test-only cross-bitness kernel exclusion on one isolated encrypted database.
    // The child holds the real production lease; it never opens SQLite or exports.
    internal static async Task RunMixedLeaseAsync()
    {
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(60));
        CancellationToken ct=timeout.Token;
        string opposite=Environment.GetEnvironmentVariable("ALTAMAM_TEST_OPPOSITE_PROBE")??"";
        Require(Path.IsPathFullyQualified(opposite) && File.Exists(opposite),"opposite probe executable exists");
        string root=Path.Combine(Path.GetTempPath(),RootPrefix+Guid.NewGuid().ToString("N"));
        string key=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        Directory.CreateDirectory(root);
        try
        {
            Directory.CreateDirectory(Path.Combine(root,"data"));
            Directory.CreateDirectory(Path.Combine(root,"reports"));
            using(var db=Open(root,key)) { await db.InitializeAsync(); }
            string path=Path.Combine(root,"data","fixture.db");
            Require(CreateHardLink(HardLinkPath(root),path,IntPtr.Zero),"mixed architecture hard link created");
            var before=await CaptureAsync(root,key,ct);
            byte[] hash=SHA256.HashData(await File.ReadAllBytesAsync(path,ct));
            RequireAliasesReacquirable(root,ct);
            using(var initial=ExportDatabaseLease.Acquire(path,ct)) { }
            var start=new ProcessStartInfo(opposite)
            {
                UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true
            };
            start.ArgumentList.Add("--export-mixed-lease-child");
            start.Environment[RootVariable]=root;
            start.Environment[KeyVariable]=key;
            using var child=Process.Start(start)??throw new InvalidOperationException("Cannot start opposite probe");
            Task<string> errors=child.StandardError.ReadToEndAsync();
            try
            {
                string parentBits=Environment.Is64BitProcess?"64":"32";
                string childBits=Environment.Is64BitProcess?"32":"64";
                string? ready=await child.StandardOutput.ReadLineAsync(ct);
                Require(ready=="MIXED LEASE CHILD READY:"+childBits && !child.HasExited,
                    "opposite bitness child holds actual lease");
                bool locked=false;
                try { using var unexpected=ExportDatabaseLease.Acquire(path,ct); }
                catch(IOException ex) when((ex.HResult&0xffff)==33) { locked=true; }
                Require(locked,"mixed architecture canonical ERROR_LOCK_VIOLATION");
                RequireAliasesBlocked(root,ct);
                RequireSameEvidence(before,await CaptureAsync(root,key,ct),"mixed architecture contention preserves evidence");
                Require(!child.HasExited,"opposite holder alive after rejection");
                child.Kill(entireProcessTree:true);
                await child.WaitForExitAsync(ct);
                Require(child.ExitCode!=0,"opposite holder terminated abnormally");
                using(var recovered=ExportDatabaseLease.Acquire(path,ct)) { }
                RequireAliasesReacquirable(root,ct);
                RequireSameEvidence(before,await CaptureAsync(root,key,ct),"mixed architecture reacquisition preserves evidence");
                Require(SHA256.HashData(await File.ReadAllBytesAsync(path,ct)).SequenceEqual(hash),
                    "mixed architecture preserves exact database bytes");
                using(var db=Open(root,key)) Require(db.HasValidIntegrity(),"mixed architecture SQLCipher integrity");
                Console.WriteLine("NATIVE MIXED LEASE PASS: parent="+parentBits+" holder="+childBits);
            }
            finally
            {
                if(!child.HasExited)
                {
                    child.Kill(entireProcessTree:true);
                    Require(child.WaitForExit(10000),"mixed holder cleanup bounded");
                }
                await errors.WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
        finally { Directory.Delete(root,recursive:true); }
    }

    private static void Require(bool condition, string stage)
    {
        if (!condition) throw new InvalidOperationException("Export crash fixture: "+stage);
    }

    private static JsonObject Request() => new()
    {
        ["personId"]="PER-CRASH-FIXTURE",["dateFrom"]="2026-10-01",
        ["dateTo"]="2026-10-31",["siteId"]="",["statusId"]="",["movementType"]=0
    };

    private static AlTamamDbContext Open(string root,string key) =>
        new(Path.Combine(root,"data","fixture.db"),key,useConnectionPooling:false);

    private static async Task<string> PreviewAsync(PersonnelIndividualExcelExportService service, CancellationToken ct)
    {
        var preview=await service.PreviewAsync(Request(),_=>Task.CompletedTask,ct);
        Require(preview.Success,"canonical preview");
        return (preview.Data as JsonObject ??
            throw new InvalidOperationException("Export crash fixture: preview payload is not a JSON object"))
            ["fingerprint"]!.GetValue<string>();
    }

    internal static async Task RunAsync()
    {
        await RunFixtureAsync(groupHolder:false);
        await RunFixtureAsync(groupHolder:true);
        Console.WriteLine("NATIVE EXPORT CRASH PROBE PASS: killed child writing and published evidence verified");
    }

    // Run the existing complete audited crash fixture against an opposite-bitness
    // child. Both contender services execute in the parent as before.
    internal static async Task RunMixedAuditedAsync()
    {
        string opposite=Environment.GetEnvironmentVariable("ALTAMAM_TEST_OPPOSITE_PROBE")??"";
        Require(Path.IsPathFullyQualified(opposite) && File.Exists(opposite),"mixed audited opposite probe exists");
        bool groupHolder=!Environment.Is64BitProcess;
        await RunFixtureAsync(groupHolder,opposite);
        Console.WriteLine(Environment.Is64BitProcess
            ? "NATIVE MIXED AUDITED PASS: parent=64 holder=32 mode=individual"
            : "NATIVE MIXED AUDITED PASS: parent=32 holder=64 mode=group");
    }

    // Complement the accepted mixed holder modes with their exact reverse.
    internal static async Task RunMixedAuditedReverseAsync()
    {
        string opposite=Environment.GetEnvironmentVariable("ALTAMAM_TEST_OPPOSITE_PROBE")??"";
        Require(Path.IsPathFullyQualified(opposite) && File.Exists(opposite),"reverse mixed audited opposite probe exists");
        bool groupHolder=Environment.Is64BitProcess;
        await RunFixtureAsync(groupHolder,opposite);
        Console.WriteLine(Environment.Is64BitProcess
            ? "NATIVE MIXED AUDITED REVERSE PASS: parent=64 holder=32 mode=group"
            : "NATIVE MIXED AUDITED REVERSE PASS: parent=32 holder=64 mode=individual");
    }

    internal static async Task RunFixtureAsync(bool groupHolder,string? opposite=null)
    {
        Console.WriteLine($"NATIVE CRASH STAGE: {DateTimeOffset.UtcNow:O} fixture {(groupHolder?"group":"individual")} started");
        Console.Out.Flush();
        string root=Path.Combine(Path.GetTempPath(),RootPrefix+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string key=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        try
        {
            Directory.CreateDirectory(Path.Combine(root,"data"));
            string reports=Directory.CreateDirectory(Path.Combine(root,"reports")).FullName;
            string priorPath;
            byte[] priorHash;
            using(var db=Open(root,key))
            {
                await db.InitializeAsync();
                using(var connection=db.CreateOpenConnection())
                using(var command=connection.CreateCommand())
                {
                    command.CommandText="""
                        INSERT INTO AppSettings(SettingKey,SettingValue,UpdatedAtUtc)
                        VALUES('PreferredBackupDirectory',$folder,'2026-10-01T00:00:00Z')
                        ON CONFLICT(SettingKey) DO UPDATE SET SettingValue=excluded.SettingValue;
                        INSERT INTO Persons(PersonId,CurrentVisibleName,NormalizedName,
                            CurrentServiceNumberA,NormalizedServiceNumberA,FirstRecordedLocalDate,
                            FirstRecordedAtUtc,OrganizationalStatus,ActiveFlag,RowVersion)
                        VALUES('PER-CRASH-FIXTURE','Crash Fixture','CRASH FIXTURE','932001','932001',
                            '2026-10-01','2026-10-01T00:00:00Z',1,1,1);
                        INSERT INTO PersonIdentityHistory(PersonId,NameSnapshot,ServiceNumberASnapshot,
                            ValidFromLocalDate,ValidToLocalDate,ChangedByUserId,RecordedAtUtc,Reason)
                        VALUES('PER-CRASH-FIXTURE','Crash Fixture','932001','2026-10-01',NULL,
                            'CRASH-FIXTURE-ACTOR','2026-10-01T00:00:00Z','Synthetic crash fixture');
                        INSERT INTO PersonAssignments(AssignmentId,PersonId,SiteId,ValidFromLocalDate,
                            ValidToLocalDate,SourceMovementId,CreatedAtUtc)
                        VALUES('ASG-CRASH-FIXTURE','PER-CRASH-FIXTURE','SITE-UNSPECIFIED',
                            '2026-10-01',NULL,NULL,'2026-10-01T00:00:00Z');
                        """;
                    command.Parameters.AddWithValue("$folder",reports);
                    await command.ExecuteNonQueryAsync();
                }
                var service=new PersonnelIndividualExcelExportService(db);
                var prior=await service.ExportAuditedAsync(Request(),await PreviewAsync(service,CancellationToken.None),
                    _=>Task.FromResult(Actor),CancellationToken.None);
                Require(prior.Success,"prior committed workbook");
                priorPath=(prior.Data as JsonObject ??
                    throw new InvalidOperationException("Export crash fixture: export receipt is not a JSON object"))
                    ["filePath"]!.GetValue<string>();
                priorHash=SHA256.HashData(await File.ReadAllBytesAsync(priorPath));
            }
            // Establish all aliases before any child owns a handle, and prove
            // each is usable without contention. Never create another SQLite DB.
            Require(CreateHardLink(HardLinkPath(root),Path.Combine(root,"data","fixture.db"),IntPtr.Zero),
                "create genuine NTFS hard-link fixture (Win32 "+Marshal.GetLastWin32Error()+")");
            RequireAliasesReacquirable(root,CancellationToken.None);
            await VerifyUnsafeLeasePathsAsync(root,key);
            await VerifyStorageBoundariesAsync(root,key);
            await VerifyAclDenialAsync(root,key);
            await VerifyInheritedAclDenialAsync(root,key);
            string[] before=await ReadAuditHashesAsync(root,key);
            Require(before.Length>0,"prior audit exists");

            // First kill before PrepareAsync, then after verified move and before
            // audit. Preserve the first interrupted file during the second case.
            if(groupHolder) await KillAtBoundaryAsync(root,key,"group-writing",opposite);
            else await KillAtBoundaryAsync(root,key,"writing",opposite);
            string partial=Directory.GetFiles(reports,"*.part").Single();
            byte[] partialHash=SHA256.HashData(await File.ReadAllBytesAsync(partial));
            await VerifyAsync(root,key,priorPath,priorHash,before,1,partial,partialHash,groupHolder);

            if(groupHolder) await KillAtBoundaryAsync(root,key,"group-published",opposite);
            else await KillAtBoundaryAsync(root,key,"published",opposite);
            await VerifyAsync(root,key,priorPath,priorHash,before,2,partial,partialHash,groupHolder);
            Console.WriteLine(groupHolder ? "NATIVE GROUP HOLDER PROBE PASS" : "NATIVE INDIVIDUAL HOLDER PROBE PASS");
        }
        finally { Directory.Delete(root,recursive:true); }
    }

    private static async Task<string[]> ReadAuditHashesAsync(string root,string key)
    {
        using var db=Open(root,key);
        using var connection=db.CreateOpenConnection();
        using var command=connection.CreateCommand();
        command.CommandText="SELECT EventHash FROM AuditEvents ORDER BY rowid;";
        var hashes=new List<string>();
        using var reader=await command.ExecuteReaderAsync();
        while(await reader.ReadAsync()) hashes.Add(reader.GetString(0));
        return hashes.ToArray();
    }

    private static async Task KillAtBoundaryAsync(string root,string key,string stage,string? opposite)
    {
        var start=new ProcessStartInfo(opposite ?? Environment.ProcessPath ??
            throw new InvalidOperationException("Missing test executable path."))
        {
            UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,
            CreateNoWindow=true
        };
        start.ArgumentList.Add("--export-crash-child-"+stage);
        start.Environment[RootVariable]=root;
        start.Environment[KeyVariable]=key;
        using var child=Process.Start(start)??throw new InvalidOperationException("Cannot start test child.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(90));
        Task<string> errors=child.StandardError.ReadToEndAsync();
        string phase="child readiness";
        try
        {
            string expectedBits=(Environment.Is64BitProcess==(opposite is null))?"64":"32";
            bool ready=false,bitnessVerified=false;
            while(await child.StandardOutput.ReadLineAsync(timeout.Token) is string line)
            {
                if(line.StartsWith("EXPORT CRASH CHILD BITS:",StringComparison.Ordinal))
                {
                    Require(!bitnessVerified && line=="EXPORT CRASH CHILD BITS:"+expectedBits,
                        "audited child actual process bitness matches expectation");
                    bitnessVerified=true;
                }
                if(line==Ready+stage){ready=true;break;}
            }
            Require(ready && bitnessVerified && !child.HasExited,"child reached exact interruption boundary");
            Console.WriteLine($"NATIVE CRASH STAGE: {DateTimeOffset.UtcNow:O} {stage} child ready");
            Console.Out.Flush();
            // Give each bounded phase its own budget; never reset an expired token.
            timeout.Token.ThrowIfCancellationRequested();
            phase="contender rejection and child termination";
            timeout.CancelAfter(TimeSpan.FromSeconds(90));
            await VerifyContendersBlockedAsync(root,key,child,timeout.Token);
            child.Kill(entireProcessTree:true);
            await child.WaitForExitAsync(timeout.Token);
            Require(child.ExitCode!=0,"child terminated abnormally");
            timeout.Token.ThrowIfCancellationRequested();
            phase="leased recovery and evidence verification";
            timeout.CancelAfter(TimeSpan.FromSeconds(90));
            await VerifyReacquisitionIsNonmutatingAsync(root,key,timeout.Token);
            Console.WriteLine($"NATIVE CRASH STAGE: {DateTimeOffset.UtcNow:O} {stage} contenders rejected and lease reacquired");
            Console.Out.Flush();
        }
        catch(OperationCanceledException ex) when(timeout.IsCancellationRequested)
        {
            throw new TimeoutException($"Export crash fixture: {stage} timed out during {phase} (90 seconds).",ex);
        }
        finally
        {
            if(!child.HasExited)
            {
                child.Kill(entireProcessTree:true);
                Require(child.WaitForExit(10000),"child cleanup bounded");
            }
            // Drain stderr without echoing synthetic credentials or paths.
            await errors.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    // Capture exact retained evidence, file bytes and the immutable audit
    // chain independently while the child is paused or has exited.
    private sealed record Evidence(string[] Intents, string[] Files, string[] Audits);

    private static async Task<Evidence> CaptureAsync(string root,string key,CancellationToken ct)
    {
        using var db=Open(root,key);
        using var connection=db.CreateOpenConnection();
        using var command=connection.CreateCommand();
        command.CommandText="SELECT SettingKey,SettingValue,UpdatedAtUtc FROM AppSettings WHERE substr(SettingKey,1,length('NativeExportIntent:'))='NativeExportIntent:' ORDER BY SettingKey;";
        var intents=new List<string>();
        using(var rows=await command.ExecuteReaderAsync(ct))
            while(await rows.ReadAsync(ct))
                intents.Add(new JsonArray(rows.GetString(0),rows.GetString(1),rows.GetString(2)).ToJsonString());
        var files=new List<string>();
        foreach(string path in Directory.GetFiles(Path.Combine(root,"reports")).OrderBy(x=>x,StringComparer.Ordinal))
            files.Add(Path.GetFileName(path)+":"+Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(path,ct))));
        return new Evidence(intents.ToArray(),files.ToArray(),await ReadAuditHashesAsync(root,key));
    }

    private static void RequireSameEvidence(Evidence before,Evidence after,string stage)
    {
        Require(before.Intents.SequenceEqual(after.Intents) &&
            before.Files.SequenceEqual(after.Files) && before.Audits.SequenceEqual(after.Audits),stage);
    }

    private static async Task VerifyContendersBlockedAsync(string root,string key,Process holder,CancellationToken ct)
    {
        Require(!holder.HasExited,"independent holder still alive");
        var before=await CaptureAsync(root,key,ct);
        Require(before.Intents.Length>0,"holder has durable intent");
        RequireAliasesBlocked(root,ct);
        RequireSameEvidence(before,await CaptureAsync(root,key,ct),"alias contenders preserved exact evidence");
        using var db=Open(root,key);
        var individual=new PersonnelIndividualExcelExportService(db);
        var group=new PersonnelGroupExcelExportService(db);
        var groupRequest=new JsonObject
        {
            ["personIds"]=new JsonArray("PER-CRASH-FIXTURE"),
            ["dateFrom"]="2026-10-01",["dateTo"]="2026-10-31",
            ["siteId"]="",["statusId"]="",["movementType"]=0
        };
        string individualFingerprint=await PreviewAsync(individual,ct);
        var groupPreview=await group.PreviewAsync(groupRequest,ct);
        Require(groupPreview.Success,"contending group preview valid");
        string groupFingerprint=(groupPreview.Data as JsonObject ??
            throw new InvalidOperationException("Group preview is not JSON"))["fingerprint"]!.GetValue<string>();
        // The real audited services must reject because of the common lease,
        // not an unrelated invalid request, missing folder or denied principal.
        var individualResult=await individual.ExportAuditedAsync(Request(),individualFingerprint,
            _=>Task.FromResult(Actor),ct);
        Require(!individualResult.Success &&
            individualResult.UserMessage?.Contains("تعذر حجز قاعدة البيانات للتصدير الآمن",StringComparison.Ordinal)==true,
            "independent individual contender rejected by database lease");
        RequireSameEvidence(before,await CaptureAsync(root,key,ct),"individual contender preserved exact evidence");
        var groupResult=await group.ExportAuditedAsync(groupRequest,groupFingerprint,
            _=>Task.FromResult(Actor),ct);
        Require(!groupResult.Success &&
            groupResult.UserMessage?.Contains("تعذر حجز قاعدة البيانات للتصدير الآمن",StringComparison.Ordinal)==true,
            "independent group contender rejected by database lease");
        RequireSameEvidence(before,await CaptureAsync(root,key,ct),"group contender preserved exact evidence");
        Require(!holder.HasExited,"holder remained alive through both rejections");
    }

    private static async Task VerifyReacquisitionIsNonmutatingAsync(string root,string key,CancellationToken ct)
    {
        var before=await CaptureAsync(root,key,ct);
        Require(before.Intents.Length>0,"retained evidence after process death");
        using var db=Open(root,key);
        using(var lease=ExportDatabaseLease.Acquire(db.DatabasePath,ct))
        {
            // No mutating reconciliation service exists yet. Acquiring the
            // primitive alone must preserve all evidence and audit rows.
            RequireSameEvidence(before,await CaptureAsync(root,key,ct),"reacquisition alone preserved exact evidence");
            await VerifyLeasedRecoveryReadbackAsync(db,root,key,before,ct);
        }
        RequireSameEvidence(before,await CaptureAsync(root,key,ct),"lease release preserved exact evidence");
        RequireAliasesReacquirable(root,ct);
        RequireSameEvidence(before,await CaptureAsync(root,key,ct),"alias reacquisition preserved exact evidence");
    }

    // Real reader integration under the reacquired lease; no writer or
    // resolution approval is implied by successful readback.
    private static async Task VerifyLeasedRecoveryReadbackAsync(AlTamamDbContext db,
        string root,string key,Evidence before,CancellationToken ct)
    {
        var reader=new ExportPublicationRecoveryReader(db);
        int calls=0;
        var snapshot=await reader.ReadAsync(_=>
        {
            calls++;
            return Task.FromResult(Actor);
        },ct);
        Require(!snapshot.MoreAvailable && snapshot.NextCursor is null &&
            snapshot.Items.Count==before.Intents.Length,
            "leased recovery readback covers exact pending intents");
        foreach(string serialized in before.Intents)
        {
            var row=JsonNode.Parse(serialized)!.AsArray();
            var record=JsonNode.Parse(row[1]!.GetValue<string>())!.AsObject();
            string id=record["id"]!.GetValue<string>();
            string mode=record["mode"]!.GetValue<string>();
            string name=Path.GetFileName(record["destination"]!.GetValue<string>());
            string state=record["state"]!.GetValue<string>();
            Require(state is "writing" or "prepared","leased readback retained valid journal state");
            var expected=state=="writing"?ExportRecoveryObservation.WritingEvidence:
                ExportRecoveryObservation.MatchingPublication;
            Require(snapshot.Items.Count(item=>item.OperationId==id && item.Mode==mode &&
                item.FileName==name && item.Observation==expected)==1,
                "leased recovery matches each genuine interrupted operation");
        }
        Require(calls>=2,"leased recovery resolves principal repeatedly");
        RequireSameEvidence(before,await CaptureAsync(root,key,ct),
            "authorized leased recovery readback preserves evidence");
        // Replace the live session at the final authorization callback after
        // inspection. The real reader must not expose even a valid snapshot.
        var replacement=new BridgePrincipal(Actor.UserId,Actor.Username,Actor.Role,
            "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb");
        int replacedCalls=0;
        bool replacedDenied=false;
        try
        {
            await reader.ReadAsync(_=>Task.FromResult(++replacedCalls>=calls?replacement:Actor),ct);
        }
        catch(UnauthorizedAccessException ex) when(ex.Message=="Export reconciliation principal changed.")
        { replacedDenied=true; }
        Require(replacedDenied && replacedCalls==calls,"leased recovery rejects late session replacement");
        RequireSameEvidence(before,await CaptureAsync(root,key,ct),
            "replaced leased recovery session preserves evidence");
        using var cancelled=CancellationTokenSource.CreateLinkedTokenSource(ct);
        cancelled.Cancel();
        bool cancelledDenied=false;
        try { await reader.ReadAsync(_=>Task.FromResult(Actor),cancelled.Token); }
        catch(OperationCanceledException ex) when(ex.CancellationToken==cancelled.Token)
        { cancelledDenied=true; }
        Require(cancelledDenied,"leased recovery rejects cancelled readback");
        RequireSameEvidence(before,await CaptureAsync(root,key,ct),
            "cancelled leased recovery readback preserves evidence");
        await VerifyLeasedStaleEvidenceAsync(db,root,key,before,snapshot,ct);
        Console.WriteLine("NATIVE LEASED RECOVERY READBACK PASS");
    }

    // Change only one synthetic durable intent during the reader's
    // post-observation authorization. The reader must suppress stale data.
    // Restore the exact test value in finally; production has no such writer.
    private static async Task VerifyLeasedStaleEvidenceAsync(AlTamamDbContext db,
        string root,string key,Evidence before,ExportRecoverySnapshot baseline,CancellationToken ct)
    {
        var first=baseline.Items.First();
        var row=before.Intents.Select(value=>JsonNode.Parse(value)!.AsArray())
            .Single(value=>JsonNode.Parse(value[1]!.GetValue<string>())!["id"]!.GetValue<string>()==first.OperationId);
        string settingKey=row[0]!.GetValue<string>();
        string original=row[1]!.GetValue<string>();
        string timestamp=row[2]!.GetValue<string>();
        var record=JsonNode.Parse(original)!.AsObject();
        // A valid but different fingerprint changes evidence without moving any file.
        string fingerprint=record["fingerprint"]!.GetValue<string>();
        record["fingerprint"]=(fingerprint[0]=='a'?"b":"a")+fingerprint[1..];
        string changed=record.ToJsonString();
        Require(changed!=original,"synthetic changed intent differs from original");
        async Task ReplaceAsync(string expected,string replacement,CancellationToken token)
        {
            using var connection=db.CreateOpenConnection();
            using var command=connection.CreateCommand();
            command.CommandText="""
                UPDATE AppSettings SET SettingValue=$replacement
                WHERE SettingKey=$key AND SettingValue=$expected AND UpdatedAtUtc=$timestamp;
                """;
            command.Parameters.AddWithValue("$replacement",replacement);
            command.Parameters.AddWithValue("$key",settingKey);
            command.Parameters.AddWithValue("$expected",expected);
            command.Parameters.AddWithValue("$timestamp",timestamp);
            Require(await command.ExecuteNonQueryAsync(token)==1,"synthetic intent exact compare-and-swap");
        }
        int calls=0;
        bool changedApplied=false;
        try
        {
            var reader=new ExportPublicationRecoveryReader(db);
            var stale=await reader.ReadAsync(async token=>
            {
                if(++calls==3)
                {
                    await ReplaceAsync(original,changed,token);
                    changedApplied=true;
                }
                return Actor;
            },ct);
            Require(changedApplied,"synthetic intent changed after observation");
            Require(stale.Items.Count==baseline.Items.Count && !stale.MoreAvailable &&
                stale.NextCursor is null,"stale leased readback retains pagination shape");
            var staleRow=stale.Items.Single(item=>item.OperationId==first.OperationId);
            Require(staleRow.Observation==ExportRecoveryObservation.Unavailable &&
                staleRow.Mode.Length==0 && staleRow.FileName.Length==0,
                "leased stale evidence suppresses filename and mode");
            Require(stale.Items.Where(item=>item.OperationId!=first.OperationId).SequenceEqual(
                baseline.Items.Where(item=>item.OperationId!=first.OperationId)),
                "leased stale evidence does not hide independent intents");
            var during=await CaptureAsync(root,key,ct);
            Require(before.Files.SequenceEqual(during.Files) && before.Audits.SequenceEqual(during.Audits) &&
                during.Intents.Length==before.Intents.Length &&
                during.Intents.Count(item=>!before.Intents.Contains(item))==1,
                "stale readback preserves files audits and all unrelated intents");
            var fresh=await reader.ReadAsync(_=>Task.FromResult(Actor),ct);
            Require(fresh.Items.SequenceEqual(baseline.Items),
                "fresh leased readback accepts reobserved valid evidence");
        }
        finally
        {
            if(changedApplied) await ReplaceAsync(changed,original,CancellationToken.None);
        }
        RequireSameEvidence(before,await CaptureAsync(root,key,ct),
            "leased stale fixture restores exact durable evidence");
        Console.WriteLine("NATIVE LEASED STALE EVIDENCE PASS");
    }

    internal static async Task RunChildAsync(string stage)
    {
        string root=Environment.GetEnvironmentVariable(RootVariable)??"";
        string key=Environment.GetEnvironmentVariable(KeyVariable)??"";
        // Only the parent-owned synthetic fixture directory is accepted.
        string name=Path.GetFileName(root);
        Require(Path.IsPathFullyQualified(root) && name.StartsWith(RootPrefix,StringComparison.Ordinal) &&
            Guid.TryParseExact(name[RootPrefix.Length..],"N",out _) &&
            string.Equals(Path.GetDirectoryName(root),Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())),
                StringComparison.OrdinalIgnoreCase) &&
            key.Length==64 && key.All(char.IsAsciiHexDigit) &&
            File.Exists(Path.Combine(root,"data","fixture.db")) &&
            Directory.Exists(Path.Combine(root,"reports")) &&
            stage is ("writing" or "published" or "group-writing" or "group-published" or "mixed-lease"),"child fixture scope");
        if(stage=="mixed-lease")
        {
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(90));
            using var lease=ExportDatabaseLease.Acquire(Path.Combine(root,"data","fixture.db"),timeout.Token);
            Console.WriteLine("MIXED LEASE CHILD READY:"+(Environment.Is64BitProcess?"64":"32"));
            Console.Out.Flush();
            await Task.Delay(Timeout.Infinite,timeout.Token);
            throw new InvalidOperationException("Mixed holder unexpectedly returned");
        }
        using var db=Open(root,key);
        string reports=Path.Combine(root,"reports");
        bool groupHolder=stage.StartsWith("group-",StringComparison.Ordinal);
        bool writing=stage is "writing" or "group-writing";
        var prior=Directory.GetFiles(reports).ToHashSet(StringComparer.OrdinalIgnoreCase);
        async Task<BridgePrincipal> Resolve(CancellationToken ct)
        {
            string pattern=writing?"*.part":"*.xlsx";
            if(Directory.GetFiles(reports,pattern).Any(path=>!prior.Contains(path)))
            {
                // At this callback the writer has closed its temporary stream,
                // or the verified publication has moved but audit has not begun.
                Console.WriteLine("EXPORT CRASH CHILD BITS:"+(Environment.Is64BitProcess?"64":"32"));
                Console.WriteLine(Ready+stage);
                Console.Out.Flush();
                await Task.Delay(Timeout.Infinite,ct);
            }
            return Actor;
        }
        if(groupHolder)
        {
            var group=new PersonnelGroupExcelExportService(db);
            var request=new JsonObject
            {
                ["personIds"]=new JsonArray("PER-CRASH-FIXTURE"),
                ["dateFrom"]="2026-10-01",["dateTo"]="2026-10-31",
                ["siteId"]="",["statusId"]="",["movementType"]=0
            };
            var preview=await group.PreviewAsync(request,CancellationToken.None);
            Require(preview.Success,"group holder preview valid");
            string fingerprint=(preview.Data as JsonObject ??
                throw new InvalidOperationException("Group holder preview is not JSON"))["fingerprint"]!.GetValue<string>();
            await group.ExportAuditedAsync(request,fingerprint,Resolve,CancellationToken.None);
        }
        else
        {
            var service=new PersonnelIndividualExcelExportService(db);
            string fingerprint=await PreviewAsync(service,CancellationToken.None);
            await service.ExportAuditedAsync(Request(),fingerprint,Resolve,CancellationToken.None);
        }
        throw new InvalidOperationException("Child unexpectedly returned from export.");
    }

    private static async Task VerifyAsync(string root,string key,string priorPath,byte[] priorHash,
        string[] before,int expected,string partial,byte[] partialHash,bool groupHolder)
    {
        using var db=Open(root,key);
        Require(db.HasValidIntegrity(),"reopened SQLCipher integrity");
        Require((await ReadAuditHashesAsync(root,key)).SequenceEqual(before),"exact prior audit chain unchanged");
        Require(SHA256.HashData(await File.ReadAllBytesAsync(priorPath)).SequenceEqual(priorHash),"prior workbook intact");
        Require(SHA256.HashData(await File.ReadAllBytesAsync(partial)).SequenceEqual(partialHash),"interrupted partial intact");
        var snapshot=await new ExportPublicationRecoveryReader(db).ReadAsync(_=>Task.FromResult(Actor),CancellationToken.None);
        Require(snapshot.Items.Count==expected && !snapshot.MoreAvailable,"exact pending intent count");
        Require(snapshot.Items.Count(x=>x.Observation==ExportRecoveryObservation.WritingEvidence)==1,
            "writing intent classified without active registration");
        Require(snapshot.Items.Count(x=>x.Observation==ExportRecoveryObservation.MatchingPublication)==expected-1,
            "prepared publication classified by verified SHA256");
        string reports=Path.Combine(root,"reports");
        Require(Directory.GetFiles(reports).Length==expected+1,"only prior and interrupted files remain");
        using var connection=db.CreateOpenConnection();
        using var command=connection.CreateCommand();
        command.CommandText="SELECT SettingValue FROM AppSettings WHERE SettingKey LIKE 'NativeExportIntent:%';";
        using var rows=await command.ExecuteReaderAsync();
        int count=0;
        while(await rows.ReadAsync())
        {
            var record=JsonNode.Parse(rows.GetString(0))!.AsObject();
            string path=record["destination"]!.GetValue<string>();
            Require(record["mode"]!.GetValue<string>()==(groupHolder?"nativeGroup":"nativeIndividual"),
                "interrupted intent mode matches actual holder");
            Require(string.Equals(Path.GetDirectoryName(path),reports,StringComparison.OrdinalIgnoreCase),"intent scoped to fixture");
            if(record["state"]!.GetValue<string>()=="writing")
                Require(path+".part"==partial && record["sha256"] is null && !File.Exists(path),"writing evidence retained");
            else
            {
                Require(record["state"]!.GetValue<string>()=="prepared" && File.Exists(path) && !File.Exists(path+".part"),
                    "prepared evidence retained");
                Require(Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(path))).ToLowerInvariant()
                    ==record["sha256"]!.GetValue<string>(),"published bytes match durable digest");
                using var zip=ZipFile.OpenRead(path);
                Require(zip.Entries.Count(e=>e.FullName.StartsWith("xl/worksheets/sheet") &&
                    e.FullName.EndsWith(".xml"))==(groupHolder?4:9),"genuine mode-specific workbook retained");
            }
            count++;
        }
        Require(count==expected,"all retained intents read independently");
    }
}
