# Third-party notices

HLSX's MIT license covers its first-party code. Dependencies and the retained Slang patch are governed by their respective licenses. Original collected license texts and source identities are in [`third-party/`](third-party/). The dependency versions below describe the current build configuration; not every dependency is linked into every output.

| Dependency | Version | License / attribution |
| --- | --- | --- |
| SyntaxTools | 0.1.0-preview.1 | MIT; [source](https://github.com/Hex-Coded/SyntaxTools) |
| Slang | 2026.14.1, patched | Apache-2.0 WITH LLVM-exception; [source](https://github.com/shader-slang/slang) |
| DXC | 1.9.2602.24, source-built | Upstream DXC and component licenses; [source](https://github.com/microsoft/DirectXShaderCompiler) |
| Silk.NET.SPIRV.Cross.Native | 2.23.0 | Apache-2.0; [producer](https://github.com/dotnet/Silk.NET), [SPIRV-Cross](https://github.com/KhronosGroup/SPIRV-Cross) |
| System.Text.Json | 10.0.16, .NET Standard 2.1 compiler target only | MIT; [source](https://github.com/dotnet/runtime) |
| .NET | Runtime-dependent | [Microsoft .NET licenses and notices](https://github.com/dotnet/runtime) |

The exact SPIRV-Cross source revision for the Silk.NET native package is `998146d76fc5cbb2726f44c55e25fa28a573a782`, from Silk.NET revision `94605142f7b7bd6e69c9201e8e721d245c69eb7e`. Source records and original notices are retained under `third-party/package-source/`. The producer uses Zig 0.15.2 and links C/C++ runtime code; applicable linked-runtime attribution must be established before binary redistribution. Windows DXC SDK/DIA build inputs likewise require review. These records do not establish redistribution clearance.

Native compiler archives carry their own upstream notices. The Windows Slang supplemental notices and patch license are retained in source. The optional CPU LLVM backend is excluded from HLSX's shader runtime. The Microsoft Visual C++ redistributable is an external prerequisite obtained directly from Microsoft, not distributed by HLSX.

The `third-party/dotnet-runtime/` notices correspond to Windows 10.0.15 and Linux 10.0.16 self-contained .NET runtime packs. For other runtime versions use their corresponding notices. Distributions must preserve the applicable upstream notices and exact dependency provenance; the collected source notices alone do not certify binary redistribution.

## Historical dependencies

The following dependencies were removed from HLSX compiler integration in preview.8. The original notices are retained for earlier distributions.

| Dependency | Version | License / attribution |
| --- | --- | --- |
| Vortice.D3DCompiler / Vortice.DirectX | 3.5.0 | MIT; [source](https://github.com/amerkoleci/Vortice.Windows) |
| Vortice.Mathematics | 1.7.8 | MIT; [source](https://github.com/amerkoleci/Vortice.Mathematics) |
| SharpGen.Runtime / SharpGen.Runtime.COM | 2.1.2-beta | MIT; [source](https://github.com/SharpGenTools/SharpGenTools) |
