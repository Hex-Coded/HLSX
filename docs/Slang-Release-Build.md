# Slang build provenance

HLSX uses [Slang v2026.14.1](https://github.com/shader-slang/slang/releases/tag/v2026.14.1), base `7c58a326b`, with two Metal preserve-params fixes from [PR #15045](https://github.com/shader-slang/slang/pull/15045). The exact backport is retained at `native/slang/patches/slang-2026.14.1-hlsx.patch` (SHA-256 `4388fb30118bb13ee1cc52716885f1b6c56e8a486476020d68524f7e7b082a9c`). Upstream commits: `85cbf8c7e148647726168a527dd9221a02d7bd36` and `c5bd6d91d351661ff19ad6cdf998f27f0c3f233a`.

The Windows build tag is `2026.14.1-2-g7382d33`; Linux is `2026.14.1-2-g55dce4d`. Windows uses x64 MSVC and CMake Ninja Multi-Config Release, with CUDA, OptiX, NVAPI, Aftermath, GFX, RHI, examples, tests and replayer disabled. Linux uses the manylinux_2_28 x64 image. The Linux compiler and library report GLIBC 2.17, GLIBCXX 3.4.22 and CXXABI 1.3.9.

The original Linux build and packaging recipes are in `tools/BuildLinuxSlangRelease.*` and `tools/PackageLinuxSlangRelease.bat`. They record the inputs used for the existing archive, including its original DXC smoke input; that earlier DXC archive must not be used as a production runtime. These recipes are not required to build managed HLSX. Exact provisioner archive pins are in [Native provisioning](Native-Provisioning.md).

The original Windows Slang archive contains an upstream optional CPU LLVM backend, which HLSX does not use or stage in its shader runtime. Do not distribute that original archive as the HLSX native payload. The provisioned runtime excludes CPU LLVM and preserves applicable notices. Slang is Apache-2.0 WITH LLVM-exception; its patch and third-party components retain their applicable licenses.
