# HLSX compiler API (developer preview)

`Hlsx.Compiler` provides in-memory compilation for the eight shader targets supported by the CLI. Reference `src/Hlsx.Compiler/Hlsx.Compiler.csproj` during local development. See [Native provisioning](Native-Provisioning.md) for compiler setup.

```csharp
using Hlsx.Compiler;

HlsxCompilationResult result = HlsxCompiler.Compile(source, ShaderTarget.Spirv);
if (result.Succeeded)
{
    byte[] code = result.Code!;
    // Pass the SPIR-V to your graphics API.
}
else
{
    foreach (HlsxCompilerDiagnostic diagnostic in result.Diagnostics)
        Console.WriteLine(diagnostic.Message);
    Console.WriteLine(result.NativeDiagnostics);
}
```

The required arguments are source and target. Pixel remains the default stage. For an ordinary explicitly authored vertex or compute entry, use the overload with stage appended after the entry point:

```csharp
HlsxCompilationResult vertex = HlsxCompiler.Compile(source, ShaderTarget.Spirv, "vertexMain", ShaderStage.Vertex);
HlsxCompilationResult compute = HlsxCompiler.Compile(source, ShaderTarget.Wgsl, "computeMain", ShaderStage.Compute);
```

The result records the selected `Stage`. The previous overloads remain available. These are individual entry-point artifacts, not linked graphics pipelines. WebGL fragment export remains pixel-only; WebGL 2 has no compute stage. Default document analysis still uses the existing HLSX graphics-root conventions. The compiler evaluates standard-library applicability for the selected ordinary entry point and stage, including reachable helpers, whether given source or an analyzed document. Automatic derivative overloads remain pixel-only in the portable HLSX contract; derivative-free overloads are available in compute. Native compilation also checks the selected entry point. Opt-in program reflection is available; see the reflection sections below for target-specific scope and limitations. All eight targets also have an ordinary paired graphics compilation path described below. The optional entry point defaults to `main`. An overload accepts an analyzed `HlsxDocument` so an editor can reuse its existing analysis. Invalid API arguments throw; shader failures and recognized tool failures return distinct statuses. Output is null on failure. The caller owns the returned byte array. The compiler performs no output-file writes or GPU resource creation.

| Target | Code representation |
| --- | --- |
| Hlsl | UTF-8 HLSL |
| Spirv | Vulkan SPIR-V binary |
| Dxbc | Windows D3D11 bytecode |
| Dxil | DXIL container (requires DXC) |
| Glsl | UTF-8 desktop GLSL |
| GlslEs | UTF-8 WebGL fragment JSON bundle |
| Metal | UTF-8 Metal Shading Language (MSL) |
| Wgsl | UTF-8 WebGPU Shading Language (WGSL) |

For `GlslEs`, `result.WebGl` provides strongly typed fragment source, authored register numbers, native SPIR-V bindings, block member names and the optional viewport-height uniform name. The JSON bundle carries the same information. Registered media textures and regular samplers are supported by the sampled-image contract below. Text atlases and audio resources remain unsupported. Member names are not a complete buffer-layout reflection contract.

Metal and WGSL use Slang source emission with the native target defaults. No Apple SDK, Metal library compilation or WebGPU driver validation is performed. The caller must use the emitted entry point and target resource layout, not assume authored HLSX registers match native bindings. Opt-in reflection for Metal and WGSL reports the linked Slang layout, not final driver reflection.

The facade supports ordinary single-entry vertex and compute compilation for all targets except GlslEs. The single-entry API does not compile generated geometry, supplied meshes or multipass graphs; use the dedicated compilation families below. Desktop GLSL generation has not been validated by a real OpenGL driver. ShaderUI and the website can use the prepared-source entry points described below while retaining host-specific runtime policies. The CLI now consumes this API for compilation and validation while retaining command parsing, source inspection, filesystem operations, JSON diagnostics and exit codes.

The facade references Hlsx.Language, Hlsx.Slang and Hlsx.SpirvCross; the individual lower-level libraries remain independently usable. Slang and the target-specific native libraries must be provisioned as described in Command-Line.md. The compiler is not a server sandbox; the website's worker and capability policies remain necessary for untrusted shader submissions.

## Paired WebGL graphics compilation

```csharp
HlsxWebGlPipelineCompilationResult result = HlsxCompiler.CompileWebGlPipeline(source, "vertexMain", "pixelMain");
if (result.Succeeded)
{
    HlsxWebGlPipeline pipeline = result.Pipeline!;
    // Compile and link pipeline.VertexSource and pipeline.FragmentSource with WebGL 2.
}
```

