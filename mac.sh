#!/bin/bash
# macOS 自带的 Bash 3.2 即可运行。
set -euo pipefail
cd "$(dirname "$0")"
action=${1:-run}
case "$action" in
    run|editor|build|check|test) ;;
    *) echo "用法  bash mac.sh [run|editor|build|check|test]" >&2; exit 2 ;;
esac

fail() {
    echo "$*" >&2
    exit 1
}

[[ "$(uname -s)" == Darwin ]] || fail "请在 Mac 上运行。Windows 请用 dev.cmd。"
for model in Data/*.wxa; do
    if [[ ! -s "$model" ]] || [[ "$(head -c 7 "$model")" == 'version' ]]; then
        fail "$model 缺少资源数据。请在已克隆的仓库里运行 git lfs pull，或解压完整离线包。"
    fi
done
[[ -f Data/FlightModels.wxa && -f Data/Adult.wxa && -f Data/Youth.wxa && -f Data/GroundModels.wxa ]] ||
    fail "缺少模型包，请检查完整工程或执行 git lfs pull。"

arch=$(uname -m)
if [[ "$(sysctl -n hw.optional.arm64 2>/dev/null || true)" == 1 ]]; then
    arch=arm64
fi
case "$arch" in
    arm64)
        sdk_arch=arm64
        engine_sha=bc0f45b37ae5ba971d2d679f6094801ed7dce044e8fe83d09079fc2d4ab5b0263a22b642e5a55c57ba5922b18028d0e52f60c13b9355bbcd8de11cf65961ef11
        sdk_sha=4930fde3d05c805ea811953d18fdad639dc5b06d865a24a5cbfa19552ec136b5cd30795d73c9cac5df4ec7e3f8c9236df154d2edb3ee3adbee0156f674cf4543
        ;;
    x86_64)
        sdk_arch=x64
        engine_sha=8ccd66d914261b497b1c8d763cac8e622ff9acf8731c470d6160e2c56c8b960449df8b710374200084f2cfd4424c1f63d87183e7919709c2a4df825a7e48c496
        sdk_sha=7bfabbb3225bf94932bbc22e2bd736b4198c4411845de25e0f20c890acc018d3748932e243110a378d328e4fef46869e484d74078b180fbf596f5ded22db77e5
        ;;
    *) fail "无法识别 Mac 芯片 $arch" ;;
esac

# 离线包内置原始压缩文件。Git 克隆首次启动时从官方地址补齐。
prepare_archive() {
    local name=$1 base=$2 sha=$3
    local file=".mac-tools/$name"
    if [[ ! -f "$file" ]]; then
        mkdir -p .mac-tools
        echo "正在下载 $name"
        curl --fail --location --retry 3 --connect-timeout 20 --output "$file.$$.part" "$base/$name"
        printf '%s  %s\n' "$sha" "$file.$$.part" | shasum -a 512 -c - || fail "$name 下载校验失败，请重试。"
        mv "$file.$$.part" "$file"
    else
        printf '%s  %s\n' "$sha" "$file" | shasum -a 512 -c - || fail "$name 校验失败，请重新解压开发包。"
    fi
}

root="$HOME/Library/Application Support/WenXian/Development"
toolchain="$root/4.8-10.0.405-$arch"
engine="Godot_mono.app/Contents/MacOS/Godot"
if [[ ! -x "$toolchain/$engine" || ! -x "$toolchain/dotnet/dotnet" ]]; then
    echo "正在准备 $arch 开发环境，首次解压需要一些时间。"
    godot_zip="Godot_v4.8-stable_mono_macos.$arch.zip"
    sdk_tar="dotnet-sdk-10.0.405-osx-$sdk_arch.tar.gz"
    prepare_archive "$godot_zip" https://github.com/godotengine/godot-builds/releases/download/4.8-stable "$engine_sha"
    prepare_archive "$sdk_tar" https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405 "$sdk_sha"
    mkdir -p "$root"
    staging=$(mktemp -d "$root/.setup.XXXXXXXX")
    ditto -x -k ".mac-tools/$godot_zip" "$staging"
    mkdir "$staging/dotnet"
    tar -xzf ".mac-tools/$sdk_tar" -C "$staging/dotnet"
    [[ -x "$staging/$engine" && -x "$staging/dotnet/dotnet" ]] || fail "开发工具解压不完整。"
    [[ ! -e "$toolchain" ]] || fail "请检查已有工具目录 $toolchain 后重新启动。"
    mv "$staging" "$toolchain"
fi

export DOTNET_ROOT="$toolchain/dotnet"
export PATH="$DOTNET_ROOT:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
export DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=true
godot="$toolchain/$engine"
echo "Godot 4.8 .NET · $arch · .NET SDK $(dotnet --version)"

# 编辑器内的 MSBuild 也需要在求值项目 SDK 时找到离线包源。
mkdir -p .godot/mac-packages
cp -p "$toolchain/Godot_mono.app/Contents/Resources/GodotSharp/Tools/nupkgs/"*.nupkg .godot/mac-packages/
if [[ ! -e NuGet.Config ]]; then
    cat > NuGet.Config <<'XML'
<configuration>
  <packageSources>
    <clear />
    <add key="Godot-4.8" value="./.godot/mac-packages" />
  </packageSources>
</configuration>
XML
fi
if [[ "$action" == test ]]; then
    shift
    if [[ $# == 0 ]]; then set -- --storage; fi
    mkdir -p .godot/checks
    output=$(mktemp -d "$PWD/.godot/checks/sim.XXXXXXXX")
    echo "回归输出 $output"
    exec dotnet run --project Tests/Tests.csproj -c Release -- "--out=$output" "$@"
fi
# Godot loads Debug from the source tree. Keep the editor debuggable, but
# compile the play, build and startup-check paths with optimized C# loops.
if [[ "$action" == editor ]]; then
    dotnet build WenXian.csproj --nologo
else
    dotnet build WenXian.csproj --nologo -p:Optimize=true -p:TieredCompilation=true -p:TieredPGO=true
fi
# Godot hosts .NET itself when running the source project. Use the same
# compilation mode as ExportRelease from process startup, including warmup.
if [[ "$action" == run || "$action" == check ]]; then
    export DOTNET_TieredCompilation="${DOTNET_TieredCompilation:-1}"
    export DOTNET_TieredPGO="${DOTNET_TieredPGO:-1}"
    export DOTNET_TC_CallCountingDelayMs="${DOTNET_TC_CallCountingDelayMs:-0}"
    export DOTNET_TC_CallCountThreshold="${DOTNET_TC_CallCountThreshold:-3}"
fi
# Match the standalone game's parallel collector on larger Macs. Godot
# hosts the runtime, so configure only the game process, after the build.
if [[ "$action" == run || "$action" == check ]] && [[ -z "${DOTNET_gcServer:-}" ]] &&
   (( $(sysctl -n hw.logicalcpu 2>/dev/null || echo 0) >= 6 &&
      $(sysctl -n hw.memsize 2>/dev/null || echo 0) >= 16*1024*1024*1024 )); then
    export DOTNET_gcServer=1 DOTNET_GCHeapCount="${DOTNET_GCHeapCount:-4}"
    export DOTNET_GCNoAffinitize="${DOTNET_GCNoAffinitize:-1}"
    export DOTNET_GCDynamicAdaptationMode="${DOTNET_GCDynamicAdaptationMode:-0}"
fi
case "$action" in
    build) exit 0 ;;
    editor) exec "$godot" --editor --path "$PWD" ;;
    run) exec "$godot" --path "$PWD" ;;
    check)
        mkdir -p .godot/checks
        log=$(mktemp "$PWD/.godot/checks/startup.XXXXXXXX")
        "$godot" --headless --path "$PWD" --quit-after 5 --log-file "$log"
        grep -F 'WENXIAN READY' "$log" || fail "启动检查未通过，请查看 $log"
        ;;
esac
