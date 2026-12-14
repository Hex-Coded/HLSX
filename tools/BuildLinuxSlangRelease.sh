#!/usr/bin/env bash
set -Eeuo pipefail
trap 'status=$?; printf "ERROR: Slang build failed at line %s (exit %s): %s\n" "$LINENO" "$status" "$BASH_COMMAND" >&2' ERR

fail() { printf 'ERROR: %s\n' "$*" >&2; exit 1; }

version=2026.14.1
base=7c58a326b
out=/out
work=/work
source="$work/source"
build="$work/build"
packageOnly=${HLSX_SLANG_PACKAGE_ONLY:-0}
[[ "$packageOnly" == 0 || "$packageOnly" == 1 ]] || fail "Invalid package-only setting"
archive="hlsx-slang-$version-linux-x64-glibc-2.28.tar.gz"
upstream="slang-$version-linux-x86_64-glibc-2.28.tar.gz"
upstreamUrl="https://github.com/shader-slang/slang/releases/download/v$version/$upstream"
upstreamHash=07cf4274f5f1f976d75554cc5c1cc4bd993a9a92442a7726fa701aa457183a26
dxcArchive="hlsx-dxc-1.9.2602.24-linux-x64-glibc-2.28.tar.gz"
dxcHash=450bc6a8779ae4547c03ecfd413b553070e206ad7763f95ee85b78f23356abed
image=$(tr -d '\r\n' < "$out/build-image.txt")
[[ "$image" =~ ^quay\.io/pypa/manylinux_2_28_x86_64@sha256:[a-f0-9]{64}$ ]]
[[ $(uname -m) == x86_64 && $(getconf GNU_LIBC_VERSION) == 'glibc 2.28' ]]
if [[ -e "$out/$archive" ]]; then
    [[ -f "$out/$archive.sha256" ]] || fail "Existing archive is missing its checksum: $archive"
    (cd "$out" && sha256sum -c "$archive.sha256")
    echo 'Existing release candidate retained; no rebuild needed.'
    exit 0
fi
[[ ! -e "$out/$archive.sha256" ]]
[[ $(grep -c '^From [0-9a-f]\{40\} Mon Sep 17 00:00:00 2001' /input.patch) == 2 ]]
grep -q '^From 01897fac2' /input.patch
grep -q '^From 62148ccc8' /input.patch
printf '%s  %s\n' "$dxcHash" "$out/$dxcArchive" | sha256sum -c -
if ! command -v ninja >/dev/null; then
    /opt/python/cp311-cp311/bin/python -m pip install --disable-pip-version-check ninja==1.13.0
    export PATH="/opt/python/cp311-cp311/bin:$PATH"
fi
for tool in git cmake ninja cc c++ readelf sha256sum tar curl ldd; do command -v "$tool"; done
identity=$(printf '%s\n' "$image" "$version" "$(sha256sum /input.patch | cut -d' ' -f1)" "$upstreamHash" "$dxcHash" 'slang-linux-release-v1' "$(cc --version | sed -n '1p')" "$(c++ --version | sed -n '1p')" "$(cmake --version | sed -n '1p')" "$(ninja --version)")
if [[ "$packageOnly" == 1 ]]; then
    [[ -f "$work/build-identity.txt" && -d "$source/.git" && -f "$build/CMakeCache.txt" && -f "$build/build-Release.ninja" && -x "$build/Release/bin/slangc" ]] || fail 'No retained completed Release build found. Packaging-only mode will not compile.'
fi
if [[ -f "$work/build-identity.txt" ]]; then
    [[ $(cat "$work/build-identity.txt") == "$identity" ]] || { echo 'Build cache identity mismatch.' >&2; exit 1; }
else
    [[ ! -e "$source" && ! -e "$build" ]]
    printf '%s\n' "$identity" > "$work/build-identity.txt"
fi
if [[ ! -d "$source/.git" ]]; then
    clone=$(mktemp -d "$work/clone.XXXXXX")
    git clone --branch "v$version" --depth 1 https://github.com/shader-slang/slang.git "$clone"
    git -C "$clone" rev-parse HEAD | grep -q "^$base"
    git -C "$clone" -c user.name='HLSX release builder' -c user.email='build@hlsx.dev' am /input.patch
    git -C "$clone" rev-parse HEAD > "$clone/.git/hlsx-patched-revision"
    mv "$clone" "$source"