This API validates both ordinary entry points and composes them in one Slang program before translating their SPIR-V with the existing paired WebGL translator. The GLSL interface normalizer reconciles varyings. The result contains both stages (their emitted entry points are `main`), shared uniform-block identities, authored registers, SPIR-V bindings and the optional viewport-height uniform. Unsupported or ambiguous resources fail rather than returning a partial pipeline. Vertex draw indices follow the existing zero-base WebGL compilation contract. Vertex inputs and uniform member offsets are not reflected yet; the host must supply compatible layouts and perform actual WebGL shader/program validation. Shared block declarations are compared after making inherited numeric precision explicit in both stages; mismatched effective precision, member declarations or block layouts are rejected conservatively with both declarations in the diagnostic. The API is currently in-memory only; the CLI single-entry export and existing WebGL fragment JSON format are unchanged. This method takes explicit graphics entry points; generated geometry and meshes use their dedicated public APIs. Multipass graphs require the dedicated multipass API below, including for WebGL. Registered media texture and sampler metadata follows the sampled-image contract below.

## Paired Vulkan graphics compilation

```csharp
HlsxSpirvPipelineCompilationResult result = HlsxCompiler.CompileSpirvPipeline(source, "vertexMain", "pixelMain");
if (result.Succeeded)
{
    HlsxSpirvPipeline pipeline = result.Pipeline!;
    byte[] vertexCode = pipeline.VertexSpirv;
    byte[] fragmentCode = pipeline.FragmentSpirv;
}
```

Both explicitly selected stages are validated before source preparation. The flat-storage source is prepared once, then both entries are composed and linked in one Slang program using the existing Vulkan target policy. Both artifacts must be available or neither is returned. The caller owns the byte arrays. The result records the authored entry names; use the actual SPIR-V entry points for pipeline creation. This is a linked compiler program, not a Vulkan pipeline object or full cross-stage interface validation. Opt-in SPIR-V reflection covers descriptors and stage interfaces; the host must still choose compatible physical vertex layouts and validate the driver pipeline. See the generated geometry overload below for generated vertex stages. No CLI changes are required.

## Target-selecting graphics compilation

```csharp
HlsxGraphicsPipelineCompilationResult result = HlsxCompiler.CompileGraphicsPipeline(source, ShaderTarget.Dxil, "vertexMain", "pixelMain");
if (result.Succeeded)
{
    HlsxGraphicsPipeline pipeline = result.Pipeline!;
    byte[] vertexCode = pipeline.VertexCode;
    byte[] fragmentCode = pipeline.FragmentCode;
}
```

The target-selecting API accepts all eight targets. SPIR-V, DXIL, HLSL, GLSL, Metal and WGSL use one Slang module and linked component with both explicit entry points. DXBC uses the same paired HLSL emission with the stage-neutral `sm_5_0` profile, followed by the existing D3DCompiler emitter using `vs_5_0` and `ps_5_0` respectively. DXC provisioning is shared with single-stage DXIL emission. WebGL uses its existing separate target policy and returns the two UTF-8 GLSL ES sources in `VertexCode` and `FragmentCode` together with `Pipeline.WebGl` containing the typed binding metadata; this is not the single-fragment CLI JSON artifact. The existing typed WebGL and SPIR-V entry points remain available.

All other source targets return UTF-8 code; DXBC, DXIL and SPIR-V return binary code. The result records the target and authored entry names, not necessarily the names in the emitted code. A failed stage prevents publication of the entire pair. This does not guarantee a valid GPU pipeline: reflection is target-specific and does not replace host input-layout selection or actual driver validation. In particular, paired Metal and WGSL output is source, not a compiled Metal library or validated WebGPU program. The explicit-entry overload supports ordinary graphics entries only. The generated geometry and supplied-mesh APIs below support declared vertex stages and mesh shaders respectively; multipass uses its dedicated compilation API. CLI behavior is unchanged.


## Generated geometry

Use the same target-selecting graphics compiler with no explicit entry names when the source declares an HLSX vertex stage:

```csharp
HlsxGraphicsPipelineCompilationResult result = HlsxCompiler.CompileGraphicsPipeline(source, ShaderTarget.Spirv);
if (result.Succeeded)
{
    HlsxGraphicsPipeline pipeline = result.Pipeline!;
    var geometry = pipeline.GeneratedVertex!;
    // Draw geometry.VerticesPerInstance vertices with geometry.InstanceCount instances.
}
```

The compiler resolves the existing `[Vertex]` annotation and conventional `main` fragment entry, validates their stage reachability, injects the existing runtime requirements and generated vertex transport ABI, then compiles the pair through the same linked program path. The returned `GeneratedVertex` is the existing immutable language declaration, including topology, invocation counts, position space and visual bounds. Ordinary explicit-entry pipelines have null `GeneratedVertex`. No additional authoring syntax is introduced.

