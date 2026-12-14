#!/usr/bin/env bash
# Run inside the recorded manylinux_2_28 x86_64 build image; no HLSX checkout is modified.
set -euo pipefail

out=/out
revision=d355aa8364d34df3f0822ba0de8d1dfc75ae6f48
version=1.9.2602.24
archive="hlsx-dxc-${version}-linux-x64-glibc-2.28-gcc14-fix.tar.gz"
repair=${HLSX_DXC_INCREMENTAL_REPAIR:-0}
[[ "$repair" == 1 ]] || { echo "This is an incremental repair only." >&2; exit 1; }
image=$(tr -d '\r\n' < "$out/build-image.txt")
[[ "$image" == "quay.io/pypa/manylinux_2_28_x86_64@sha256:a68affc83eb85ea2d53c3ae9a72166148da53633b0a0e78b09b4ada08d958f5e" ]]
[[ "$image" =~ ^quay\.io/pypa/manylinux_2_28_x86_64@sha256:[a-f0-9]{64}$ ]]
[[ $(uname -m) == x86_64 ]]
[[ $(getconf GNU_LIBC_VERSION) == 'glibc 2.28' ]]
if [[ -e "$out/$archive" || -e "$out/$archive.sha256" ]]; then
    echo 'Release candidate already exists; move it out of the output directory before rebuilding.' >&2
    exit 1
fi
# The recorded image may not include Ninja. Install the same pinned version
# used in the first successful compilation, inside the container only.
if ! command -v ninja >/dev/null; then
    /opt/python/cp311-cp311/bin/python -m pip install --disable-pip-version-check ninja==1.13.0
    export PATH="/opt/python/cp311-cp311/bin:$PATH"
fi
for tool in git cmake ninja cc c++ readelf sha256sum tar gzip; do command -v "$tool"; done

# The launcher mounts a dedicated Docker volume here. Keep the expensive
# source/build tree on failure; packaging uses a fresh temporary directory.
work=${DXC_WORK_DIR:-$(mktemp -d)}
[[ -f "$work/build-identity.txt" && -d "$work/source/.git" && -f "$work/build/build.ninja" ]] || { echo "No retained DXC build cache." >&2; exit 1; }
identity=$(printf '%s\n' "$image" "$revision" 'linux-x64-release-no-zlib-v1' "$(cc --version | sed -n '1p')" "$(c++ --version | sed -n '1p')" "$(cmake --version | sed -n '1p')" "$(ninja --version)")
if [[ -f "$work/build-identity.txt" ]]; then
    [[ $(cat "$work/build-identity.txt") == "$identity" ]] || { echo 'Build cache identity mismatch. Use a fresh dedicated volume.' >&2; exit 1; }
else
    [[ ! -e "$work/source" && ! -e "$work/build" ]] || { echo 'Unidentified build cache. Use a fresh dedicated volume.' >&2; exit 1; }
    printf '%s\n' "$identity" > "$work/build-identity.txt"
fi
source="$work/source"
build="$work/build"
payload=$(mktemp -d "$work/payload.XXXXXX")
trap 'rm -rf "$payload"; rm -f "$out/$archive.partial"; echo "Build workspace retained at $work"' EXIT
mkdir -p "$payload/bin" "$payload/lib" "$payload/notices" "$payload/provenance"

[[ -f "$build/lib/libdxcompiler.so" && -f "$build/bin/dxc" && -f "$build/bin/dxv" ]] || { echo 'Existing compiled DXC cache required.' >&2; exit 1; }
printf '%s  %s\n' 450bc6a8779ae4547c03ecfd413b553070e206ad7763f95ee85b78f23356abed "$out/hlsx-dxc-${version}-linux-x64-glibc-2.28.tar.gz" | sha256sum -c -
[[ $(git -C "$source" rev-parse HEAD) == "$revision" ]]
# Check the exact recursive submodule set, not just the top-level tag.
expected=$(printf '%s\n' \
    '980971e835876dc0cde415e8f9bc646e64667bf7 external/DirectX-Headers' \
    'f88a2d766840fc825af1fc065977953ba1fa4a91 external/SPIRV-Headers' \
    'b2033ea811c6c0150982b114c3cf4d3139c65fee external/SPIRV-Tools' | LC_ALL=C sort)
actual=$(git -C "$source" submodule status --recursive | awk '{print $1 " " $2}' | LC_ALL=C sort)
[[ "$actual" == "$expected" ]]
[[ -z $(git -C "$source" status --porcelain --untracked-files=no) ]]

