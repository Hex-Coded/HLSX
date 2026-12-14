# DXC build provenance

The selected DXC source is [v1.9.2602.24](https://github.com/microsoft/DirectXShaderCompiler/releases/tag/v1.9.2602.24), commit `d355aa8364d34df3f0822ba0de8d1dfc75ae6f48`. HLSX uses source-built DXC with integrated DXIL validation. The exact archive hashes are listed in [Native provisioning](Native-Provisioning.md).

Windows builds use x64 MSVC 14.51 and Windows SDK/DIA inputs. The Microsoft C++ runtime is an external prerequisite. Linux builds use the manylinux_2_28 x64 environment, Ninja 1.13.0 and optional LLVM zlib support disabled. The Linux build checks glibc, libstdc++ and C++ ABI symbol floors and compiler/validator execution.

The GCC 14.2 build required a source-specific `-fno-if-conversion` flag for `CGHLSLMS.cpp` to avoid incorrect floating-point texture resource types ([DXC issue #9014](https://github.com/microsoft/DirectXShaderCompiler/issues/9014)). The corrected archive is the only accepted Linux DXC pin. It passed typed-resource checks for f32, i32 and u32 and DXIL validation at shader models 6.0 and 6.9.

## Maintainer build recipes

The `tools/BuildLinuxDxcRelease.*` scripts capture the original container build. `tools/RepairLinuxDxcRelease.*` and `tools/RepairLinuxDxcRule.py` capture the incremental GCC workaround against its retained build volume. They are provenance/build tools, not prerequisites for ordinary HLSX managed builds. The original uncorrected archive is not a supported runtime input.

The Windows evidence tools take explicit source/build paths: `tools/AuditSourceBuiltDxc.cs` records source-build provenance, and `tools/CollectWindowsDxcRelease.cs` collects the qualified binary layout. Run either with the .NET 10 SDK; use its usage message for arguments. Build records may contain machine-specific paths and should not be published automatically.

Archive pins describe the existing artifacts; these recipes do not guarantee byte-identical rebuilds. Preserve applicable upstream license and notice files. SDK/DIA and other linked build-input redistribution terms require separate review before distributing native binaries.