This overload supports source or binary emission for all eight targets. The flat-storage targets, including Metal and WGSL, use the existing HLSL zero-to-one, Y-up clip-space lowering; the Vulkan emitter retains its existing Y inversion. WebGL retains its negative-one-to-one, Y-up lowering and separate runtime uniform packing. Direct GLSL export uses the existing Slang GLSL target policy and the canonical zero-to-one clip-space wrapper; it is not an OpenGL-specific lowering or a guarantee of OpenGL compatibility. In particular, the GLSL emitter may use Vulkan-oriented index builtins or layout qualifiers. The host must validate the generated source and target clip convention rather than assume it matches a default OpenGL context. Metal and WGSL are source exports only; driver validation and native resource layout reflection remain outstanding. Hosts must use zero first vertex and base instance for the generated draw, triangle-list topology, and provide the required runtime constants (including size, position and raster-target bounds). WebGL still limits resources to the existing uniform-buffer contract. Full runtime layouts, rendering validation, multipass, and CLI pipeline export remain outstanding. See the supplied-mesh API below for mesh compilation.


## Supplied meshes

Use the existing mesh authoring model with host-supplied transform declarations. For example, the host can prepend a constant buffer at an unused register to a material source:

```hlsl
cbuffer HostMatrices : register(b12)
{
    float4x4 HostObjectToWorld;
    float4x4 HostWorldToClip;
    float3x3 HostNormalMatrix;
};
float4 main(MeshPixelData pixel) : SV_TARGET
{
    return float4(pixel.UV0, 0.0, 1.0);
}
```

```csharp
using Hlsx.Compiler;
using Hlsx.Language.Mesh;

HlsxMeshTransformBindings transforms = new("HostObjectToWorld", "HostWorldToClip", "HostNormalMatrix");
HlsxGraphicsPipelineCompilationResult result = HlsxCompiler.CompileMeshPipeline(source, ShaderTarget.Spirv, transforms);
if (result.Succeeded)
{
    HlsxGraphicsPipeline pipeline = result.Pipeline!;
    HlsxMeshPipelineLayout mesh = pipeline.Mesh!;
    // Validate logical input semantics/types against a host-provided layout.
    HlsxMeshInputContractValidator.Validate(mesh.VertexBindings, providedInputs);
    // Create native resources using the emitted stages and reflected target layout.
}
```

The compiler analyzes the existing mesh declaration and validates vertex deformation and pixel-stage standard-library usage, prepares the authored source, then invokes the existing mesh HLSL lowering and linked compiler. The same operation accepts a `HlsxMeshInstanceBindings` argument for the existing instance-array transform model. For that mode `ObjectToWorld` and `NormalToWorld` name distinct wrapper locals, `WorldToClip` names the host's view/projection transform, and the source must declare the supplied instance array and its matrix members. No buffer register or instance count is allocated automatically. `WorldPositionOrigin` retains its existing optional camera-relative semantics.

`Mesh` carries the existing declaration, logical requirement plan, minimized vertex bindings, and transform/instance bindings. `GeneratedVertex` is null: the host owns the vertex/index counts, topology, physical vertex data and instance count. Custom semantics retain declaration-order slots even when preceding fields are unused. The returned HLSL semantic names are not physical vertex locations. Vulkan pipelines also expose `Mesh.SpirvVertexBindings` as described below; other targets still need their own physical input mapping. The host needs the target's actual reflected layout, packing, resource bindings and compatible world-to-clip convention. Matrix multiplication follows the existing row-vector mesh contract. The compiler does not allocate resources, choose physical formats or validate the native GPU pipeline.

HLSL, SPIR-V, DXBC, DXIL, GLSL, Metal and WGSL use the shared flat-storage native emitter. Direct GLSL, Metal and WGSL remain source-export targets pending runtime verification. Instanced source lowering is shared; native tests currently exercise HLSL and SPIR-V instancing. WebGL supplied meshes support the verified flat numeric std140 subset described below; instance buffers, nested structures, arrays and non-buffer resources are not yet supported. This is an in-memory API; CLI mesh export, multipass, complete target reflection and host migration remain outstanding. No new HLSX syntax is introduced.


## Multipass pixel programs

```csharp
HlsxMultipassCompilationResult result = HlsxCompiler.CompileMultipass(source, ShaderTarget.Dxbc);
if (result.Succeeded)
{
    HlsxMultipassProgram program = result.Program!;
    // program.Passes[i] corresponds to program.Graph.Passes[i].
    // Execute the intermediate passes, then program.FinalPass.
}
```

