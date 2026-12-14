# HLSX

HLSX extends Slang/HLSL with shader authoring annotations, runtime values, a standard library, parameter discovery, multipass declarations and mesh geometry. Learn about HLSX at [hlsx.dev](https://hlsx.dev).

## Packages

| Package | Purpose |
| --- | --- |
| Hlsx.Language | Portable source analysis and shader preparation (.NET Standard 2.1) |
| Hlsx.Editor | Optional syntax classification and IntelliSense (.NET Standard 2.1) |
| Hlsx.Compiler | Public compiler API (.NET Standard 2.1, .NET 8 and .NET 10) |
| Hlsx.Slang | Native compiler integration (.NET Standard 2.1, .NET 8 and .NET 10) |
| Hlsx.SpirvCross | SPIR-V translation for WebGL (.NET Standard 2.1, .NET 8 and .NET 10) |
| Hlsx.Native.win-x64 / Hlsx.Native.linux-x64 | Platform-specific native compiler payloads |

For native compilation, reference Hlsx.Compiler and the matching native runtime package from the same release. Hlsx.Language and Hlsx.Editor do not require a native compiler. SyntaxTools is a separate editor dependency.

The Standard 2.1 compiler libraries are tested under modern .NET on Windows and Linux. Unity, Mono and IL2CPP runtime qualification is deferred. Native compiler support is separate from managed target framework support.

## Windows prerequisite

Install the current [Microsoft Visual C++ x64 Redistributable](https://aka.ms/vc14/vc_redist.x64.exe) if it is not already installed. Native DXC requires the Microsoft C++ runtime. HLSX does not bundle the redistributable DLLs or installer. DXBC is available on Windows only.

The standalone CLI is self-contained with respect to .NET; native OS prerequisites still apply. Native compiler payloads support Windows x64 and Linux x64, not ARM64 or macOS.

## License

Original HLSX managed code is MIT-licensed. Native compilers and third-party dependencies retain their own licenses; the native payload includes upstream notices. The host is responsible for GPU pipeline creation, runtime values, and rendering.