fi
[[ $(git -C "$source" rev-parse HEAD) == "$(cat "$source/.git/hlsx-patched-revision")" ]]
[[ $(git -C "$source" rev-list --count "v$version..HEAD") == 2 ]]
if [[ "$packageOnly" == 0 ]]; then
    git -C "$source" submodule update --init --recursive --jobs 8
fi
[[ -z $(git -C "$source" status --porcelain --untracked-files=no) ]]
if git -C "$source" submodule status --recursive | grep -Eq '^[-+U]'; then exit 1; fi

# Match the portable upstream distribution's optional CPU LLVM component.
# The glibc 2.28 archive need not contain it; do not fetch the newer-glibc package.
echo 'Checking optional LLVM component in the pinned portable Slang archive...'
if [[ ! -f "$work/$upstream" ]]; then
    curl --fail --location --retry 3 --output "$work/$upstream.partial" "$upstreamUrl"
    printf '%s  %s\n' "$upstreamHash" "$work/$upstream.partial" | sha256sum -c -
    mv "$work/$upstream.partial" "$work/$upstream"
fi
printf '%s  %s\n' "$upstreamHash" "$work/$upstream" | sha256sum -c -
mkdir -p "$work/upstream"
tar -xf "$work/$upstream" -C "$work/upstream"
llvm=$(find "$work/upstream" -type f -name 'libslang-llvm.so' -print -quit)
if [[ -z "$llvm" ]]; then llvm=$(find "$work/upstream" -name 'libslang-llvm.so' -print -quit); fi
if [[ -z "$llvm" ]]; then llvm=$(find "$work/upstream" -type f -name 'libslang-llvm.so.*' ! -name '*.dwarf' ! -name '*.debug' ! -name '*.dwo' ! -name '*.dwp' -print -quit); fi
if [[ -n "$llvm" ]]; then
    [[ -f "$llvm" ]] || fail "Portable LLVM library is a broken link: $llvm"
    # Give CMake the expected unversioned filename even when the archive uses a versioned library.
    mkdir -p "$work/llvm-input"
    cp -L "$llvm" "$work/llvm-input/libslang-llvm.so"
    llvm="$work/llvm-input/libslang-llvm.so"
    llvmOptions=(-DSLANG_SLANG_LLVM_FLAVOR=FETCH_BINARY "-DSLANG_SLANG_LLVM_BINARY_URL=$llvm")
    llvmStatus='Included: pinned portable upstream LLVM'
else
    llvmOptions=(-DSLANG_SLANG_LLVM_FLAVOR=DISABLE -DSLANG_SLANG_LLVM_BINARY_URL=)
    llvmStatus='Not included: optional CPU LLVM absent from pinned portable upstream archive'
fi
printf '%s\n' "$llvmStatus"
printf '%s\n' "$llvmStatus" > "$work/llvm-component.txt"

if [[ "$packageOnly" == 1 ]]; then
    echo 'Packaging retained Release build only; configuration and compilation are disabled.'
    grep -Fxq "CMAKE_HOME_DIRECTORY:INTERNAL=$source" "$build/CMakeCache.txt" || fail 'Cached source directory mismatch'
    grep -Fxq 'CMAKE_CONFIGURATION_TYPES:STRING=Release' "$build/CMakeCache.txt" || grep -Fxq 'CMAKE_CONFIGURATION_TYPES:UNINITIALIZED=Release' "$build/CMakeCache.txt" || fail 'Cached configuration is not Release-only'
else
    echo 'Configuring patched Slang Release x64...'
    # Keep the same shader backends as Windows. Avoid triggering a second DXC source build.
    cmake -S "$source" -B "$build" -G 'Ninja Multi-Config' -DCMAKE_CONFIGURATION_TYPES=Release \
        -DSLANG_ENABLE_CUDA=OFF -DSLANG_ENABLE_OPTIX=OFF -DSLANG_ENABLE_NVAPI=OFF -DSLANG_ENABLE_AFTERMATH=OFF \
        -DSLANG_ENABLE_GFX=OFF -DSLANG_ENABLE_SLANG_RHI=OFF -DSLANG_ENABLE_EXAMPLES=OFF -DSLANG_ENABLE_TESTS=OFF \
        -DSLANG_ENABLE_REPLAYER=OFF -DSLANG_ENABLE_XLIB=OFF -DSLANG_ENABLE_DXIL=ON -DSLANG_DXC_BUILD_FROM_SOURCE=OFF \
        "${llvmOptions[@]}"
    echo 'Building patched Slang Release x64...'
    cmake --build "$build" --config Release --parallel "${SLANG_BUILD_JOBS:-4}"