The existing `[PassTexture]` and `[Pass(Output=...)]` declarations determine intermediate render targets, source order, persistent history, formats, dimensions and logical texture registers. The compiler analyzes the original graph once, applies the existing register rewrite before source lowering, and compiles each pixel entry through the same emitter as ordinary shaders. A failure publishes no partial program. Successful intermediate artifacts retain their own native diagnostics; aggregate diagnostics identify the pass when available. The host owns the fullscreen vertex stage, allocation, clears, ping-pong storage, ordering, transitions, runtime constants and final draw. The graph records pass texture references in each annotated pass and its reachable source-level helper functions, in texture declaration order. It follows the existing source call graph and conservatively includes candidate functions when source overload resolution is ambiguous. This catches indirect transient self-reads and forward dependencies while preserving persistent history semantics. This is still a source-level approximation, not complete semantic resource analysis: macros, member-method dispatch, aliases, shadowing and native optimizer behavior can affect the result. The graph is not authoritative target reflection or a substitute for runtime resource hazard checks.

This API supports all eight compilation targets within their documented resource subsets. For Vulkan, `program.SpirvResourcesByEntryPoint` contains the reflected descriptor records for each intermediate entry point and the final entry point. The host builds each pass's descriptor layout using that module's descriptor set and binding, matches pass textures by exact reflected resource name to `program.Graph.Textures`, and supplies other resources separately. The authored `Slot` is not a Vulkan binding. The dictionary is empty for every non-SPIR-V target. Reflection rejects missing descriptor sets, duplicate descriptor locations in a single module, and ambiguous or incompatible named pass texture descriptors. A source-level dependency may be optimized out; no descriptor is invented for it. The dictionary retains all emitted descriptors, not just active pass textures. Names are native debug names: this initial mapping assumes preserved names and is not an authoritative source-to-binary identity map for renamed or stripped resources. Host-side resource resolution and hazard checks remain required. For WebGL, every `Passes` element and `FinalPass` exposes its own `WebGl` fragment bundle (and its JSON representation in `Code`). Each sampled image is mapped by the native combined-sampler remapping API to a logical texture name and register. Match that name to `Graph.Textures` for intermediate or persistent textures; other names identify registered media textures. Uniform blocks and optional viewport height are also per pass. The original graph assigns logical slots; WebGL texture units are assigned by the host after linking. No descriptor is invented for an optimized-out read. The host must allocate renderable textures with the graph's format and dimensions, check format/filtering extensions and framebuffer completeness, supply the actual pass viewport and runtime values, and implement history ping-pong without sampling an attached output texture. The host is responsible for pass texture coordinate/orientation conventions and actual GL linking and drawing. For DXIL, desktop GLSL, Metal and WGSL, each pass exposes `DeclaredResourceBindings`, obtained from the same linked Slang program that emitted that pass. A record contains the original global parameter name, native type kind, target binding category, space/group, index and count in category units (not a byte size). DXIL register classes and Metal buffer/texture/sampler namespaces are distinct; GLSL and WGSL use descriptor coordinates. The compiler checks that each declared pass texture has exactly one supported target binding, and does not infer a missing location from its logical slot. For Metal resource parameters, Slang may expose the same texture coordinate under both ShaderResource (MetalTexture) and DescriptorTableSlot. The shared native layout reader retains the ShaderResource record only when the two records have identical space, index and known count within the same parameter. Conflicting coordinates fail explicitly; other target layouts and resource namespaces are not merged. This is the explicit flat-global layout subset: nested parameter blocks, global resource arrays, implicit global uniform groups, and unsupported binding categories are rejected. The layout includes declared parameters even when unused; it is not post-optimization active-resource reflection, does not provide constant buffer byte layouts, and does not prove driver compatibility. A null property means no layout capture was requested (including other existing targets). GLSL, Metal and WGSL remain source export, not native runtime validation. The host must use the target-specific layout, not interchange the different categories. In particular, the existing direct GLSL target is not a guarantee of OpenGL-compatible resource layouts. Generated geometry or meshes combined with multipass, CLI multipass export, and actual rendering verification are outside this initial contract. No new shader syntax is introduced.

## SPIR-V resource reflection

```csharp
using Hlsx.Compiler;
using Hlsx.Language.Compilation.Spirv;

HlsxCompilationResult result = HlsxCompiler.Compile(source, ShaderTarget.Spirv);
if (result.Succeeded)
{
    IReadOnlyList<HlsxSpirvResource> resources = HlsxSpirvReflection.ReadResources(result.Code!);
    foreach (HlsxSpirvResource resource in resources)
    {
        // DescriptorSet and Binding describe the emitted binary, not HLSX registers.
        // The host uses these values when constructing Vulkan descriptor layouts.
    }
}
```

