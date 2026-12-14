# Native dependency provisioning

HLSX uses pinned Slang and DXC builds for Windows x64 and glibc-based Linux x64. Native compilation is separate from managed source builds. The .NET 10 SDK is required for the provisioning tool. Windows DXC requires the [Microsoft Visual C++ x64 Redistributable](https://aka.ms/vc14/vc_redist.x64.exe), installed directly from Microsoft.

## Native archives

Place the exact archives for your platform under `artifacts/native/<rid>/`:

| Component | RID | Pinned archive | SHA-256 |
|---|---|---|---|
| Slang 2026.14.1 | win-x64 | hlsx-slang-2026.14.1-win-x64.zip | ad7ccbe75b688d7b0b66718980878fdf12f7a592960f848e7e3003449a835a43 |
| Slang 2026.14.1 | linux-x64 | hlsx-slang-2026.14.1-linux-x64-glibc-2.28.tar.gz | b2799899a29c81fb07c6c4ed964bddc1098e3f5b43de54d51170691c8fd63794 |
| DXC 1.9.2602.24 | win-x64 | hlsx-dxc-1.9.2602.24-win-x64.zip | 3b45774298695a7a63fd12266eae55f366fbb50518d2334c9be34c154722b5b2 |
| DXC 1.9.2602.24 | linux-x64 | hlsx-dxc-1.9.2602.24-linux-x64-glibc-2.28-gcc14-fix.tar.gz | 3ee0b2ce1f8631725f935e896089a81ca5e709b9b38cb7da73dabf8d13406474 |

The archives are not tracked in Git. Public download locations are not yet configured. These hashes identify exact build artifacts, not arbitrary builds of the same upstream version. Do not substitute upstream binaries for the patched or corrected builds.

See [Slang build provenance](Slang-Release-Build.md) and [DXC build provenance](DXC-Release-Build.md).

## Install and build

From the repository root:

```sh
dotnet run --file tools/ProvisionNative.cs -- --verify-archives
dotnet run --file tools/ProvisionNative.cs
dotnet run --file tools/ProvisionNative.cs -- --verify
dotnet build HLSX.sln -c Release -p:HlsxNativeRuntimeMode=Provisioned
dotnet test HLSX.sln -c Release -p:HlsxNativeRuntimeMode=Provisioned
```

The provisioner verifies archive hashes before extraction, checks architecture and inventory, and stages the native payload under `native/provisioned/payloads/<rid>/`. Linux DXC retains its `bin/` and `lib/` layout. Optional Slang CPU LLVM is excluded. Windows DXC uses the integrated validator. The original notices and supplemental Windows Slang notices are retained.

Use `--replace` to replace a stale payload after stopping active builds and consumers. The previous installation is retained under `native/provisioned/retired/`. Use `--self-test` for offline provisioning logic tests; this does not execute compilers.

`HlsxNativeRuntimeMode=Provisioned` uses the SDK's portable RID or the explicit `RuntimeIdentifier`; unsupported targets fail rather than being mapped to x64. The default `Existing` mode supports a manually supplied `SlangRuntimeRoot`. The runtime output location is `Toolchains/Slang/runtime`. Do not mix runtime modes in the same build output.

For mandatory native tests, set `HLSX_REQUIRE_CLI_NATIVE_TESTS=1` and `HLSX_REQUIRE_CLI_DXIL_TESTS=1` in the test environment. Clear `SHADERUI_SLANGC` and `HLSX_DXC_DIRECTORY` overrides when qualifying the provisioned payload. DXBC is Windows-only. Native compilation tests do not validate GPU rendering.

The pinned Slang `slang_loadModuleFromSource` API returns a session-owned, borrowed module pointer. HLSX does not release that borrowed reference. The remaining native interfaces retain their documented ownership and cleanup.

Native binaries and third-party notices remain subject to their applicable licenses. See [Third-party notices](THIRD_PARTY_NOTICES.md).
