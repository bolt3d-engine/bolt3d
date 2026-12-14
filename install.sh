#!/usr/bin/env bash
#
# Installs Bolt3D for the current user on macOS and Linux: gets the .NET SDK (into a folder of its own) and the source,
# builds, and installs the editor as an application and the command line tool "bolt". No administrator rights.
#
#   bash install.sh              install, or update what is installed
#   bash install.sh --uninstall  remove it
#   bash install.sh --help       all options
#
# docs/install.md says what goes where. Written for bash 3.2, the one macOS has. The whole script is read before anything
# runs (see the last line), so a download that breaks off does nothing.

set -euo pipefail

REPOSITORY="https://github.com/bolt3d-engine/bolt3d"
DOTNET_INSTALL_SCRIPT="https://dot.net/v1/dotnet-install.sh"
# Blitz Research's own release of Blitz3D, at the commit Bolt is tested with (tests/Bolt.Blitz.Tests/Corpus.cs).
BLITZ3D_REPOSITORY="https://github.com/blitz-research/blitz3d"
BLITZ3D_COMMIT="6beb288cb5962393684a59a4a44ac11524894939"
BUNDLE_ID="io.github.bolt3d-engine.bolt3d"
PROFILE_MARK="# Added by the Bolt3D installer"

usage() {
    cat <<'END'
Installs Bolt3D for the current user, or updates it.

  bash install.sh [options]

  --git             get the source with git (the default when git is there)
  --zip             get the source as an archive from GitHub, without git
  --branch <name>   the branch to install (default: main)
  --source <folder> build this copy of the source instead of downloading one
  --samples         also get Blitz3D's own samples, tutorials, games and media
  --no-samples      do not get them, and do not ask
  --own-dotnet      download .NET even when this computer has a suitable SDK
  --keep-tools      keep the downloaded .NET SDK, packages and source (about 1.5 GB), so that updates are quicker
  --no-path         do not add the folder of the "bolt" command to PATH
  --prefix <folder> install below this folder instead of your home folder
  --yes             ask nothing; take the default answers
  --uninstall       remove Bolt3D; your settings, projects and saved games stay
  --help            show this
END
}

say()  { printf '%s\n' "$*"; }
step() { printf '\n==> %s\n' "$*"; }
warn() { printf 'Note: %s\n' "$*" >&2; }
die()  { printf '\nError: %s\n' "$*" >&2; exit 1; }

# --- Questions -------------------------------------------------------------------------------------------------------

# Asks on the terminal, also when the script itself comes through a pipe (curl ... | bash). ANSWER is the reply, or the
# default when there is nobody to ask.
ask() {     # <question> <default>
    ANSWER="$2"
    if [ "$ASSUME_YES" = 1 ] || ! { : </dev/tty; } 2>/dev/null; then return 0; fi
    printf '%s ' "$1" >/dev/tty
    local reply=""
    IFS= read -r reply </dev/tty || true
    if [ -n "$reply" ]; then ANSWER="$reply"; fi
}

yes_no() {  # <question> <default: y or n>
    ask "$1" "$2"
    case "$ANSWER" in [yY]*) return 0 ;; *) return 1 ;; esac
}

# --- Small tools -----------------------------------------------------------------------------------------------------

has() { command -v "$1" >/dev/null 2>&1; }

# macOS has a /usr/bin/git that only offers to install Apple's command line tools.
has_git() {
    has git || return 1
    if [ "$OS" = mac ] && [ "$(command -v git)" = /usr/bin/git ]; then xcode-select -p >/dev/null 2>&1 || return 1; fi
    return 0
}

download() {    # <url> <file>
    if has curl; then
        curl --fail --location --silent --show-error --proto '=https' --retry 3 --output "$2" "$1"
    elif has wget; then
        wget --quiet --output-document="$2" "$1"
    else
        die "curl or wget is needed to download files."
    fi
}

# What the last installation recorded; empty when there is none.
recorded() {    # <key>
    if [ -f "$RECORD" ]; then sed -n "s/^$1=//p" "$RECORD" | head -n 1; fi
}