The same reader accepts either emitted SPIR-V stage of a linked graphics pipeline. It reads direct SPIR-V descriptor decorations and classifies uniform/storage buffers, images, samplers, combined image samplers, texel buffers and input attachments. Other descriptor-decorated variables in the supported storage classes are reported as `Unknown`. Names are binary debug names, not guaranteed authored identities. A missing descriptor-set decoration remains null; an unbound variable is not a descriptor record. Descriptor arrays are identified but their element counts are not calculated. Block members expose recorded top-level offsets, matrix stride/major and outer array stride; absent decorations remain null. This is an inspection API, not a SPIR-V validator. The basic reader does not construct nested type trees or calculate descriptor counts. Physical vertex input locations are available separately through entry-point interface reflection. Push constants, descriptor usage filtering and full resource layout validation are not yet provided. Decoration groups and malformed instruction lengths are rejected explicitly. Each result is module-local: IDs are not comparable across compiled stages and bindings must be compared with their descriptor sets. The caller can inspect only the artifacts it needs, without adding reflection to every compilation.

The existing SPIRV-Cross uniform-block binding reader now uses the same implementation. WebGL's GLSL block names and authored binding mappings are still separate from SPIR-V descriptor bindings. The Vulkan multipass compiler uses this reader once per emitted module. WebGL uses the separate GLSL bundle mapping; DXIL, GLSL, Metal and WGSL multipass use the declared linked-program resource layout described above. These are distinct contracts, not interchangeable descriptor coordinates.

### Recursive SPIR-V buffer layouts

```csharp
IReadOnlyList<HlsxSpirvResource> resources = HlsxSpirvReflection.ReadResourceLayouts(result.Code!);
foreach (HlsxSpirvResource resource in resources)
{
    HlsxSpirvTypeLayout? layout = resource.BufferLayout;
    ulong? occupiedBytes = layout?.OccupiedByteCount;
    // Inspect layout.Members, member.TypeLayout and nested element types.
}
```

`ReadResourceLayouts` uses the same instruction reader as `ReadResources`, but additionally resolves the type graph for buffer blocks and literal descriptor array dimensions. Basic reflection leaves `BufferLayout`, `DescriptorArrayDimensions` and `TypeLayout` null and does not construct recursive type layouts. The detailed reader describes numeric scalar widths, vectors, matrices, fixed and runtime arrays, and nested structures. Member offsets are relative to their containing structure. Matrix `ElementType` describes the mathematical column vector and `ElementCount` describes the column count; the actual row/column-major layout and stride come from the containing member decorations, including arrays of matrices. `DescriptorArrayDimensions` lists outer-to-inner dimensions, with a null length for unresolved or specialization-dependent counts and `IsRuntimeSized` for runtime arrays. Non-array descriptors have an empty list.

`OccupiedByteCount` is the end-exclusive extent of known occupied bytes, not the padded allocation size or required descriptor range. For strided data it includes gaps before the last element but not unrecorded trailing padding. The reader does not infer std140/std430 alignment, resolve specialization constants, infer physical bool sizes or calculate a total size for a runtime-sized tail. Unknown or missing layout information yields null rather than a guessed size. Cyclic or excessively deep type graphs fail explicitly; arithmetic overflow is rejected. Layout nodes are shared within one reflection call. A caller must still honor its target API's buffer allocation, descriptor range and alignment requirements. This is not a SPIR-V validator or proof of native runtime compatibility. Existing WebGL and Vulkan multipass consumers continue using the basic reader.


### SPIR-V entry-point interfaces

```csharp
IReadOnlyList<HlsxSpirvEntryPointInterface> entries = HlsxSpirvReflection.ReadEntryPointInterfaces(pipeline.VertexCode);
foreach (HlsxSpirvEntryPointInterface entry in entries)
{
    foreach (HlsxSpirvInterfaceVariable input in entry.Inputs)
    {
        uint? location = input.Element.Location;
        HlsxSpirvTypeLayout type = input.Element.TypeLayout;
        // Inspect Members for interface blocks with member-level decorations.
    }
}
```

The same instruction reader resolves each `OpEntryPoint` name, execution model and declared interface variable IDs. Only Input and Output storage classes are included in this API, even when a newer SPIR-V version lists descriptors or other globals in its interface list. Entry point and variable IDs are module-local. Inputs and outputs retain their respective order in the entry-point declaration. ExecutionModel and BuiltIn preserve the numeric SPIR-V enumerants, including values not known to HLSX. Location, Component, Index and BuiltIn are nullable and describe the actual direct decoration on a variable or member; absent decorations are not converted to zero. Structure members are listed in declaration order, including member decorations inside array-wrapped interface blocks. Array and matrix shapes are represented by TypeLayout. This does not expand implicit locations, calculate location spans, infer interpolation rules, match authored semantics or prescribe vertex buffer strides, byte offsets or formats. OccupiedByteCount is not an interface location count. This API is on demand and does not change descriptor reflection or native compilation. It is not a full SPIR-V validator or stage-interface compatibility checker. For WebGL the final translated GLSL attribute locations must still be verified; raw SPIR-V locations alone are not proof of the final GL binding contract. The WebGL mesh path below verifies final GLSL declarations against this reflection.

