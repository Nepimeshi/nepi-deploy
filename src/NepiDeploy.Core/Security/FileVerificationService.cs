using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;

namespace NepiDeploy.Core.Security;

public sealed class FileVerificationResult
{
    public string FilePath { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public bool? Sha256Matched { get; set; }
    public SignatureStatus SignatureStatus { get; set; } = SignatureStatus.NotChecked;
    public string? SignerSubject { get; set; }
    public string? SignerIssuer { get; set; }
    public string? CertificateThumbprint { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<string> Warnings { get; set; } = new();
}

/// <summary>
/// Streaming SHA-256 verification and native Win32 WinVerifyTrust Authenticode signature checking.
/// </summary>
public static class FileVerificationService
{
    private const uint WTD_UI_NONE = 2;
    private const uint WTD_REVOKE_NONE = 0;
    private const uint WTD_CHOICE_FILE = 1;
    private const uint WTD_STATEACTION_VERIFY = 1;
    private const uint WTD_STATEACTION_CLOSE = 2;
    private const uint WTD_CACHE_ONLY_URL_RETRIEVAL = 0x00000004;

    private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 =
        new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public string? pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
    private static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID, ref WINTRUST_DATA pWVTData);

    public static bool IsRunningAsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static async Task<string> ComputeSha256Async(string filePath, CancellationToken ct = default)
    {
        using var sha256 = SHA256.Create();
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 65536, useAsync: true);
        var hash = await sha256.ComputeHashAsync(stream, ct).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static async Task<FileVerificationResult> VerifyFileAsync(
        string filePath,
        string? expectedSha256 = null,
        string? expectedPublisherHint = null,
        bool checkAuthenticode = true,
        bool offlineMode = false,
        CancellationToken ct = default,
        string? logicalFileName = null)
    {
        var result = new FileVerificationResult { FilePath = filePath };
        if (!File.Exists(filePath))
        {
            result.Summary = "File does not exist.";
            result.Warnings.Add("Target file was not found on disk.");
            return result;
        }

        var fi = new FileInfo(filePath);
        result.FileSizeBytes = fi.Length;
        result.Sha256 = await ComputeSha256Async(filePath, ct).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(expectedSha256))
        {
            var normalizedExpected = expectedSha256.Trim().ToLowerInvariant();
            result.Sha256Matched = string.Equals(result.Sha256, normalizedExpected, StringComparison.OrdinalIgnoreCase);
            if (result.Sha256Matched == false)
            {
                result.Warnings.Add($"SHA-256 mismatch! Expected {normalizedExpected}, computed {result.Sha256}.");
            }
        }

        var ext = Path.GetExtension(string.IsNullOrWhiteSpace(logicalFileName) ? filePath : logicalFileName).ToLowerInvariant();
        bool isSignableWindowsBinary = ext is ".exe" or ".msi" or ".msix" or ".cab" or ".dll" or ".ps1" or ".cat";

        if (checkAuthenticode && isSignableWindowsBinary)
        {
            VerifyAuthenticode(filePath, expectedPublisherHint, offlineMode, result);
        }
        else
        {
            result.SignatureStatus = SignatureStatus.NotApplicable;
        }

        result.Summary = BuildSummary(result);
        return result;
    }

    private static void VerifyAuthenticode(string filePath, string? expectedPublisherHint, bool offlineMode, FileVerificationResult result)
    {
        IntPtr fileInfoPtr = IntPtr.Zero;
        try
        {
            var fileInfo = new WINTRUST_FILE_INFO
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(),
                pcwszFilePath = filePath,
                hFile = IntPtr.Zero,
                pgKnownSubject = IntPtr.Zero
            };
            fileInfoPtr = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
            Marshal.StructureToPtr(fileInfo, fileInfoPtr, false);

            var data = new WINTRUST_DATA
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
                dwUIChoice = WTD_UI_NONE,
                fdwRevocationChecks = WTD_REVOKE_NONE,
                dwUnionChoice = WTD_CHOICE_FILE,
                pFile = fileInfoPtr,
                dwStateAction = WTD_STATEACTION_VERIFY,
                // In offline mode, strictly prevent WinVerifyTrust from making CRL/OCSP network requests!
                dwProvFlags = offlineMode ? WTD_CACHE_ONLY_URL_RETRIEVAL : 0u
            };

            int hr = WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref data);

            data.dwStateAction = WTD_STATEACTION_CLOSE;
            WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref data);

            TryReadCertificateMetadata(filePath, result);

            if (hr == 0)
            {
                if (!string.IsNullOrWhiteSpace(expectedPublisherHint) &&
                    !string.IsNullOrWhiteSpace(result.SignerSubject) &&
                    !result.SignerSubject.Contains(expectedPublisherHint, StringComparison.OrdinalIgnoreCase))
                {
                    result.SignatureStatus = SignatureStatus.ValidSignedPublisherMismatch;
                    result.Warnings.Add($"Signed by '{result.SignerSubject}', expected publisher matching '{expectedPublisherHint}'.");
                }
                else
                {
                    result.SignatureStatus = SignatureStatus.ValidSigned;
                }
            }
            else if ((uint)hr == 0x800B0100) // TRUST_E_NOSIGNATURE
            {
                result.SignatureStatus = SignatureStatus.Unsigned;
                result.Warnings.Add("File has no Authenticode digital signature.");
            }
            else
            {
                result.SignatureStatus = SignatureStatus.InvalidOrTampered;
                result.Warnings.Add($"Authenticode verification failed (WinVerifyTrust HRESULT 0x{hr:X8}).");
            }
        }
        catch (Exception ex)
        {
            result.SignatureStatus = SignatureStatus.NotChecked;
            result.Warnings.Add($"Signature check error: {ex.Message}");
        }
        finally
        {
            if (fileInfoPtr != IntPtr.Zero)
                Marshal.FreeHGlobal(fileInfoPtr);
        }
    }

    private static void TryReadCertificateMetadata(string filePath, FileVerificationResult result)
    {
        try
        {
#pragma warning disable SYSLIB0057
            using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(filePath));
#pragma warning restore SYSLIB0057
            result.SignerSubject = cert.GetNameInfo(X509NameType.SimpleName, false);
            if (string.IsNullOrWhiteSpace(result.SignerSubject))
                result.SignerSubject = cert.Subject;
            result.SignerIssuer = cert.Issuer;
            result.CertificateThumbprint = cert.Thumbprint;
        }
        catch
        {
            // File may be unsigned or non-PE
        }
    }

    private static string BuildSummary(FileVerificationResult r)
    {
        var parts = new List<string>();
        if (r.Sha256Matched == true) parts.Add("SHA-256 Verified");
        else if (r.Sha256Matched == false) parts.Add("SHA-256 MISMATCH");
        else parts.Add("SHA-256 Computed");

        parts.Add(r.SignatureStatus switch
        {
            SignatureStatus.ValidSigned => $"Signed ({r.SignerSubject ?? "Trusted Publisher"})",
            SignatureStatus.ValidSignedPublisherMismatch => $"Signed — Publisher Mismatch ({r.SignerSubject})",
            SignatureStatus.Unsigned => "Unsigned",
            SignatureStatus.InvalidOrTampered => "INVALID SIGNATURE",
            SignatureStatus.NotApplicable => "Archive/Media",
            _ => "Signature Not Checked"
        });

        return string.Join(" | ", parts);
    }
}
