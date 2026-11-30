# Contributing to Nepi Deploy

Contributions that improve reliability, official source adapters, package manifests, hardware detection, or low-RAM performance are welcome!

## Strict Repository Rules

- **Official Sources Only:** Never submit manifests pointing to unofficial mirrors, third-party APK sites, repacks, or modified binaries.
- **No Licensing Bypasses:** Never submit activation tools, cracks, patches, KMS emulators, or product keys.
- **Accurate Licensing Metadata:** Every package manifest must accurately classify personal vs. commercial usage permissions and include the publisher's license URL.
- **Lightweight Native First:** Avoid adding heavy UI frameworks, embedded browsers, or background polling timers.

## Adding a Package Manifest

1. Add a structured JSON manifest in `Data/Catalog/` (or in `src/NepiDeploy.Catalog/BuiltInCatalogDefinitions.*.cs`).
2. Assign the exact `PackageType` (`ExeInstaller`, `MsiInstaller`, `MsixPackage`, `PortableZip`, `PortableExe`, `OfficeDeploymentTool`, `GraphicsDriver`, `BootableIso`, `AndroidApk`, or `DiagnosticBenchmark`).
3. Supply validated package-specific silent arguments and independent `VerificationRule` checks.

## Running Tests Before Submitting a PR

```powershell
dotnet test NepiDeploy.sln -c Release
.\scripts\build-release.ps1
```