### Vulkan mesh input mapping

For `CompileMeshPipeline(source, ShaderTarget.Spirv, transforms, instances)`, the existing mesh lowerer emits explicit SPIR-V vertex locations for the required scalar/vector inputs. Locations are compact for each compilation: location `i` is assigned to `VertexBindings[i]` by the generated source, not inferred from reflection order or debug names. Logical HLSL semantics (including sparse custom TEXCOORD slots) remain unchanged. Location numbers are not a stable ABI across different shader variants; bind against the returned pipeline's metadata.

```csharp
foreach (HlsxMeshSpirvInputBinding input in pipeline.Mesh!.SpirvVertexBindings!)
{
    Console.WriteLine($"{input.Binding.Input.Name}: {input.Location} ({input.Binding.Input.Type})");
}
```

The compiler verifies the emitted SPIR-V vertex interface against the assigned locations and expected scalar/vector type, signedness and bit width before returning a successful pipeline. Unexpected locations, duplicates, component packing and unsupported aggregate layouts fail compilation. The returned list is ordered by location and includes only emitted user inputs. Built-ins (including instance ID) are excluded; an optimized-out input may still appear in the logical `VertexBindings` but has no fabricated physical binding. The list is null for other targets. The host still selects compatible physical vertex formats, buffer bindings, strides, byte offsets and rates, and must validate the pipeline with the driver. This SPIR-V-only mapping does not itself prove translated WebGL attribute locations, transform-buffer compatibility or full cross-stage interface compatibility. Existing non-Vulkan mesh lowering and CLI behavior are unchanged.


## WebGL supplied meshes

```csharp
HlsxGraphicsPipelineCompilationResult result = HlsxCompiler.CompileMeshPipeline(source, ShaderTarget.GlslEs, transforms);
if (result.Succeeded)
{
    HlsxGraphicsPipeline pipeline = result.Pipeline!;
    foreach (HlsxMeshWebGlInputBinding input in pipeline.Mesh!.WebGlVertexBindings!)
        Console.WriteLine($"{input.Binding.Input.Name}: {input.Location} ({input.GlslType})");
    foreach (HlsxWebGlMeshUniformLayout buffer in pipeline.Mesh.WebGlUniformLayouts!)
        Console.WriteLine($"{buffer.Block.Name}: {buffer.ByteCount} bytes");
}
```

The compiler reuses mesh lowering with explicit SPIR-V input locations and the existing WebGL linked translation path, including WebGL-specific runtime uniform packing. It checks the final GLSL ES input declarations against emitted SPIR-V locations and scalar/vector types. `WebGlVertexBindings` contains the final attribute name, location and GLSL type, with the original logical mesh binding. `SpirvVertexBindings` remains null for WebGL. The host chooses physical vertex formats, including integer attribute setup for integer GLSL inputs.

`WebGlUniformLayouts` provides each translated block's identity and authored register, reflected member offsets, matrix major order and stride, and padded std140 byte count for the verified flat numeric subset. The compiler independently checks the final GLSL declarations against the reflected SPIR-V type and layout. It rejects mismatched, missing or unsupported declarations instead of assuming a desktop buffer layout. Arrays, nested structures and instance buffers remain outside the verified mesh uniform layout contract. The registered media texture/sampler subset below is supported independently of the uniform blocks. Hosts bind blocks by final GLSL names and upload values using the verified layout; the compiler does not allocate buffers. `WorldToClip` must produce WebGL clip coordinates (depth -w to +w, Y up), following the existing row-vector transform contract. The compiler does not insert an additional clip-space conversion. Both emitted GLSL entry points are `main`. Actual browser linking, queried GL block sizes and vertex locations, rendered geometry and hardware limits still require runtime verification. The CLI, desktop and website consumers are unchanged.


## WebGL sampled images

`HlsxWebGlFragment.SampledImages` and `HlsxWebGlPipeline.SampledImages` expose final GLSL ES `sampler2D` uniform names, original media texture names and `tN` slots, optional sampler names and `sN` slots, sampler settings, and per-stage SPIR-V descriptor coordinates. The fragment JSON bundle includes the additive `sampledImages` property. The host must choose GL texture units at link time and bind the texture and sampler state to each translated uniform. Multiple uniforms can refer to the same source texture with different samplers. A texture load can have no authored sampler; no sampler register or settings are invented.

