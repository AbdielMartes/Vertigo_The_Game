#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 2 ]]; then
    echo "Usage: bash scripts/publish.sh client|server RID" >&2
    exit 2
fi

case "$1" in
    client) project=src/Client/Vertigo.Client.UI/Vertigo.Client.UI.csproj; executable=Vertigo.Client.UI ;;
    server) project=src/Server/Vertigo.Server.Host/Vertigo.Server.Host.csproj; executable=Vertigo.Server.Host ;;
    *) echo "Invalid application." >&2; exit 2 ;;
esac

case "$2" in
    win-x64|win-arm64) executable="$executable.exe" ;;
    osx-x64|osx-arm64) ;;
    *) echo "Unsupported target runtime." >&2; exit 2 ;;
esac

root="$(CDPATH= cd -- "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd -- "$root"
parent="$root/publish/$1"
destination="$parent/$2"
lock="$root/publish/.lock"
mkdir -p "$parent"
if ! mkdir "$lock"; then
    echo "Publication is already in progress or a previous lock remains." >&2
    exit 1
fi

staging=
cleanup() {
    if [[ -n "$staging" ]]; then
        rm -rf -- "$staging"
    fi
    rmdir -- "$lock"
}
trap cleanup EXIT
trap 'exit 1' HUP INT TERM

if [[ -e "$destination" || -L "$destination" ]]; then
    echo "Destination already exists; move it before publishing." >&2
    exit 1
fi

staging="$(mktemp -d "$parent/.$2.XXXXXXXX")"
if ! dotnet publish "$root/$project" -c Release -r "$2" --self-contained true \
    -p:PublishTrimmed=false -p:PublishSingleFile=false -p:PublishAot=false \
    -p:DebugType=None -p:DebugSymbols=false -o "$staging"; then
    echo "dotnet publish failed." >&2
    exit 1
fi
if [[ ! -f "$staging/$executable" ]]; then
    echo "Published executable is missing." >&2
    exit 1
fi

# Some native packages copy symbols independently of the project build settings.
find "$staging" -type f -iname '*.pdb' -delete
install -m 644 "$root/docs/deployment/$1.md" "$staging/README.md"
if [[ "$1" == server ]]; then
    install -m 644 "$root/docs/deployment/transfer.md" "$staging/TRANSFER.md"
    install -m 644 "$root/docs/deployment/appsettings.example.json" "$staging/appsettings.example.json"
    install -m 644 "$root/src/Server/Vertigo.Server.Host/Transport/Certificates/README.md" "$staging/CERTIFICATES.md"
    install -m 644 "$root/src/Server/Vertigo.Server.Host/Transport/Certificates/openssl.cnf" "$staging/openssl.cnf"
fi

if [[ -e "$destination" || -L "$destination" ]]; then
    echo "Destination already exists; move it before publishing." >&2
    exit 1
fi
mv -- "$staging" "$destination"
staging=
printf 'Published to %s\n' "$destination"
if [[ "$1" == client ]]; then
    echo "Provision the verified public CA before distribution."
fi
