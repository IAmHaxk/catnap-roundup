#!/usr/bin/env bash
# Builds ready-to-share archives into release/. Each one bundles the .NET runtime,
# so players do not need to install anything.
#   ./package.sh                 all four platforms
#   ./package.sh win-x64         just the ones named (linux-x64, win-x64, osx-arm64, osx-x64)
set -euo pipefail
cd "$(dirname "$0")"

rids=("$@")
[ ${#rids[@]} -eq 0 ] && rids=(linux-x64 win-x64 osx-arm64 osx-x64)
mkdir -p release

for rid in "${rids[@]}"; do
    stage="release/stage/$rid"
    rm -rf "$stage"
    dotnet publish -c Release -r "$rid" --self-contained true \
        -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=none \
        -o "$stage/CatnapRoundup"

    case "$rid" in
        win-*)
            rm -f "release/CatnapRoundup-windows-${rid#win-}.zip"
            (cd "$stage" && zip -qr "../../CatnapRoundup-windows-${rid#win-}.zip" CatnapRoundup)
            ;;
        osx-*)
            app="$stage/Catnap Roundup.app"
            mkdir -p "$app/Contents/Resources"
            mv "$stage/CatnapRoundup" "$app/Contents/MacOS"
            cp packaging/Info.plist "$app/Contents/Info.plist"
            cp packaging/icon.icns "$app/Contents/Resources/icon.icns"
            # Non-code files inside Contents/MacOS get signed via extended attributes, which zip drops,
            # leaving a broken signature. Keep assets in Resources and symlink them back for the game.
            mv "$app/Contents/MacOS/assets" "$app/Contents/Resources/assets"
            ln -s ../Resources/assets "$app/Contents/MacOS/assets"
            # The bundle needs a sealed ad-hoc signature or macOS calls the download "damaged".
            # codesign only exists on a Mac, so macOS archives built elsewhere must be signed before release.
            if command -v codesign >/dev/null; then
                codesign --force --deep --sign - "$app"
            else
                echo "WARNING: codesign not found; $app is not signed and macOS will report it as damaged." >&2
            fi
            rm -f "release/CatnapRoundup-macos-${rid#osx-}.zip"
            (cd "$stage" && zip -qry "../../CatnapRoundup-macos-${rid#osx-}.zip" "Catnap Roundup.app")
            ;;
        linux-*)
            tar -czf "release/CatnapRoundup-linux-${rid#linux-}.tar.gz" -C "$stage" CatnapRoundup
            ;;
    esac
done

rm -rf release/stage
ls -lh release