This initial subset accepts existing registered `[Media]` Texture2D declarations and regular registered sampler states. The sampled-image compiler uses the SPIRV-Cross C API to build combined samplers and read their original image/sampler IDs before emitting GLSL ES. Combined uniform names are assigned from the original pair identities, then checked against the emitted source. A synthetic sampler used for image-only operations is represented as absent authored sampler metadata. The mapping checks module-local IDs, descriptor kinds and coordinates, and rejects unmatched or ambiguous identities, unexpected resource kinds, descriptor arrays, comparison samplers and inconsistent linked identities. Original SPIR-V resource names must still match the authored inventory. Linked direct WebGL compilation supports unambiguous flat interstage locations, assigning matching GLSL varying names from physical SPIR-V locations. The C API runtime is supplied by the pinned `Silk.NET.SPIRV.Cross.Native` package (2.23.0); all public compiler WebGL paths now use the direct translator, including non-textured fragments, linked graphics, generated geometry, meshes and multipass. The direct translator is the single native WebGL translation implementation. Website integration carries original sampled-image names and emitted uniform identities in explicit binding metadata. Compiler-level tests verify the logical block and sampled-image contracts; they are not a substitute for browser rendering parity. No numbered-name or declaration-order fallback is used. Declared pass textures are supported through CompileMultipass; text atlases, audio textures and instance buffers remain unsupported. No browser linking or rendering compatibility is claimed.


## Phase 41 — Opt-in program reflection

All public compilation families now accept a trailing `bool captureReflection` overload (the existing overloads retain their original behavior and signatures). For example:

```csharp
var result = HlsxCompiler.Compile(source, ShaderTarget.Spirv, "main", ShaderStage.Pixel, captureReflection: true);
var metadata = result.Reflection;
var graphics = HlsxCompiler.CompileGraphicsPipeline(source, ShaderTarget.Metal, "vertexMain", "pixelMain", captureReflection: true);
```

`Reflection` is null when capture was not requested or compilation failed. For multipass, request capture on `CompileMultipass` and read `Reflection` on each `Passes` element and `FinalPass`. The older flat `DeclaredResourceBindings` and `SpirvResourcesByEntryPoint` properties retain their existing behavior. No CLI serialization or WebGL bundle schema changes are introduced. Requesting reflection can fail a compilation if the requested metadata cannot be read; this never silently returns successful code with missing reflection.

The origin is essential: `EmittedSpirv` describes the actual module, `WebGlIntermediateSpirv` describes the intermediate module plus final uniform/sampler names (not physical GL locations), `LinkedSlangLayout` describes the declared layout of the same linked program for HLSL, GLSL, Metal and WGSL. `EmittedDxbc` and `EmittedDxil` identify bytecode reflection; `PreDxbcHlslLayout` remains an enum value for compatibility but is no longer emitted. Slang snapshots preserve native categories and relative offsets, category units, recursive structure/array and buffer element layouts where exposed, array counts/strides, matrix mode, numeric types, resource shape/access, entry parameters/results and native name overrides. Native layout name overrides are not proof of the actual emitted entry symbol. Null denotes unavailable or inapplicable measures; unbounded arrays are marked separately. Global scope metadata preserves the native parameter group rather than inventing a buffer register. Metal aliases and other native category overlaps in the detailed layout are retained as reported; the existing strict multipass mapping continues applying its prior validation rules. These snapshots are declaration/layout metadata, not an active-resource set or a driver-validated descriptor table.

SPIR-V `ReadModule` reads descriptors, push constant blocks and stage interfaces in one instruction scan and reuses the recursive type reader. `PushConstants` is separate from `Resources` on the module and on each `HlsxReflectedSpirvStage`: these blocks have no descriptor binding. Their type layout retains member offsets, matrix and array decorations, and occupied bytes when known; it does not infer the host's pipeline push constant range, stage mask or trailing padding. Detailed image records retain literal `OpTypeImage` operands and explicit variable/type access decorations. Buffer members now retain explicit `NonReadable` and `NonWritable` decorations independently of the resource flags. False access flags are not proof of actual read/write behavior. Interface-only and basic resource reflection retain their existing descriptor contracts. A caller still needs actual target API allocation/alignment rules.

### Phase 41.1: DirectX bytecode reflection

When reflection is requested for DXBC or DXIL, `DeclaredLayout` still contains the upstream Slang layout for comparison. `DirectXStages` adds a separate managed snapshot of each emitted shader container. This applies to ordinary entries, paired graphics (including generated geometry and meshes), and each individual multipass artifact. The compiler verifies the native shader kind against the stage before publishing the snapshot. For DXBC, the Windows `D3DReflect` export reads the emitted D3DCompiler output using ID3D11ShaderReflection. For DXIL, `IDxcUtils.CreateReflection` reads the emitted container using ID3D12ShaderReflection from the same configured DXC directory used for emission. DXC chooses the reflection representation embedded in that container; stripped metadata may be absent or incomplete. No second compilation, GPU device or COM apartment is created. Requested reflection fails explicitly if the required native interface cannot be obtained. No extra native reflection is performed when capture is disabled.

