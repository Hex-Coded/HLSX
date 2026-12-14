# HLSX

HLSX extends Slang/HLSL with shader authoring annotations, runtime values, a standard library, parameter and resource discovery, multipass declarations and mesh geometry. It provides language analysis, a compiler API, a command-line tool and optional editor tooling.

Language documentation: [hlsx.dev](https://hlsx.dev).

## Projects

| Project | Purpose |
| --- | --- |
| Hlsx.Language | Language analysis, source preparation and standard library |
| Hlsx.Editor | Syntax classification, IntelliSense and source editing |
| Hlsx.Compiler | Public shader compiler API |
| Hlsx.Slang | Slang and DirectX compiler integration |
| Hlsx.SpirvCross | SPIR-V translation for WebGL |
| Hlsx.Cli | Command-line compiler and source inspection |

The language and editor libraries target .NET Standard 2.1. Compiler libraries target .NET Standard 2.1, .NET 8 and .NET 10. The Standard 2.1 compiler assemblies have been tested under modern .NET on Windows and Linux. Unity, Mono and IL2CPP runtime qualification is deferred. The CLI targets .NET 10. The editor uses [SyntaxTools](https://github.com/Hex-Coded/SyntaxTools) from NuGet.org.

## Build

Install the .NET 10 SDK. The solution also targets .NET 8, so its targeting packs must be available through the SDK or NuGet. Restore uses NuGet.org; no sibling repositories or private package feeds are required.

```sh
dotnet restore HLSX.sln
dotnet build HLSX.sln -c Release --no-restore
dotnet test HLSX.sln -c Release --no-build --no-restore
```

To test the Standard 2.1 compiler assemblies explicitly, run `dotnet test tests/Hlsx.Cli.Tests/Hlsx.Cli.Tests.csproj -c Release -p:HlsxUseNetStandard=true`.

This builds managed source. Native compilation tests require the corresponding native compiler payload; unavailable native tests can be skipped. For native setup and mandatory native testing, see [Native provisioning](docs/Native-Provisioning.md). The native archives are not included in this repository and a public download location has not yet been configured.

## Native compilation

Windows x64 and Linux x64 are the supported native platforms. Windows users need the [Microsoft Visual C++ x64 Redistributable](https://aka.ms/vc14/vc_redist.x64.exe) for DXC. The installer and Microsoft runtime DLLs are not bundled.

Supported output targets: HLSL, SPIR-V, DXBC (Windows only), DXIL, GLSL, GLSL ES/WebGL, Metal and WGSL. Stage and feature support varies by target. HLSX does not create GPU pipelines, provide host runtime values or render shaders.

- [Compiler API](docs/Compiler-API.md)
- [Command-line reference](docs/Command-Line.md)
- [Native provisioning](docs/Native-Provisioning.md)

No shader assets or examples are distributed in this repository. Supply your own shader source when using the compiler.

## License

HLSX's first-party code is licensed under the [MIT License](LICENSE). Third-party dependencies and the Slang patch retain their own license terms. See [Third-party notices](docs/THIRD_PARTY_NOTICES.md).
