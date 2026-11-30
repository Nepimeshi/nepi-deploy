# Security Policy

## Supported Versions

| Version | Supported |
| --- | --- |
| `1.x` | Yes |

## Security Design Principles

Nepi Deploy is designed to operate safely on third-party school, office, and enterprise computers:

1. **Official Sources Only:** Automated source adapters resolve packages exclusively from official publisher endpoints (Microsoft, Mozilla, Google, Eclipse Adoptium, VideoLAN, 7-Zip, GitHub Releases, PdaNet official). Unofficial repacks, mirror aggregators, cracks, or unauthorized activation tools are strictly prohibited.
2. **Integrity & Digital Signature Verification:**
   - Streaming SHA-256 checksums are computed for every downloaded and imported file and checked against authoritative publisher hashes where published.
   - Windows PE/MSI packages are verified using native Win32 `WinVerifyTrust` Authenticode checks and publisher certificate inspection.
   - Partial downloads stay in `Data/Temp/*.part` and are promoted to `Data/Packages/` only after verification succeeds.
3. **Strict Offline Mode Isolation (Mode B):**
   - When Mode B (Offline Technician Mode) is active, all outbound download/adapter requests are blocked at the service layer and `WinVerifyTrust` is invoked with `WTD_CACHE_ONLY_URL_RETRIEVAL`.
4. **Zero Credential Collection & Zero Telemetry:**
   - Nepi Deploy never stores customer passwords, domain credentials, activation keys, or recovery keys.
   - Hardware and installation reports remain strictly local inside the portable `Reports/` folder and are never uploaded.
5. **Safe-by-Default Technician Guardrails:**
   - Stress benchmarks (FurMark, OCCT, Prime95, Cinebench), DDU, bootable ISOs, and Android APKs are blocked from running silently in automated installation queues.
   - Graphics drivers undergo hardware vendor (PCI Vendor ID) and OS architecture compatibility checks before installation.
   - Network discovery tools never scan automatically.

## Reporting a Vulnerability

If you discover a security vulnerability in Nepi Deploy (such as a tampered source adapter, path traversal, command-injection risk, or verification bypass):

- **Do not** open a public issue with exploit details.
- Report privately via **GitHub Security Advisories** on `Nepimeshi/nepi-deploy` or email **nepigits@gmail.com** with:
  - A clear description of the vulnerability and affected component/file.
  - Steps to reproduce or proof of concept.
  - Suggested mitigation if available.

We aim to acknowledge reports within 72 hours and publish verified fixes promptly.