fi
[[ -z $(git -C "$source" status --porcelain --untracked-files=no) ]]

# Package compiler runtime only. DXC remains owned by the separately qualified DXC archive.
payload=$(mktemp -d "$work/payload.XXXXXX")
smoke=$(mktemp -d "$work/smoke.XXXXXX")
trap 'rm -rf "$payload" "$smoke"; rm -f "$out/$archive.partial" "$out/$archive.sha256.partial"; echo "Build workspace retained at $work"' EXIT
mkdir -p "$payload/bin" "$payload/lib" "$payload/provenance" "$smoke/flat" "$smoke/dxc"
cp -L "$build/Release/bin/slangc" "$payload/bin/"
for dir in "$build/Release/lib" "$build/Release/bin"; do
    [[ -d "$dir" ]] || continue
    while IFS= read -r -d '' library; do
        name=$(basename "$library")
        case "$name" in
            libdxcompiler.so*|libdxil.so*|*.dwarf|*.debug|*.dwo|*.dwp) continue ;;
        esac
        # A filename matching *.so* alone is not sufficient to identify a runtime library.
        if ! readelf -h "$library" | grep -E 'Type:[[:space:]]+DYN' >/dev/null; then
            fail "Unexpected non-shared-library in runtime output: $library"
        fi
        if ! readelf -l "$library" | grep -E '^[[:space:]]+DYNAMIC[[:space:]]' >/dev/null; then
            fail "Shared library has no dynamic segment: $library"
        fi
        if [[ -f "$payload/lib/$name" ]]; then
            cmp "$library" "$payload/lib/$name"
        else
            cp -L "$library" "$payload/lib/$name"
        fi
    done < <(find "$dir" -maxdepth 1 \( -type f -o -type l \) -name '*.so*' -print0)
done
if [[ -n "$llvm" ]]; then
    cp -L "$llvm" "$payload/lib/libslang-llvm.so"
fi
[[ -f "$payload/lib/libslang.so" || -f "$payload/lib/libslang-compiler.so" || -f "$payload/lib/libslang-compiler.so.0.$version" || -f "$payload/lib/libslang-compiler.so.$version" ]] || fail "Missing patched Slang shared library"
cp "$source/LICENSE" "$source/README.md" "$payload/"
cp -a "$source/LICENSES" "$payload/"
mkdir -p "$payload/notices/SlangExternal" "$payload/notices/SlangUpstream"
# Retain original dependency notices and the notice set accompanying the LLVM binary.
find "$source/external" -type f \( -iname 'license*' -o -iname 'copying*' -o -iname 'notice*' -o -iname 'copyright*' \) -print0 | while IFS= read -r -d '' file; do
    install -D -m 644 "$file" "$payload/notices/SlangExternal/${file#"$source/external/"}"
done
find "$work/upstream" -type f \( -iname 'license*' -o -iname 'copying*' -o -iname 'notice*' -o -ipath '*/LICENSES/*' \) -print0 | while IFS= read -r -d '' file; do
    install -D -m 644 "$file" "$payload/notices/SlangUpstream/${file#"$work/upstream/"}"
done
cp /input.patch "$payload/provenance/slang-2026.14.1-hlsx.patch"
cp "$work/build-identity.txt" "$work/llvm-component.txt" "$build/CMakeCache.txt" "$payload/provenance/"
git -C "$source" rev-parse HEAD > "$payload/provenance/revision.txt"
git -C "$source" submodule status --recursive > "$payload/provenance/submodules.txt"
{ cat /etc/os-release; getconf GNU_LIBC_VERSION; cc --version; c++ --version; cmake --version; ninja --version; } > "$payload/provenance/toolchain.txt"