```csharp
var result = HlsxCompiler.Compile(source, ShaderTarget.Dxil, "main", ShaderStage.Pixel, captureReflection: true);
if (result.Succeeded)
{
    var artifact = result.Reflection!.DirectXStages[0].Artifact;
    foreach (var resource in artifact.Resources)
        Console.WriteLine($"{resource.Name}: {resource.Kind} {resource.Register}, space {resource.RegisterSpace}");
}
```

`DirectXShaderReflection` exposes native shader version, resource register class, start register/count, binding flags, resource return type/dimension/sample count, DXIL register space and range ID (null for DXBC), constant buffer sizes and variables, relative nested member offsets, native variable class/type, array element counts, matrix orientation, and stage input/output signatures with native masks. Buffer variables have their emitted size and native used flag; the resource list is what the native reflection interface reports, not an instruction-level usage analysis. General nested array and matrix strides, structured-buffer element layouts and all declared-but-stripped names are not guaranteed by this API and are not invented. Physical DirectX registers must not be substituted for SPIR-V descriptor coordinates. Names are the bytecode reflection names, not a guaranteed identity mapping for renamed resources. Native root interfaces and the library reference are released after copying the snapshot; child interfaces are borrowed and never released independently.

ABI references: Microsoft's `d3d11shader.h`, `d3d12shader.h`, and DXC `dxcapi.h` (public native interface declarations); see https://learn.microsoft.com/en-us/windows/win32/api/d3dcompiler/nf-d3dcompiler-d3dreflect, https://github.com/microsoft/DirectX-Headers/blob/main/include/directx/d3d12shader.h, and https://github.com/microsoft/DirectXShaderCompiler/blob/main/include/dxc/dxcapi.h. No additional native dependency is introduced. The current DXC distribution pin remains a separate release qualification task.

Validation includes one common buffer/texture/sampler program across eight targets, DirectX single/linked/compute and multipass checks, optimized DXBC resource and nested layout proof, synthetic SPIR-V push constant and member-access tests, a native Slang push constant fixture, and five alternating-order ordinary/reflection compilation samples per target. These tests require local native execution; a passing result must not be inferred from source inspection.

Outstanding: verification of the new native reflection paths (including Linux DXIL), emitted entry symbol validation, complete native matrix stride and storage-buffer layout proof, fully resolved nested parameter-block absolute binding ranges, instruction-level access analysis, final WebGL link-time locations and runtime/driver parity. The existing WebGL supported resource subset is unchanged. This phase does not establish complete runtime-binding parity across all targets. Native reflection uses the pinned Slang 2026.14.1 C exports; native regression and performance execution is required before promoting this contract to release status. The earlier sections describe compilation without optional reflection unless explicitly stated.

## Prepared-source consumers (Phase 42)

`HlsxCompiler.CompilePrepared(source, target, entryPoint, stage, captureReflection: false)` accepts already lowered source. It deliberately bypasses HLSX analysis and runtime-resource injection. The caller owns preparation and capability validation. The ordinary authored-source API is unchanged.

The WebGL native path exposes `HlsxPreparedWebGlCompiler.CompileSpirv` and `TranslateSpirv` separately so a host can keep native emission in its existing bounded child process and translate the exact emitted bytes with the shared SPIRV-Cross implementation. The native WebGL filesystem is restricted; host text-atlas preparation remains a host responsibility. `HlsxWebGlBindingLayout` provides the common register partition.

`DirectXReflectionReader.ReadDxbcResources` returns native instruction count, resources and buffers without reading stage signatures. `HlsxSpirvReflection.ReadResourceLayouts(binary, out instructionCount)` obtains the resource layouts and instruction count together. `ReadVariableBindings` retains missing binding decorations and non-descriptor variables so capability-limited graphics hosts can reject unsupported resources explicitly. These APIs do not own GPU resources, shader caches, application scheduling or allocation policies.

### Compute parameter defaults (Phase 42.2)

`DirectXReflectionReader.ReadDxbcResources(bytecode, captureDefaultValues: true)` additionally copies embedded variable initializer bytes into `DirectXVariableLayout.DefaultValue` while the native reflection interface remains alive. An empty value denotes absent or unrequested bytes; the existing resource-only and full reflection paths do not copy defaults. The host owns buffer allocation, alignment, initial zero-fill and parameter updates. ShaderUI uses this overload for its compute parameter buffer at b0 without retaining native reflection objects or copying the shader bytecode. The native DXBC regression checks scalar, integer and vector initializer bytes and reports a five-sample comparison of reflection with and without copying defaults. This does not infer source defaults that are absent from the emitted artifact.