# GCC 14.1/14.2 host optimizer miscompiles SetUAVSRV (DXC #9014).
# Adjust only this translation unit in the generated Ninja graph; keep source clean.
object=tools/clang/lib/CodeGen/CMakeFiles/clangCodeGen.dir/CGHLSLMS.cpp.o
python=/opt/python/cp311-cp311/bin/python
"$python" /repair-rule.py "$build/build.ninja"
if [[ "$repair" == 1 ]]; then
    [[ -f "$build/$object" ]] || { echo 'Missing original compiled object; refusing full build.' >&2; exit 1; }
    ninja -C "$build" -n dxc dxcompiler dxv > "$payload/provenance/incremental-plan.txt"
    cat "$payload/provenance/incremental-plan.txt"
    check_incremental_plan() {
        local plan=$1 plannedObject
        while IFS= read -r plannedObject; do
            case "$plannedObject" in
                "$object"|tools/clang/lib/Frontend/CMakeFiles/clangFrontend.dir/InitPreprocessor.cpp.o|tools/clang/lib/Basic/CMakeFiles/clangBasic.dir/Version.cpp.o|tools/clang/tools/dxcompiler/CMakeFiles/dxcompiler.dir/dxcompilerobj.cpp.o) ;;
                *) printf 'Unrelated compilation required: %s; refusing full build.\n' "$plannedObject" >&2; return 1 ;;
            esac
        done < <(sed -nE 's/^\[[0-9]+\/[0-9]+\] Building (C|CXX) object (.*)$/\2/p' "$plan")
    }
    check_incremental_plan "$payload/provenance/incremental-plan.txt"
    if grep -q 'Re-running CMake' "$payload/provenance/incremental-plan.txt"; then
        echo 'Build graph requires regeneration; refusing incremental repair.' >&2
        exit 1
    fi
fi
ninja -C "$build" -t commands "$object" | tail -1 > "$payload/provenance/CGHLSLMS-command.txt"
grep -q -- '-fno-if-conversion' "$payload/provenance/CGHLSLMS-command.txt"
cmake --build "$build" --target dxc dxcompiler dxv --parallel "${DXC_BUILD_JOBS:-4}" 2>&1 | tee "$payload/provenance/repair-build.txt"
ninja -C "$build" -t commands "$object" | tail -1 > "$payload/provenance/CGHLSLMS-command-after.txt"
grep -q -- '-fno-if-conversion' "$payload/provenance/CGHLSLMS-command-after.txt"
printf '%s\n' 'DXC issue #9014: GCC 14.1/14.2 resource component miscompilation. CGHLSLMS.cpp only: -fno-if-conversion.' > "$payload/provenance/gcc14-workaround.txt"
[[ -z $(git -C "$source" status --porcelain --untracked-files=no) ]]
cp -L "$build/lib/libdxcompiler.so" "$payload/lib/"
cp -L "$build/bin/dxc" "$build/bin/dxv" "$payload/bin/"
chmod 755 "$payload/bin/dxc" "$payload/bin/dxv" "$payload/lib/libdxcompiler.so"

# Preserve the exact original notices identified in the reviewed source evidence.
for path in LICENSE.TXT ThirdPartyNotices.txt external/DirectX-Headers/LICENSE \
    external/SPIRV-Headers/LICENSE external/SPIRV-Tools/LICENSE \
    external/SPIRV-Tools/utils/vscode/src/lsp/LICENSE lib/DxilCompression/LICENSE.TXT \
    lib/Support/COPYRIGHT.regex test/YAMLParser/LICENSE.txt tools/clang/lib/Headers/hlsl/LICENSE.txt \
    utils/unittest/googlemock/LICENSE.txt utils/unittest/googletest/LICENSE.TXT; do
    install -D -m 644 "$source/$path" "$payload/notices/$path"
done
printf '%s\n' "$image" > "$payload/provenance/build-image.txt"
printf '%s\n' "$revision" > "$payload/provenance/revision.txt"
printf 'v%s\n' "$version" > "$payload/provenance/tag.txt"
git -C "$source" submodule status --recursive > "$payload/provenance/submodules.txt"
git -C "$source" status --porcelain --untracked-files=no > "$payload/provenance/status.txt"
{ cat /etc/os-release; getconf GNU_LIBC_VERSION; cc --version; c++ --version; cmake --version; ninja --version; } > "$payload/provenance/toolchain.txt"
cp "$build/CMakeCache.txt" "$payload/provenance/CMakeCache.txt"
cp "$work/build-identity.txt" "$payload/provenance/build-identity.txt"

