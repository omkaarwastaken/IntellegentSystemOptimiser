using System;
using System.Runtime.InteropServices;
using UtilitySuite.Shared.Common;

namespace UtilitySuite.Shared.CodeSigning
{
    // P/Invoke wrapper around WinVerifyTrust (wintrust.dll) - the same API Windows itself uses for Authenticode
    // verification. Struct marshaling for WinTrust is notoriously fiddly; this follows Microsoft's documented
    // sample layout.
    //
    // CONFIRMED (empirically, on a real Windows 11 machine) gap: WTD_CHOICE_FILE only checks a file's own
    // EMBEDDED signature. Many legitimate Windows system/UWP binaries - sihost.exe, notepad.exe, SearchHost.exe,
    // and others - carry no embedded signature at all and are instead validated against the OS's signing
    // catalog (.cat) database, the same way a driver is. WinVerifyTrust does NOT fall back to the catalog
    // database for a plain WTD_CHOICE_FILE call; that requires a separate, much more involved P/Invoke surface
    // (CryptCATAdminAcquireContext2/CryptCATAdminCalcHashFromFileHandle2/CryptCATAdminEnumCatalogFromHash +
    // WTD_CHOICE_CATALOG) to find and pass the right catalog. Rather than hand-roll that second fragile P/Invoke
    // surface, the TRUST_E_NOSIGNATURE case (and only that case - a file that already has a signature, even an
    // untrusted one, cannot also be catalog-signed) falls back to the OS's own `Get-AuthenticodeSignature`
    // cmdlet, which already implements the catalog lookup correctly. Verified against sihost.exe, notepad.exe,
    // and SearchHost.exe, which the raw P/Invoke-only path reported as "Not signed" despite Get-AuthenticodeSignature
    // (and PowerShell's own IsOSBinary flag) confirming they carry a valid, trusted Microsoft catalog signature.
    // Sources:
    //  https://learn.microsoft.com/en-us/windows/win32/api/wintrust/nf-wintrust-winverifytrust
    //  https://learn.microsoft.com/en-us/windows/win32/seccrypto/example-c-program--verifying-the-signature-of-a-pe-file
    public class AuthenticodeSignatureVerifier : IAuthenticodeSignatureVerifier
    {
        private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

        private const uint WTD_UI_NONE = 2;
        private const uint WTD_REVOKE_NONE = 0;
        private const uint WTD_CHOICE_FILE = 1;
        private const uint WTD_STATEACTION_VERIFY = 1;
        private const uint WTD_STATEACTION_CLOSE = 2;
        private const int TRUST_E_NOSIGNATURE = unchecked((int)0x800B0100);
        private const int TRUST_E_SUBJECT_NOT_TRUSTED = unchecked((int)0x800B0004);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_FILE_INFO
        {
            public uint cbStruct;
            public string pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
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
            public IntPtr pwszURLReference;
            public uint dwProvFlags;
            public uint dwUIContext;
            public IntPtr pSignatureSettings;
        }

        [DllImport("wintrust.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID, ref WINTRUST_DATA pWVTData);

        public SignatureCheckResult Verify(string filePath)
        {
            var fileInfo = new WINTRUST_FILE_INFO
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(),
                pcwszFilePath = filePath,
                hFile = IntPtr.Zero,
                pgKnownSubject = IntPtr.Zero
            };

            var fileInfoPtr = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());

            try
            {
                Marshal.StructureToPtr(fileInfo, fileInfoPtr, false);

                var trustData = new WINTRUST_DATA
                {
                    cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
                    dwUIChoice = WTD_UI_NONE,
                    fdwRevocationChecks = WTD_REVOKE_NONE,
                    dwUnionChoice = WTD_CHOICE_FILE,
                    pFile = fileInfoPtr,
                    dwStateAction = WTD_STATEACTION_VERIFY
                };

                var result = WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref trustData);

                // Always close the state handle to free resources, regardless of the verify result.
                trustData.dwStateAction = WTD_STATEACTION_CLOSE;
                WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref trustData);

                return result switch
                {
                    0 => new SignatureCheckResult { IsSigned = true, IsTrusted = true, Message = "Valid, trusted Authenticode signature." },
                    TRUST_E_NOSIGNATURE => CheckCatalogSignature(filePath),
                    TRUST_E_SUBJECT_NOT_TRUSTED => new SignatureCheckResult { IsSigned = true, IsTrusted = false, Message = "Signed, but the signer is not trusted." },
                    _ => new SignatureCheckResult { IsSigned = false, IsTrusted = false, Message = $"Signature could not be verified (0x{result:X8})." }
                };
            }
            finally
            {
                Marshal.FreeHGlobal(fileInfoPtr);
            }
        }

        // Only reached for TRUST_E_NOSIGNATURE - i.e. the file carries no embedded Authenticode signature at
        // all, which is exactly the situation a catalog-signed file (no embedded signature, validated instead
        // against a separate .cat file registered with the OS) presents. See the class-level comment.
        private static SignatureCheckResult CheckCatalogSignature(string filePath)
        {
            try
            {
                var (exitCode, stdOut, _) = ProcessRunner.Run(
                    "powershell.exe",
                    new[]
                    {
                        "-NoProfile", "-Command",
                        // Must be wrapped in a script block (& { ... }) - a bare statement list passed to
                        // -Command does NOT bind trailing command-line arguments to $args; PowerShell instead
                        // tries to parse the extra argument as more script text and fails (confirmed empirically:
                        // this exact bare form throws "Unexpected token" and exits non-zero on every call).
                        "& { $s = Get-AuthenticodeSignature -LiteralPath $args[0]; " +
                        "\"$($s.Status)|$($s.SignerCertificate.Subject)\" }",
                        filePath
                    },
                    timeoutMs: 10000);

                if (exitCode != 0 || string.IsNullOrWhiteSpace(stdOut))
                {
                    return new SignatureCheckResult { IsSigned = false, IsTrusted = false, Message = "Not signed." };
                }

                var parts = stdOut.Trim().Split('|', 2);
                var status = parts[0].Trim();
                var signer = parts.Length > 1 ? parts[1].Trim() : string.Empty;

                return status switch
                {
                    "Valid" => new SignatureCheckResult
                    {
                        IsSigned = true,
                        IsTrusted = true,
                        SignerName = string.IsNullOrWhiteSpace(signer) ? null : signer,
                        Message = "Valid, trusted catalog signature."
                    },
                    "NotSigned" => new SignatureCheckResult { IsSigned = false, IsTrusted = false, Message = "Not signed." },
                    _ => new SignatureCheckResult { IsSigned = true, IsTrusted = false, Message = $"Signed, but not trusted (catalog status: {status})." }
                };
            }
            catch
            {
                // PowerShell unavailable or the call failed - fall back to the original, honest answer
                // rather than guessing trust either way.
                return new SignatureCheckResult { IsSigned = false, IsTrusted = false, Message = "Not signed." };
            }
        }
    }
}
