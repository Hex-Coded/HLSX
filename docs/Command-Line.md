# HLSX command-line tools

The CLI provides local shader compilation and source inspection through the HLSX compiler API. It does not render shaders, launch a GPU, or require the website or desktop applications.

## Windows prerequisite

For DXIL, install the [Microsoft Visual C++ x64 Redistributable](https://aka.ms/vc14/vc_redist.x64.exe) if it is missing. The packaged `dxcompiler.dll` depends on the Microsoft C++ runtime. A self-contained .NET CLI does not remove this native OS prerequisite. HLSX ships neither the Microsoft runtime DLLs nor the installer.

## Build and run

Use the .NET 10 SDK and provision the matching Slang runtime as described in the repository README. Build with `dotnet build HLSX.sln -c Release -p:HlsxNativeRuntimeMode=Provisioned`. The Windows executable is `src/Hlsx.Cli/bin/Release/net10.0/hlsx.exe`; use `dotnet run --project src/Hlsx.Cli -c Release -p:HlsxNativeRuntimeMode=Provisioned --` followed by the same arguments when running via the SDK. There is no globally installed `hlsx` command or published package yet.

Commands below use your own `shader.hlsx` file. Replace `hlsx` with the executable path or SDK invocation:

```sh
hlsx version
hlsx inspect shader.hlsx
hlsx validate shader.hlsx --json
hlsx compile shader.hlsx --target hlsl --output shader.hlsl
hlsx compile shader.hlsx --target spirv --output shader.spv
hlsx compile shader.hlsx --target dxbc --output shader.cso
hlsx compile shader.hlsx --target dxil --output shader.dxil
hlsx compile shader.hlsx --target glsl --output shader.glsl
hlsx compile shader.hlsx --target glsl-es --output shader.webgl.json
hlsx compile shader.hlsx --target metal --output shader.metal
hlsx compile shader.hlsx --target wgsl --output shader.wgsl
```

`compile` requires an explicit target. `validate` defaults to SPIR-V and accepts the same target choices; it compiles but does not write an artifact. Both default to pixel stage and entry `main`. Use `--stage vertex` or `--stage compute` and `--entry <name>` to select an ordinary explicitly authored entry point. Default output is the input filename with `.hlsl`, `.spv`, `.cso`, `.dxil`, `.glsl`, `.webgl.json`, `.metal` or `.wgsl`; explicit `--output` is optional. Parent directories must already exist. Existing files are never overwritten (including the source). Files are staged beside the destination and moved only after successful compilation.

`hlsl` emits Slang-generated HLSL using the selected stage profile (`ps_5_0`, `vs_5_0`, or `cs_5_0`); it does not emit DXBC or DXIL. `spirv` emits Vulkan SPIR-V via the existing wrapper, including its DX-layout and binding-shift policy. It is not the separate WebGL SPIR-V contract. `dxbc` emits Windows Direct3D 11 bytecode (matching shader model 5.0 stage profile) using the same Slang HLSL emission and shared HLSX D3DCompiler emitter. DXBC is available on Windows only; the CLI reports a tooling error on other platforms. Slang shader failures retain native diagnostics and return exit code 1; failures in the downstream D3DCompiler emitter return exit code 3 with the emitter message. No GPU pipeline or runtime resources are automatically created. Host-provided values, material defaults, text atlases, textures and other resources must be supplied by the rendering integration. Native compilation does not imply successful rendering.

The compiler commands support ordinary single-entry pixel, vertex and compute shaders. GLSL ES is pixel-only. Use distinct explicit output filenames when compiling multiple entries from the same file. Custom generated geometry, supplied meshes and multipass require a dedicated compilation plan and are rejected explicitly. `inspect` can describe those constructs without compiling them. GLSL ES fragment bundles support a limited uniform-buffer and registered media texture contract described below. The local CLI compiles trusted local source; the web service's restricted filesystem and worker isolation are not part of this CLI. Include/import search path controls and multi-file project compilation are not established.

## Desktop GLSL source export

`glsl` uses the native Slang GLSL target with the `glsl_450` profile. It emits text, not SPIR-V, and requires neither DXC nor SPIRV-Cross. This is a developer-preview source export, not a validated OpenGL runtime backend. Slang may emit target-specific extensions and resource declarations; host binding, uniform layout, screen coordinates and driver shader compilation must be validated separately. The GLSL target has known layout and feature limitations (see https://docs.shader-slang.org/en/latest/external/slang/docs/user-guide/a2-04-glsl-target-specific.html). `validate --target glsl` checks native source generation, not OpenGL driver acceptance. Do not assume D3D constant buffer packing or authored resource slots equal the generated GLSL layout. The existing WebGL compiler is unchanged.

The GLSL tests require the same native Slang runtime as HLSL and SPIR-V. They check source emission, desktop GLSL syntax markers, validation without output, output protection and native diagnostics; they do not render a shader.

## Metal and WGSL source export

`metal` and `wgsl` emit UTF-8 target source through the existing Slang native session, using the compiler's default capabilities for each target. Neither requires DXC, SPIRV-Cross translation or Apple's SDK for source emission. `validate` checks source generation without writing a file, not downstream shader compiler or GPU acceptance. The output is not a `.metallib` or a WebGPU pipeline. Host resource bindings, buffer layout, emitted entry point, coordinates and features require target-specific integration and validation. These targets support ordinary pixel, vertex and compute entry points; no new shader-language syntax is introduced.

The pinned compiler's supported target names are documented in the Slang command line reference: https://shader-slang.org/slang/command-line-slangc-reference.html. The native CLI tests compile test inputs, check fragment-stage syntax and exercise errors, validation and overwrite protection. They do not run a GPU.

## WebGL 2 fragment bundles

`glsl-es` uses the existing WebGL-specific source preparation, native Slang WebGL SPIR-V policy and Hlsx.SpirvCross translator. It exports a single JSON artifact (`.webgl.json`) rather than a bare GLSL file, so binding metadata cannot become separated from the shader. `validate` performs the same compilation and bundle checks without writing anything. This is a developer-preview fragment export, not browser driver validation or a complete WebGL program.

The bundle includes `format` (`hlsx-webgl-fragment`), `version` (1), `target`, `sourceEntryPoint`, GLSL `entryPoint` (`main`), `fragmentSource` (GLSL ES 3.00), `uniformBlocks` and `viewportHeightUniform` (null if unused). Each block has `name` (the emitted GLSL block identifier), `sourceName`, `sourceRegister` (authored or injected HLSX constant-buffer slot), `spirvBinding` (actual native binding), and `members`. Use the emitted name with WebGL `getUniformBlockIndex` and map to the source register or a host-selected binding point with `uniformBlockBinding`. The native SPIR-V binding is not the authored register. Reflect uniform offsets and strides through WebGL; source/DX offsets from `inspect` are not WebGL layout. Supply a compatible vertex shader and uniform values, including the actual drawing-target height if the viewport uniform is present. Material defaults and engine-value facts are available through `inspect`, not embedded as GPU buffers.

The bundle supports single-pass fragments with explicitly registered uniform blocks, ordinary host values, and registered `[Media]` Texture2D resources with regular registered samplers. `sampledImages` lists final GLSL sampler names, authored texture/sampler registers and per-stage SPIR-V descriptor coordinates. The host assigns texture units at link time. Unannotated textures, ambiguous or renamed resources, descriptor arrays, comparison samplers, text atlases and audio resources remain unsupported. Linked-stage and multipass CLI bundle contracts are future work. No browser, website or GPU is required for native compilation. The CLI and public compiler reference Hlsx.SpirvCross. All public compiler WebGL compilation uses the native SPIRV-Cross C API from `Silk.NET.SPIRV.Cross.Native` (2.23.0) to recover combined sampler identities directly. The legacy Veldrid translator and package dependencies are removed. The native WebGL tests require restored native packages and provisioned Slang for source compilation. The captured-binary remap regression does not require Slang.

## Optional DXIL compiler dependency

`dxil` uses Slang's native DXIL target with `sm_6_0` and the selected entry point and stage. It requires a matching-architecture DXC compiler with validation support, separately from Slang. Windows runtime discovery expects `dxcompiler.dll`; Linux expects `libdxcompiler.so`. Current DXC builds include an internal validator; a separate validator library is not required for runtime discovery. If an older compiler requires additional libraries, install them alongside it. Set `HLSX_DXC_DIRECTORY` to the local compiler library directory before starting the process. Existing provisioned payload requirements remain unchanged. The explicit [native provisioner](Native-Provisioning.md) selects DXC 1.9.2602.24 from the official Windows/Linux release assets using pinned SHA-256 hashes. This is a provisioning pin; native execution and redistribution qualification remain required. Existing manually configured installations are still supported. Restart the process after changing the selected native libraries.

The emitter checks for a DXIL program part and LLVM bitcode header, rather than accepting any DXBC container. These checks are structural, not an independent Direct3D driver or DXIL validator test. A missing DXC compiler is a tooling error; native Slang failures retain their diagnostics. Cross-platform execution and distribution licensing remain unverified. Existing HLSL, DXBC, and SPIR-V commands require no DXC installation.

To require the real DXIL tests, set `HLSX_REQUIRE_CLI_DXIL_TESTS=1` in the environment and run `dotnet test tests/Hlsx.Cli.Tests -c Release --filter FullyQualifiedName~NativeDxilCliTests`. Without that flag the native tests skip when the compiler library is missing; the format tests run regardless.

## Inspection and diagnostics

`inspect` always outputs JSON. It reports source-declared material parameters (including defaults and annotations), resources, samplers, canonical engine storage requirements, feature flags, generated vertex/mesh metadata, passes and text requests. These are the language analyzer's source facts, not a target-reflected descriptor table. Parameter offsets and resource slots describe the source/DX conventions, not guaranteed SPIR-V descriptors. It does not perform native semantic validation or enumerate arbitrary raw shader entry points. Use `validate` for the latter compilation check of a selected entry point.

`compile`, `validate` and `version` accept `--json`. JSON mode writes one report to stdout containing `command`, `succeeded`, `exitCode`, `diagnostics`, and relevant input/target/output or version information. Language diagnostics preserve original codes, severity and source coordinates; unavailable fields are omitted. Native diagnostics are retained as raw text (`nativeDiagnostics`), not fabricated source locations, because lowering may shift lines. CLI-specific diagnostics have `CLI_` codes. An inspection report's `inspection.metadataKind` is `source`. Non-finite metadata floats use the JSON strings `NaN`, `Infinity` or `-Infinity` rather than invalid numeric tokens. This developer-preview schema is not a stable release contract yet.

Normal compile/validate mode sends diagnostics to stderr and the success message to stdout. Warnings do not turn a successful compilation into a failure. Version reports the CLI version and *pinned* Slang version; it does not load or probe the runtime.

| Exit code | Meaning |
|---|---|
| 0 | Command succeeded |
| 1 | Shader errors or unsupported shader structure |
| 2 | Invalid command/options/target |
| 3 | File I/O, native runtime loading, or other handled tooling failure |

## Tests

See [Native provisioning](Native-Provisioning.md) for native test requirements. Tests use temporary source inputs and do not require distributed shader assets.

## Boundaries

`Hlsx.Cli` owns argument parsing, exit codes, JSON/text presentation and safe artifact I/O. `Hlsx.Compiler` owns compilation orchestration; `Hlsx.Language` owns source analysis and lowering; `Hlsx.Slang` owns native compilation and target policy. The CLI does not duplicate parsers, runtime parameter catalogs or Slang session arguments. 

## Explicit stage examples

```sh
hlsx compile shader.hlsx --target spirv --stage vertex --entry vertexMain --output vertex.spv
hlsx compile shader.hlsx --target spirv --stage compute --entry computeMain --output compute.spv
```

These emit one entry each. Linking, target reflection, generated geometry, full stage-aware HLSX standard-library analysis and actual rendering validation remain separate work.