# Check numeric symbol-version floors and direct ELF dependencies. Do not bundle a private libc or C++ runtime.
check_floor() {
    local report=$1 family=$2 floor=$3 highest
    highest=$(grep -oE "Name: ${family}_[0-9]+(\.[0-9]+)+" "$report" | sed "s/Name: ${family}_//" | sort -Vu | tail -1 || true)
    if [[ -n "$highest" && $(printf '%s\n' "$highest" "$floor" | sort -V | tail -1) != "$floor" ]]; then
        echo "$report requires $family $highest (target maximum $floor)" >&2
        return 1
    fi
    printf '%s: %s %s\n' "$(basename "$report")" "$family" "${highest:-none}"
}
for binary in "$payload/lib/libdxcompiler.so" "$payload/bin/dxc" "$payload/bin/dxv"; do
    name=$(basename "$binary")
    readelf -h "$binary" > "$payload/provenance/$name.elf.txt"
    grep -q 'Class:.*ELF64' "$payload/provenance/$name.elf.txt"
    grep -q 'Machine:.*X86-64' "$payload/provenance/$name.elf.txt"
    readelf -d "$binary" > "$payload/provenance/$name.dependencies.txt"
    readelf --version-info "$binary" > "$payload/provenance/$name.versions.txt"
    while IFS= read -r dependency; do
        case "$dependency" in
            libc.so.6|libm.so.6|libstdc++.so.6|libgcc_s.so.1|ld-linux-x86-64.so.2|libpthread.so.0|libdl.so.2|librt.so.1|libdxcompiler.so) ;;
            *) echo "Unexpected dependency: $dependency ($name)" >&2; exit 1 ;;
        esac
    done < <(sed -n 's/.*(NEEDED).*\[\([^]]*\)\].*/\1/p' "$payload/provenance/$name.dependencies.txt")
    check_floor "$payload/provenance/$name.versions.txt" GLIBC 2.28
    check_floor "$payload/provenance/$name.versions.txt" GLIBCXX 3.4.25
    check_floor "$payload/provenance/$name.versions.txt" CXXABI 1.3.11
done

# Smoke test using the system loader rather than the GCC toolset's LD_LIBRARY_PATH.
cat > "$work/Smoke.hlsl" <<'HLSL'
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return float4(frac(position.xy * 0.01), 0.25, 1.0);
}
HLSL
{
    env -u LD_LIBRARY_PATH -u LD_PRELOAD "$payload/bin/dxc" --version
    env -u LD_LIBRARY_PATH -u LD_PRELOAD "$payload/bin/dxc" -T ps_6_0 -E main "$work/Smoke.hlsl" -Fo "$work/Smoke.dxil"
    env -u LD_LIBRARY_PATH -u LD_PRELOAD "$payload/bin/dxv" "$work/Smoke.dxil"
    env -u LD_LIBRARY_PATH -u LD_PRELOAD "$payload/bin/dxc" -T ps_6_0 -E main -Zi -Qembed_debug "$work/Smoke.hlsl" -Fo "$work/SmokeDebug.dxil"
    env -u LD_LIBRARY_PATH -u LD_PRELOAD "$payload/bin/dxv" "$work/SmokeDebug.dxil"
    env -u LD_LIBRARY_PATH -u LD_PRELOAD "$payload/bin/dxc" -spirv -T ps_6_0 -E main "$work/Smoke.hlsl" -Fo "$work/Smoke.spv"
    od -An -tx1 -N20 "$work/Smoke.dxil"
} | tee "$payload/provenance/smoke-test.txt"
# Validate metadata independently of successful validation: newer shader models may accept the wrong type.
cat > "$work/TypedResources.hlsl" <<'HLSL'
Texture2D<float4> floatingTexture : register(t0);
Texture2D<int4> signedTexture : register(t1);
Texture2D<uint4> unsignedTexture : register(t2);
SamplerState textureSampler : register(s0);
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return floatingTexture.Sample(textureSampler, position.xy * 0.01) +
        float4(signedTexture.Load(int3(position.xy, 0))) + float4(unsignedTexture.Load(int3(position.xy, 0)));
}
HLSL
{
    for profile in ps_6_0 ps_6_9; do
        env -u LD_LIBRARY_PATH -u LD_PRELOAD "$payload/bin/dxc" -T "$profile" -E main "$work/TypedResources.hlsl" -Fo "$work/TypedResources.dxil" -Fc "$work/TypedResources.asm"
        env -u LD_LIBRARY_PATH -u LD_PRELOAD "$payload/bin/dxv" "$work/TypedResources.dxil"
        grep -E '^; floatingTexture +texture +f32 ' "$work/TypedResources.asm"
        grep -E '^; signedTexture +texture +i32 ' "$work/TypedResources.asm"
        grep -E '^; unsignedTexture +texture +u32 ' "$work/TypedResources.asm"
        cp "$work/TypedResources.asm" "$payload/provenance/TypedResources-$profile.asm"
    done
} | tee -a "$payload/provenance/smoke-test.txt"
(cd "$payload" && sha256sum lib/libdxcompiler.so bin/dxc bin/dxv > provenance/binary-hashes.sha256)
# This archive is a candidate, not an approved production pin.
tar -C "$payload" -czf "$out/$archive.partial" bin lib notices provenance
mv "$out/$archive.partial" "$out/$archive"
(cd "$out" && sha256sum "$archive" > "$archive.sha256")
echo "Release candidate: /out/$archive"