# Verify every included ELF against the portable baseline, not just the main compiler.
check_floor() {
    local report=$1 family=$2 floor=$3 highest
    highest=$(grep -oE "Name: ${family}_[0-9]+(\.[0-9]+)+" "$report" | sed "s/Name: ${family}_//" | sort -Vu | tail -1 || true)
    if [[ -n "$highest" && $(printf '%s\n' "$highest" "$floor" | sort -V | tail -1) != "$floor" ]]; then
        echo "$report requires $family $highest (target maximum $floor)" >&2
        return 1
    fi
    printf '%s: %s %s\n' "$(basename "$report")" "$family" "${highest:-none}"
}
cp "$payload/bin/slangc" "$payload/lib/"* "$smoke/flat/"
tar -xf "$out/$dxcArchive" -C "$smoke/dxc"
cp "$smoke/dxc/lib/libdxcompiler.so" "$smoke/flat/"
for binary in "$payload/bin/slangc" "$payload/lib/"*; do
    name=$(basename "$binary")
    readelf -h "$binary" > "$payload/provenance/$name.elf.txt"
    grep -q 'Class:.*ELF64' "$payload/provenance/$name.elf.txt"
    grep -q 'Machine:.*X86-64' "$payload/provenance/$name.elf.txt"
    readelf -d "$binary" > "$payload/provenance/$name.dependencies.txt"
    readelf --version-info "$binary" > "$payload/provenance/$name.versions.txt"
    check_floor "$payload/provenance/$name.versions.txt" GLIBC 2.28
    check_floor "$payload/provenance/$name.versions.txt" GLIBCXX 3.4.25
    check_floor "$payload/provenance/$name.versions.txt" CXXABI 1.3.11
    env -u LD_PRELOAD LD_LIBRARY_PATH="$smoke/flat" ldd "$smoke/flat/$name" > "$payload/provenance/$name.ldd.txt"
    if grep -q 'not found' "$payload/provenance/$name.ldd.txt"; then cat "$payload/provenance/$name.ldd.txt"; exit 1; fi
done
slangc() { env -u LD_PRELOAD LD_LIBRARY_PATH="$smoke/flat" "$smoke/flat/slangc" "$@"; }
cat > "$smoke/smoke.slang" <<'SHADER'
float4 main(float4 position : SV_POSITION) : SV_TARGET { return float4(frac(position.xy * 0.01), 0.25, 1.0); }
SHADER
{
    slangc -version
    slangc "$source/tests/metal/preserve-params-linked.slang" -target metal -preserve-params -no-mangle -entry pixelMain -stage fragment -entry vertexMain -stage vertex -O2 -o "$smoke/linked.metal"
    [[ $(grep -o 'buffer(0)' "$smoke/linked.metal" | wc -l) -ge 2 ]]
    slangc "$smoke/smoke.slang" -target spirv -entry main -stage fragment -o "$smoke/smoke.spv"
    slangc "$smoke/smoke.slang" -target wgsl -entry main -stage fragment -o "$smoke/smoke.wgsl"
    slangc "$smoke/smoke.slang" -target dxil -profile sm_6_0 -entry main -stage fragment -o "$smoke/smoke.dxil"
    env -u LD_LIBRARY_PATH -u LD_PRELOAD "$smoke/dxc/bin/dxv" "$smoke/smoke.dxil"
    for file in "$smoke/linked.metal" "$smoke/smoke.spv" "$smoke/smoke.wgsl" "$smoke/smoke.dxil"; do [[ -s "$file" ]]; done
    echo 'Portable Slang smoke checks passed.'
} 2>&1 | tee "$payload/provenance/smoke-test.txt"
(cd "$payload" && sha256sum bin/slangc lib/* > provenance/binary-hashes.sha256)
tar -C "$payload" -czf "$out/$archive.partial" bin lib LICENSE LICENSES README.md notices provenance
hash=$(sha256sum "$out/$archive.partial" | cut -d' ' -f1)
printf '%s  %s\n' "$hash" "$archive" > "$out/$archive.sha256.partial"
mv "$out/$archive.partial" "$out/$archive"
mv "$out/$archive.sha256.partial" "$out/$archive.sha256"
echo "Release candidate: $out/$archive"