# A name and checksum for every file below a folder, sorted.
checksums() {   # <folder>
    (cd "$1" && find . -type f ! -name .DS_Store -exec cksum {} + | LC_ALL=C sort)
}

list_files() {  # <folder>
    (cd "$1" && find . -type f ! -name .DS_Store | LC_ALL=C sort)
}

# Copies the files of <from> named in standard input to <to>, leaving alone what is there already.
copy_missing() {    # <from> <to>
    local file
    while IFS= read -r file; do
        if [ -e "$2/$file" ]; then continue; fi
        mkdir -p "$(dirname "$2/$file")"
        cp -p "$1/$file" "$2/$file"
    done
}

# Nothing is replaced or removed while it runs.
stop_if_running() {
    local running
    # shellcheck disable=SC2009  # pgrep -f takes a pattern, and a path can hold anything
    running="$(ps -axo command= 2>/dev/null | grep -F -e "$APP_BIN/Bolt." -e "$ROOT/.local/bin/bolt " | grep -vF "grep -F" || true)"
    if [ -n "$running" ]; then die "Bolt3D, or a program it started, is running. Close it, then run this again."; fi
}

# --- Where things go -------------------------------------------------------------------------------------------------

find_system() {
    case "$(uname -s)" in
        Darwin) OS=mac ;;
        Linux)  OS=linux ;;
        *) die "This script is for macOS and Linux. On Windows use install.ps1." ;;
    esac
    local machine
    machine="$(uname -m)"
    # A terminal running under Rosetta reports an Intel processor.
    if [ "$OS" = mac ] && [ "$(sysctl -n hw.optional.arm64 2>/dev/null || true)" = 1 ]; then machine=arm64; fi
    case "$machine" in
        arm64|aarch64) ARCH=arm64 ;;
        x86_64|amd64)  ARCH=x64 ;;
        *) die "There is no Bolt3D for this processor ($machine)." ;;
    esac
    if [ "$OS" = mac ]; then RID="osx-$ARCH"; else RID="linux-$ARCH"; fi
    if [ "$OS" = linux ] && ls /lib/ld-musl-* >/dev/null 2>&1 && ! ls /lib*/ld-linux* /lib/*/ld-linux* >/dev/null 2>&1; then
        die "This Linux uses musl (Alpine, for example), which Bolt3D's window library does not support."
    fi
}

set_places() {
    ROOT="${PREFIX:-$HOME}"
    if [ "$OS" = mac ]; then
        DATA="$ROOT/Library/Application Support/Bolt3D"
        APP="$ROOT/Applications/Bolt3D.app"
        APP_BIN="$APP/Contents/MacOS"
    else
        local share="$ROOT/.local/share"
        if [ -z "$PREFIX" ] && [ -n "${XDG_DATA_HOME:-}" ]; then share="$XDG_DATA_HOME"; fi
        SHARE="$share"
        DATA="$share/bolt3d"
        APP="$DATA/app"
        APP_BIN="$APP"
    fi
    LINK="$ROOT/.local/bin/bolt"
    SAMPLES_DIR="$ROOT/Documents/Blitz3D samples"
    if [ "$OS" = linux ] && [ -z "$PREFIX" ] && has xdg-user-dir; then
        SAMPLES_DIR="$(xdg-user-dir DOCUMENTS)/Blitz3D samples"
    fi
    RECORD="$DATA/install.txt"
    WORK="$DATA/work"           # made and removed by every run
    SAVES="$DATA/saved-games"   # what an uninstall keeps of the games' saves
}

# --- The SDK and the source ------------------------------------------------------------------------------------------

get_source() {
    if [ -n "$SOURCE" ]; then
        SRC="$(cd "$SOURCE" && pwd)" || die "There is no folder $SOURCE."
        [ -f "$SRC/tools/Bolt.Ide/Bolt.Ide.csproj" ] || die "$SRC is not a copy of Bolt3D's source."
        VERSION="local copy"
        say "Using $SRC"
        return 0
    fi
    SRC="$DATA/source"
    if [ "$METHOD" = git ]; then
        has_git || die "git is not installed. Use --zip to do without it."
        step "Getting the source with git ($BRANCH)"
        if [ ! -d "$SRC/.git" ]; then
            rm -rf "$SRC"
            git init --quiet "$SRC"
        fi
        # Only our own copy is touched; one commit deep, because the history is not needed to build.
        GIT_TERMINAL_PROMPT=0 git -C "$SRC" fetch --quiet --depth 1 "$REPOSITORY.git" "refs/heads/$BRANCH" ||
            die "Could not get the branch $BRANCH of $REPOSITORY."
        git -C "$SRC" -c advice.detachedHead=false checkout --quiet --force --detach FETCH_HEAD
        git -C "$SRC" clean -qfdx
        VERSION="$(git -C "$SRC" rev-parse --short=12 HEAD)"
    else
        step "Getting the source as an archive ($BRANCH)"
        download "$REPOSITORY/archive/refs/heads/$BRANCH.tar.gz" "$WORK/source.tar.gz" ||
            die "Could not download the branch $BRANCH of $REPOSITORY."
        mkdir "$WORK/source"
        tar -xzf "$WORK/source.tar.gz" -C "$WORK/source" --strip-components=1
        rm -rf "$SRC" "$WORK/source.tar.gz"
        mv "$WORK/source" "$SRC"
        VERSION="$BRANCH, archive of $(date +%Y-%m-%d)"
    fi
    [ -f "$SRC/tools/Bolt.Ide/Bolt.Ide.csproj" ] || die "The download is not Bolt3D's source."
}

# An SDK of the version the source is written for: the one this script got before, the computer's, or a new one in a
# folder of our own. The computer's .NET is never changed.
get_dotnet() {
    local channel own="$DATA/dotnet/dotnet" candidate
    channel="$(sed -n 's:.*<TargetFramework>net\([0-9.]*\)</TargetFramework>.*:\1:p' "$SRC/Directory.Build.props" | head -n 1)"
    [ -n "$channel" ] || die "Cannot tell which .NET the source needs (Directory.Build.props)."
    for candidate in "$own" "$(command -v dotnet || true)"; do
        if [ -z "$candidate" ] || [ ! -x "$candidate" ]; then continue; fi
        if [ "$OWN_DOTNET" = 1 ] && [ "$candidate" != "$own" ]; then continue; fi
        if [ -n "$("$candidate" --list-sdks 2>/dev/null | grep "^${channel%%.*}\." || true)" ]; then
            DOTNET="$candidate"
            say "Using the .NET SDK at $DOTNET"
            return 0
        fi
    done
    step "Downloading the .NET $channel SDK from Microsoft (about 250 MB)"
    download "$DOTNET_INSTALL_SCRIPT" "$WORK/dotnet-install.sh" || die "Could not download Microsoft's .NET install script."
    bash "$WORK/dotnet-install.sh" --channel "$channel" --architecture "$ARCH" --install-dir "$DATA/dotnet" --no-path >"$WORK/dotnet.log" 2>&1 ||
        { tail -n 20 "$WORK/dotnet.log" >&2; die "Could not install the .NET SDK."; }
    DOTNET="$own"
}

# .NET does not start on Linux without ICU, the library for languages and sorting.
check_linux_libraries() {
    [ "$OS" = linux ] || return 0
    if "$DOTNET" --version >/dev/null 2>&1; then return 0; fi
    { "$DOTNET" --version 2>&1 || true; } 2>/dev/null | head -n 3 >&2
    die ".NET does not start. It needs the ICU library: libicu-dev on Debian and Ubuntu, libicu on Fedora, icu on Arch. Install it, then run this again."
}

# --- Building --------------------------------------------------------------------------------------------------------

build() {
    step "Building (a few minutes the first time)"
    # Everything the build writes stays in our folders. No telemetry, and no developer certificate in the user's key store.
    DOTNET_ROOT="$(dirname "$DOTNET")" XDG_DATA_HOME="$WORK/share" DOTNET_CLI_HOME="$DATA/nuget" NUGET_PACKAGES="$DATA/nuget/packages" NUGET_HTTP_CACHE_PATH="$WORK/http" \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=false \
        "$DOTNET" publish "$SRC/tools/Bolt.Ide/Bolt.Ide.csproj" --configuration Release --runtime "$RID" --self-contained true \
        --artifacts-path "$WORK/build" --output "$WORK/app" --disable-build-servers -p:BoltInstallBuild=true >"$WORK/build.log" 2>&1 </dev/null || {
            tail -n 30 "$WORK/build.log" >&2
            cp "$WORK/build.log" "$DATA/build.log"
            die "The build failed. The whole log is $DATA/build.log"
        }
    # The same program and the same engine the editor runs, before anything that is installed is touched.
    "$WORK/app/Bolt.Cli" check "$WORK/app/examples/bounce/main.bb" >"$WORK/check.log" 2>&1 ||
        { cat "$WORK/check.log" >&2; die "The new build does not work on this computer. Nothing was installed."; }
}

# --- Installing ------------------------------------------------------------------------------------------------------

make_bundle() {     # macOS: $WORK/app becomes $WORK/Bolt3D.app
    local bundle="$WORK/Bolt3D.app" png="$SRC/tools/Bolt.Ide/Assets/bolt3d.png" size
    mkdir -p "$bundle/Contents/Resources" "$WORK/bolt3d.iconset"
    mv "$WORK/app" "$bundle/Contents/MacOS"
    for size in 16 32 128 256; do
        sips -z $size $size "$png" --out "$WORK/bolt3d.iconset/icon_${size}x${size}.png" >/dev/null
    done
    for size in 16 128; do
        sips -z $((size * 2)) $((size * 2)) "$png" --out "$WORK/bolt3d.iconset/icon_${size}x${size}@2x.png" >/dev/null
    done
    iconutil --convert icns --output "$bundle/Contents/Resources/bolt3d.icns" "$WORK/bolt3d.iconset"
    # LSHandlerRank Alternate: offered under "Open With", without taking .bb files from another program.
    cat >"$bundle/Contents/Info.plist" <<END
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key><string>Bolt3D</string>
    <key>CFBundleDisplayName</key><string>Bolt3D</string>
    <key>CFBundleIdentifier</key><string>$BUNDLE_ID</string>
    <key>CFBundleExecutable</key><string>Bolt.Ide</string>
    <key>CFBundleIconFile</key><string>bolt3d</string>
    <key>CFBundlePackageType</key><string>APPL</string>
    <key>CFBundleInfoDictionaryVersion</key><string>6.0</string>
    <key>CFBundleShortVersionString</key><string>$(date +%Y.%m.%d)</string>
    <key>CFBundleVersion</key><string>$(date +%Y%m%d.%H%M)</string>
    <key>LSMinimumSystemVersion</key><string>12.0</string>
    <key>LSApplicationCategoryType</key><string>public.app-category.developer-tools</string>
    <key>NSHighResolutionCapable</key><true/>
    <key>CFBundleDocumentTypes</key>
    <array>
        <dict>
            <key>CFBundleTypeName</key><string>Blitz BASIC program</string>
            <key>CFBundleTypeRole</key><string>Editor</string>
            <key>LSHandlerRank</key><string>Alternate</string>
            <key>LSItemContentTypes</key><array><string>$BUNDLE_ID.bb</string></array>
        </dict>
    </array>
    <key>UTImportedTypeDeclarations</key>
    <array>
        <dict>
            <key>UTTypeIdentifier</key><string>$BUNDLE_ID.bb</string>
            <key>UTTypeDescription</key><string>Blitz BASIC program</string>
            <key>UTTypeConformsTo</key><array><string>public.source-code</string></array>
            <key>UTTypeTagSpecification</key>
            <dict><key>public.filename-extension</key><array><string>bb</string></array></dict>
        </dict>
    </array>
</dict>
</plist>
END
    plutil -lint -s "$bundle/Contents/Info.plist"
    NEW="$bundle"
    NEW_BIN="$bundle/Contents/MacOS"
}

# Games save in their own folder, so what an example has that we did not install is the user's.
user_files() {      # <examples folder> : the names of the user's files in it
    [ -d "$1" ] && [ -f "$DATA/examples.txt" ] || return 0
    list_files "$1" | LC_ALL=C comm -23 - "$DATA/examples.txt"
}

# Runs however the script ends. If it ends between the two moves of swap_in, the old application goes back.
clean_up() {
    if [ -e "$WORK/old" ] && [ ! -e "$APP" ]; then mv "$WORK/old" "$APP"; fi
    rm -rf "$WORK"
    # An installation that failed: what it downloaded is worth keeping for the next try, but not in silence.
    if [ ! -f "$RECORD" ] && { [ -d "$DATA/dotnet" ] || [ -d "$DATA/nuget" ] || [ -d "$DATA/source" ]; }; then
        warn "the downloads so far are in $DATA. Another try uses them; delete the folder if you do not want one."
    fi
}

swap_in() {
    step "Installing"
    list_files "$NEW_BIN/examples" >"$WORK/examples.txt"
    user_files "$APP_BIN/examples" | copy_missing "$APP_BIN/examples" "$NEW_BIN/examples"
    if [ -d "$SAVES" ]; then list_files "$SAVES" | copy_missing "$SAVES" "$NEW_BIN/examples"; fi

    mkdir -p "$(dirname "$APP")"
    rm -rf "$WORK/old"
    if [ -e "$APP" ]; then mv "$APP" "$WORK/old"; fi
    if ! mv "$NEW" "$APP"; then
        rm -rf "$APP"
        if [ -e "$WORK/old" ]; then mv "$WORK/old" "$APP"; fi
        die "Could not write $APP. What was installed before is still there."
    fi
    mv "$WORK/examples.txt" "$DATA/examples.txt"
    rm -rf "$SAVES" "$WORK/old"
}

install_command() {
    if [ -e "$LINK" ] || [ -L "$LINK" ]; then
        if [ ! -L "$LINK" ] || [ "$(readlink "$LINK")" != "$APP_BIN/Bolt.Cli" ]; then
            warn "$LINK is something else, so it was left alone. The command is $APP_BIN/Bolt.Cli"
            LINK=""
            return 0
        fi
    fi
    mkdir -p "$(dirname "$LINK")"
    ln -sfn "$APP_BIN/Bolt.Cli" "$LINK"
    add_to_path
}

add_to_path() {
    local folder shell
    folder="$(dirname "$LINK")"
    PROFILE="$(recorded profile)"
    PROFILE_IS_OURS="$(recorded profile-is-ours)"
    if [ -n "$PROFILE" ] && grep -qsF "$PROFILE_MARK" "$PROFILE"; then return 0; fi
    PROFILE=""
    case ":$PATH:" in *":$folder:"*) return 0 ;; esac
    NEW_TERMINAL=1
    shell="$(basename "${SHELL:-sh}")"
    if [ "$CHANGE_PATH" = 1 ]; then
        case "$shell" in
            zsh)  PROFILE="$ROOT/.zshrc"; if [ -z "$PREFIX" ] && [ -n "${ZDOTDIR:-}" ]; then PROFILE="$ZDOTDIR/.zshrc"; fi ;;
            bash) if [ "$OS" = mac ]; then PROFILE="$ROOT/.bash_profile"; else PROFILE="$ROOT/.bashrc"; fi ;;
        esac
    fi
    if [ -z "$PROFILE" ]; then
        warn "To type just \"bolt\", add $folder to your PATH."
        NEW_TERMINAL=0
        return 0
    fi
    if [ ! -e "$PROFILE" ]; then PROFILE_IS_OURS=yes; fi
    # One line, so that removing it is simple. The quotes keep $PATH for the shell that reads the file.
    # A file that does not end its last line gets a line end first.
    if [ -s "$PROFILE" ] && [ -n "$(tail -c 1 "$PROFILE")" ]; then printf '\n' >>"$PROFILE"; fi
    # shellcheck disable=SC2016
    printf 'export PATH="%s:$PATH"  %s\n' "$folder" "$PROFILE_MARK" >>"$PROFILE"
}

install_desktop() {
    if [ "$OS" = mac ]; then
        register_bundle -f
        return 0
    fi
    mkdir -p "$SHARE/applications" "$SHARE/icons/hicolor/256x256/apps" "$SHARE/mime/packages"
    cp "$SRC/tools/Bolt.Ide/Assets/bolt3d.png" "$SHARE/icons/hicolor/256x256/apps/bolt3d.png"
    cat >"$SHARE/applications/bolt3d.desktop" <<END
[Desktop Entry]
Type=Application
Name=Bolt3D
GenericName=Blitz BASIC editor
Comment=Write and run Blitz BASIC programs
Exec="$APP_BIN/Bolt.Ide" %F
Icon=bolt3d
Terminal=false
Categories=Development;IDE;
MimeType=text/x-blitzbasic;
StartupWMClass=Bolt.Ide
END
    cat >"$SHARE/mime/packages/bolt3d.xml" <<'END'
<?xml version="1.0" encoding="UTF-8"?>
<mime-info xmlns="http://www.freedesktop.org/standards/shared-mime-info">
  <mime-type type="text/x-blitzbasic">
    <comment>Blitz BASIC program</comment>
    <sub-class-of type="text/plain"/>
    <glob pattern="*.bb"/>
  </mime-type>
</mime-info>
END
    refresh_desktop
}

refresh_desktop() {
    if has update-mime-database && [ -d "$SHARE/mime/packages" ]; then update-mime-database "$SHARE/mime" >/dev/null 2>&1 || true; fi
    if has update-desktop-database; then update-desktop-database "$SHARE/applications" >/dev/null 2>&1 || true; fi
}

# Tells macOS about the application at once ("Open With", Spotlight), instead of when it next looks.
register_bundle() {     # -f or -u
    local tool=/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister
    if [ -x "$tool" ]; then "$tool" "$1" "$APP" >/dev/null 2>&1 || true; fi
}

# --- Blitz3D's samples -----------------------------------------------------------------------------------------------

about_samples() {
    say "Blitz3D's own samples, tutorials, games and media can be added. They are not part of Bolt3D."
    say "  From:    $BLITZ3D_REPOSITORY (Blitz Research's release of Blitz3D)"
    say "  Licence: zlib/libpng, (c) 2013 Blitz Research Ltd. Some samples have a readme with their author's own terms."
    say "  Size:    about 15 MB to download, 56 MB on disk, in $SAMPLES_DIR"
}

install_samples() {
    if [ -e "$SAMPLES_DIR" ]; then
        warn "$SAMPLES_DIR is there already and was left as it is."
        return 0
    fi
    step "Getting Blitz3D's samples"
    if ! download "$BLITZ3D_REPOSITORY/archive/$BLITZ3D_COMMIT.tar.gz" "$WORK/blitz3d.tar.gz"; then
        warn "The download failed. Bolt3D is installed; run this again with --samples to try once more."
        return 0
    fi
    mkdir "$WORK/blitz3d" "$WORK/samples"
    tar -xzf "$WORK/blitz3d.tar.gz" -C "$WORK/blitz3d" --strip-components=1
    local part
    for part in samples tutorials Games Media; do mv "$WORK/blitz3d/_release/$part" "$WORK/samples/$part"; done
    mv "$WORK/blitz3d/LICENSE.TXT" "$WORK/samples/LICENSE.TXT"
    find "$WORK/samples" -type f -iname '*.exe' -exec rm -f {} +     # two Windows programs; nothing here needs them
    printf 'Blitz3D samples, tutorials, games and media, unchanged but for two .exe files left out.\n%s\ncommit %s\n' \
        "$BLITZ3D_REPOSITORY" "$BLITZ3D_COMMIT" >"$WORK/samples/SOURCE.txt"
    checksums "$WORK/samples" >"$DATA/samples.txt"
    mkdir -p "$(dirname "$SAMPLES_DIR")"
    mv "$WORK/samples" "$SAMPLES_DIR"
    SAMPLES_INSTALLED="$SAMPLES_DIR"
}

# --- The two things this script does ---------------------------------------------------------------------------------

write_record() {
    {
        say "version=$VERSION"
        say "date=$(date +%Y-%m-%d)"
        say "app=$APP"
        say "link=$LINK"
        say "profile=$PROFILE"
        say "profile-is-ours=$PROFILE_IS_OURS"
        say "samples=$SAMPLES_INSTALLED"
    } >"$WORK/install.txt"
    mv "$WORK/install.txt" "$RECORD"
}

do_install() {
    local updating=0
    if [ -f "$RECORD" ]; then updating=1; fi
    if [ -e "$APP" ] && [ $updating = 0 ]; then die "$APP is there already and this script did not install it. Move it away first."; fi
    SAMPLES_INSTALLED="$(recorded samples)"
    if [ -n "$SAMPLES_INSTALLED" ] && [ ! -d "$SAMPLES_INSTALLED" ]; then SAMPLES_INSTALLED=""; fi

    if [ $updating = 1 ]; then say "Bolt3D is installed (version: $(recorded version)). This updates it."; else say "This installs Bolt3D for you alone:"; fi
    say "  application  $APP"
    say "  command      $LINK"
    say "  records      $DATA"
    yes_no "Go on? [Y/n]" y || { say "Nothing was changed."; return 0; }

    if [ -z "$SOURCE" ] && [ -z "$METHOD" ]; then
        METHOD=zip
        if has_git; then
            METHOD=git
            yes_no "Get the source with git? (No: as an archive) [Y/n]" y || METHOD=zip
        fi
    fi
    if [ -z "$SAMPLES" ]; then
        SAMPLES=no
        if [ -z "$SAMPLES_INSTALLED" ]; then
            say ""
            about_samples
            if yes_no "Get them? [y/N]" n; then SAMPLES=yes; fi
        fi
    elif [ "$SAMPLES" = yes ] && [ -z "$SAMPLES_INSTALLED" ]; then
        about_samples
    fi

    stop_if_running
    mkdir -p "$DATA"
    clean_up        # what a run that was killed may have left
    mkdir "$WORK"
    trap clean_up EXIT
    trap 'exit 130' INT TERM HUP

    get_source
    get_dotnet
    check_linux_libraries
    build
    NEW="$WORK/app"
    NEW_BIN="$WORK/app"
    if [ "$OS" = mac ]; then make_bundle; fi
    stop_if_running
    swap_in
    PROFILE=""
    PROFILE_IS_OURS=""
    NEW_TERMINAL=0
    install_command
    install_desktop
    if [ -f "$SRC/install.sh" ]; then cp "$SRC/install.sh" "$DATA/install.sh"; fi
    write_record    # before the samples, so that a download that breaks off leaves a complete installation
    if [ "$SAMPLES" = yes ] && [ -z "$SAMPLES_INSTALLED" ]; then
        install_samples
        write_record
    fi

    if [ "$KEEP_TOOLS" = 0 ]; then rm -rf "$DATA/dotnet" "$DATA/nuget" "$DATA/source"; fi

    step "Done"
    if [ "$OS" = mac ]; then say "Open Bolt3D from $(dirname "$APP") or Spotlight."; else say "Open Bolt3D from your applications menu."; fi
    if [ -n "$LINK" ]; then
        if [ "$NEW_TERMINAL" = 1 ]; then say "Command line: open a new terminal and type  bolt"; else say "Command line: bolt ($LINK)"; fi
    fi
    if [ -n "$SAMPLES_INSTALLED" ]; then say "Blitz3D's samples: $SAMPLES_INSTALLED"; fi
    say "Update:    run this script again"
    say "Uninstall: bash \"$DATA/install.sh\"$(if [ -n "$PREFIX" ]; then printf ' --prefix "%s"' "$PREFIX"; fi) --uninstall"
    if [ "$KEEP_TOOLS" = 1 ]; then say "The build tools take $(du -sh "$DATA" | cut -f 1 | tr -d ' ') in $DATA"; fi
}

# Only what is on record, and only where it still is what we put there.
do_uninstall() {
    [ -f "$RECORD" ] || die "There is no Bolt3D installed by this script in $ROOT."
    stop_if_running
    local samples link profile
    samples="$(recorded samples)"
    link="$(recorded link)"
    profile="$(recorded profile)"
    say "This removes:"
    say "  $(recorded app)"
    say "  $DATA"
    if [ -n "$link" ]; then say "  $link"; fi
    if [ -n "$samples" ]; then say "  $samples (files you changed or added stay)"; fi
    say "Your settings, projects and saved games stay."
    yes_no "Go on? [Y/n]" y || { say "Nothing was changed."; return 0; }

    if [ -n "$(user_files "$APP_BIN/examples")" ]; then
        mkdir -p "$SAVES"
        user_files "$APP_BIN/examples" | copy_missing "$APP_BIN/examples" "$SAVES"
    fi

    if [ -n "$link" ] && [ -L "$link" ] && [ "$(readlink "$link")" = "$APP_BIN/Bolt.Cli" ]; then rm -f "$link"; fi
    if [ -n "$profile" ] && [ -f "$profile" ]; then
        # Written back through the same file: it may be a link into a dotfiles folder.
        local rest
        rest="$(mktemp)"
        grep -vF "$PROFILE_MARK" "$profile" >"$rest" || true
        cat "$rest" >"$profile"
        rm -f "$rest"
        if [ "$(recorded profile-is-ours)" = yes ] && [ ! -s "$profile" ]; then rm -f "$profile"; fi
    fi
    if [ -n "$samples" ] && [ -d "$samples" ] && [ -f "$DATA/samples.txt" ]; then remove_samples "$samples"; fi

    if [ "$OS" = mac ]; then
        register_bundle -u
    else
        rm -f "$SHARE/applications/bolt3d.desktop" "$SHARE/icons/hicolor/256x256/apps/bolt3d.png" "$SHARE/mime/packages/bolt3d.xml"
        refresh_desktop
    fi
    rm -rf "$APP"
    rm -rf "$DATA/dotnet" "$DATA/nuget" "$DATA/source" "$WORK"
    rm -f "$DATA/examples.txt" "$DATA/samples.txt" "$DATA/build.log" "$DATA/install.sh" "$RECORD"
    rmdir "$DATA" 2>/dev/null || true

    say ""
    say "Bolt3D is removed."
    if [ -d "$SAVES" ]; then say "Saved games of the examples are in $SAVES; installing again puts them back."; fi
}

remove_samples() {      # <folder>
    local file
    checksums "$1" | LC_ALL=C comm -12 - "$DATA/samples.txt" | while read -r _ _ file; do
        rm -f "$1/$file"
    done
    find "$1" -name .DS_Store -type f -exec rm -f {} +
    find "$1" -depth -type d -exec rmdir {} \; 2>/dev/null || true
    if [ -d "$1" ]; then say "Files of yours stay in $1"; fi
}

main() {
    METHOD="" BRANCH=main SOURCE="" SAMPLES="" OWN_DOTNET=0 KEEP_TOOLS=0 CHANGE_PATH=1 PREFIX="" ASSUME_YES=0 UNINSTALL=0
    while [ $# -gt 0 ]; do
        case "$1" in
            --git) METHOD=git ;;
            --zip) METHOD=zip ;;
            --branch|--source|--prefix)
                [ $# -ge 2 ] && [ -n "$2" ] || die "$1 needs a value."
                case "$1" in --branch) BRANCH="$2" ;; --source) SOURCE="$2" ;; --prefix) PREFIX="$2" ;; esac
                shift ;;
            --samples) SAMPLES=yes ;;
            --no-samples) SAMPLES=no ;;
            --own-dotnet) OWN_DOTNET=1 ;;
            --keep-tools) KEEP_TOOLS=1 ;;
            --no-path) CHANGE_PATH=0 ;;
            --yes|-y) ASSUME_YES=1 ;;
            --uninstall) UNINSTALL=1 ;;
            --help|-h) usage; return 0 ;;
            *) usage >&2; die "Unknown option: $1" ;;
        esac
        shift
    done
    [ "$(id -u)" != 0 ] || [ -n "$PREFIX" ] || die "Run this as yourself, not with sudo: it installs for one user."
    if [ -n "$PREFIX" ]; then
        mkdir -p "$PREFIX"
        PREFIX="$(cd "$PREFIX" && pwd)"
    fi
    find_system
    set_places
    if [ "$UNINSTALL" = 1 ]; then do_uninstall; else do_install; fi
}

main "$@"
