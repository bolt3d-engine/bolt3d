<#
.SYNOPSIS
Installs Bolt3D for the current Windows user, or updates it.

.DESCRIPTION
Gets the .NET SDK (into a folder of its own) and the source, builds, and installs the editor with a Start menu shortcut
and the command line tool "bolt". No administrator rights. docs/install.md says what goes where.

For Windows PowerShell 5.1 and later. Keep this file plain ASCII: 5.1 reads a file without a byte order mark in the
computer's old code page.

.PARAMETER Git
Get the source with git (the default when git is there).
.PARAMETER Zip
Get the source as a zip from GitHub, without git.
.PARAMETER Branch
The branch to install.
.PARAMETER Source
Build this copy of the source instead of downloading one.
.PARAMETER Samples
Also get Blitz3D's own samples, tutorials, games and media.
.PARAMETER NoSamples
Do not get them, and do not ask.
.PARAMETER OwnDotnet
Download .NET even when this computer has a suitable SDK.
.PARAMETER KeepTools
Keep the downloaded .NET SDK, packages and source (about 1.5 GB), so that updates are quicker.
.PARAMETER NoPath
Do not add the folder of the "bolt" command to PATH.
.PARAMETER Prefix
Install below this folder, and write nothing to the registry.
.PARAMETER Yes
Ask nothing; take the default answers.
.PARAMETER Uninstall
Remove Bolt3D; your settings, projects and saved games stay.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File install.ps1
.EXAMPLE
powershell -ExecutionPolicy Bypass -File install.ps1 -Uninstall
#>
param(
    [switch]$Git,
    [switch]$Zip,
    [string]$Branch = 'main',
    [string]$Source = '',
    [switch]$Samples,
    [switch]$NoSamples,
    [switch]$OwnDotnet,
    [switch]$KeepTools,
    [switch]$NoPath,
    [string]$Prefix = '',
    [switch]$Yes,
    [switch]$Uninstall
)

# Everything is in one block: run as "irm ... | iex", a script shares the user's session, and a block of its own leaves no
# functions or settings behind.
& {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'    # the progress bar makes 5.1's downloads many times slower

    $Repository = 'https://github.com/bolt3d-engine/bolt3d'
    $DotnetInstallScript = 'https://dot.net/v1/dotnet-install.ps1'
    # Blitz Research's own release of Blitz3D, at the commit Bolt is tested with (tests/Bolt.Blitz.Tests/Corpus.cs).
    $Blitz3DRepository = 'https://github.com/blitz-research/blitz3d'
    $Blitz3DCommit = '6beb288cb5962393684a59a4a44ac11524894939'
    $ProgId = 'Bolt3D.bb'
    $ClassesKey = 'HKCU:\Software\Classes'
    $UninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Bolt3D'

    function Write-Step([string]$Text) { Write-Host ''; Write-Host "==> $Text" }

    # --- Questions ---

    function Confirm-Choice([string]$Question, [bool]$Default) {
        if ($Yes -or -not [Environment]::UserInteractive) { return $Default }
        $hint = if ($Default) { '[Y/n]' } else { '[y/N]' }
        $reply = Read-Host "$Question $hint"
        if ([string]::IsNullOrWhiteSpace($reply)) { return $Default }
        return $reply.Trim() -match '^[yY]'
    }

    # --- Small tools ---

    function Get-Download([string]$Url, [string]$File) {
        Invoke-WebRequest -Uri $Url -OutFile $File -UseBasicParsing
    }

    # Runs a program with its output in a log, and gives its exit code. 5.1 turns what a program writes to its error
    # stream into an error of the script, unless errors may pass.
    function Invoke-Logged([string]$Log, [string]$Program, [string[]]$Arguments) {
        $ErrorActionPreference = 'Continue'
        & $Program @Arguments *> $Log
        return $LASTEXITCODE
    }

    function Get-RelativeFiles([string]$Folder) {
        if (-not (Test-Path -LiteralPath $Folder)) { return @() }
        $start = (Get-Item -LiteralPath $Folder).FullName.TrimEnd('\', '/').Length + 1
        return @(Get-ChildItem -LiteralPath $Folder -Recurse -File -Force | ForEach-Object { $_.FullName.Substring($start) } | Sort-Object)
    }

    function Get-Checksums([string]$Folder) {
        return @(Get-RelativeFiles $Folder | ForEach-Object {
            (Get-FileHash -LiteralPath (Join-Path $Folder $_) -Algorithm SHA256).Hash + ' ' + $_
        })
    }

    # Copies the files named to another folder, leaving alone what is there already.
    function Copy-Missing([string]$From, [string]$To, [string[]]$Files) {
        foreach ($file in $Files) {
            $target = Join-Path $To $file
            if (Test-Path -LiteralPath $target) { continue }
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
            Copy-Item -LiteralPath (Join-Path $From $file) -Destination $target
        }
    }

    function Remove-Tree([string]$Path) {
        if (Test-Path -LiteralPath $Path) { Remove-Item -LiteralPath $Path -Recurse -Force }
    }

    # What the last installation recorded; empty when there is none.
    function Get-Recorded([string]$Key) {
        if (-not (Test-Path -LiteralPath $RecordFile)) { return '' }
        foreach ($line in Get-Content -LiteralPath $RecordFile -Encoding UTF8) {
            if ($line.StartsWith("$Key=")) { return $line.Substring($Key.Length + 1) }
        }
        return ''
    }

    # Windows does not replace the files of a running program.
    function Assert-NotRunning {
        $running = @(Get-Process | Where-Object { $_.Path -and $_.Path.StartsWith($AppFolder, [StringComparison]::OrdinalIgnoreCase) })
        if ($running.Count -gt 0) { throw 'Bolt3D, or a program it started, is running. Close it, then run this again.' }
    }

    # --- The SDK and the source ---

    function Get-Source {
        if ($Source) {
            $folder = (Resolve-Path -LiteralPath $Source).ProviderPath
            $script:Version = 'local copy'
        }
        else {
            $folder = Join-Path $HomeFolder 'source'
            if ($UseGit) {
                Write-Step "Getting the source with git ($Branch)"
                if (-not (Test-Path -LiteralPath (Join-Path $folder '.git'))) {
                    Remove-Tree $folder
                    if ((Invoke-Logged $LogFile 'git' @('init', '--quiet', $folder)) -ne 0) { throw 'git init failed.' }
                }
                # Only our own copy is touched; one commit deep, because the history is not needed to build.
                $env:GIT_TERMINAL_PROMPT = '0'
                if ((Invoke-Logged $LogFile 'git' @('-C', $folder, 'fetch', '--quiet', '--depth', '1', "$Repository.git", "refs/heads/$Branch")) -ne 0) {
                    Get-Content -LiteralPath $LogFile | Out-Host
                    throw "Could not get the branch $Branch of $Repository."
                }
                if ((Invoke-Logged $LogFile 'git' @('-C', $folder, '-c', 'core.longpaths=true', 'checkout', '--quiet', '--force', '--detach', 'FETCH_HEAD')) -ne 0) {
                    Get-Content -LiteralPath $LogFile | Out-Host
                    throw 'git could not write the source.'
                }
                Invoke-Logged $LogFile 'git' @('-C', $folder, 'clean', '-qfdx') | Out-Null
                $script:Version = (& git -C $folder rev-parse --short=12 HEAD)
            }
            else {
                Write-Step "Getting the source as a zip ($Branch)"
                $archive = Join-Path $WorkFolder 'source.zip'
                try { Get-Download "$Repository/archive/refs/heads/$Branch.zip" $archive }
                catch { throw "Could not download the branch $Branch of ${Repository}: $($_.Exception.Message)" }
                Remove-Tree $folder
                Expand-Download $archive $folder
                $script:Version = "$Branch, zip of $(Get-Date -Format 'yyyy-MM-dd')"
            }
        }
        if (-not (Test-Path -LiteralPath (Join-Path $folder 'tools/Bolt.Ide/Bolt.Ide.csproj'))) { throw "$folder is not Bolt3D's source." }
        return $folder
    }

    # GitHub's zips hold one folder, which becomes the folder named.
    function Expand-Download([string]$Archive, [string]$Folder) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $inside = Join-Path $WorkFolder 'x'
        Remove-Tree $inside
        [IO.Compression.ZipFile]::ExtractToDirectory($Archive, $inside)
        Move-Item -LiteralPath @(Get-ChildItem -LiteralPath $inside -Directory)[0].FullName -Destination $Folder
        Remove-Tree $inside
        Remove-Item -LiteralPath $Archive
    }

    # An SDK of the version the source is written for: the one this script got before, the computer's, or a new one in a
    # folder of our own. The computer's .NET is never changed.
    function Get-Dotnet([string]$SourceFolder) {
        $props = Get-Content -LiteralPath (Join-Path $SourceFolder 'Directory.Build.props') -Raw
        if ($props -notmatch '<TargetFramework>net([0-9.]+)</TargetFramework>') { throw 'Cannot tell which .NET the source needs (Directory.Build.props).' }
        $channel = $Matches[1]
        $major = $channel.Split('.')[0]
        $ownFolder = Join-Path $HomeFolder 'dotnet'
        $own = Join-Path $ownFolder 'dotnet.exe'
        $candidates = @($own)
        $installed = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($installed -and -not $OwnDotnet) { $candidates += $installed.Source }
        foreach ($candidate in $candidates) {
            if (-not (Test-Path -LiteralPath $candidate)) { continue }
            if (@(& $candidate --list-sdks) -match "^$major\.") {
                Write-Host "Using the .NET SDK at $candidate"
                return $candidate
            }
        }
        Write-Step "Downloading the .NET $channel SDK from Microsoft (about 300 MB)"
        $installer = Join-Path $WorkFolder 'dotnet-install.ps1'
        Get-Download $DotnetInstallScript $installer
        # In a process of its own, because Windows may be set to run no script files. This changes no setting.
        $code = Invoke-Logged $LogFile 'powershell.exe' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $installer,
            '-Channel', $channel, '-Architecture', $Architecture, '-InstallDir', $ownFolder, '-NoPath')
        if ($code -ne 0 -or -not (Test-Path -LiteralPath $own)) {
            Get-Content -LiteralPath $LogFile -Tail 20 | Out-Host
            throw 'Could not install the .NET SDK.'
        }
        return $own
    }

    # --- Building ---

    function Invoke-Build([string]$Dotnet, [string]$SourceFolder) {
        Write-Step 'Building (a few minutes the first time)'
        $output = Join-Path $WorkFolder 'app'
        # Everything the build writes stays in our folders. No telemetry, and no developer certificate in the user's store.
        $env:DOTNET_ROOT = Split-Path -Parent $Dotnet
        $env:DOTNET_CLI_HOME = Join-Path $HomeFolder 'nuget'
        $env:NUGET_PACKAGES = Join-Path $HomeFolder 'nuget/packages'
        $env:NUGET_HTTP_CACHE_PATH = Join-Path $WorkFolder 'http'
        $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
        $env:DOTNET_NOLOGO = '1'
        $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
        $env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
        $code = Invoke-Logged $LogFile $Dotnet @('publish', (Join-Path $SourceFolder 'tools/Bolt.Ide/Bolt.Ide.csproj'),
            '--configuration', 'Release', '--runtime', "win-$Architecture", '--self-contained', 'true',
            '--artifacts-path', (Join-Path $WorkFolder 'build'), '--output', $output, '--disable-build-servers', '-p:BoltInstallBuild=true')
        if ($code -ne 0) {
            Get-Content -LiteralPath $LogFile -Tail 30 | Out-Host
            $kept = Join-Path $HomeFolder 'build.log'
            Copy-Item -LiteralPath $LogFile -Destination $kept -Force
            throw "The build failed. The whole log is $kept"
        }
        Test-Build $output
        return $output
    }

    # The same program and the same engine the editor runs, before anything that is installed is touched.
    function Test-Build([string]$Folder) {
        if ((Invoke-Logged $LogFile (Join-Path $Folder 'Bolt.Cli.exe') @('check', (Join-Path $Folder 'examples/bounce/main.bb'))) -ne 0) {
            Get-Content -LiteralPath $LogFile | Out-Host
            throw 'The new build does not work on this computer. Nothing was installed.'
        }
    }

    # --- Installing ---

    # Games save in their own folder, so what an example has that we did not install is the user's.
    function Get-UserFiles {
        if (-not (Test-Path -LiteralPath $ExamplesList)) { return @() }
        $known = @{}
        foreach ($file in Get-Content -LiteralPath $ExamplesList -Encoding UTF8) { $known[$file] = $true }
        return @(Get-RelativeFiles (Join-Path $AppFolder 'examples') | Where-Object { -not $known.ContainsKey($_) })
    }

    # If the script ends between the two moves of Install-App, the old application goes back.
    function Clear-Work {
        $old = Join-Path $WorkFolder 'old'
        if ((Test-Path -LiteralPath $old) -and -not (Test-Path -LiteralPath $AppFolder)) { Move-Item -LiteralPath $old -Destination $AppFolder }
        Remove-Tree $WorkFolder
    }

    function Install-App([string]$Build) {
        Write-Step 'Installing'
        $examples = Join-Path $Build 'examples'
        $list = Join-Path $WorkFolder 'examples.txt'
        Get-RelativeFiles $examples | Set-Content -LiteralPath $list -Encoding UTF8
        Copy-Missing (Join-Path $AppFolder 'examples') $examples @(Get-UserFiles)
        Copy-Missing $SavesFolder $examples @(Get-RelativeFiles $SavesFolder)
        if (Test-Path -LiteralPath $AppFolder) { Move-Item -LiteralPath $AppFolder -Destination (Join-Path $WorkFolder 'old') }
        Move-Item -LiteralPath $Build -Destination $AppFolder       # Clear-Work puts the old one back if this fails
        Move-Item -LiteralPath $list -Destination $ExamplesList -Force
        Remove-Tree $SavesFolder

        # A folder of its own for PATH: the application's has hundreds of files that have no place there.
        New-Item -ItemType Directory -Force -Path $CommandFolder | Out-Null
        Set-Content -LiteralPath (Join-Path $CommandFolder 'bolt.cmd') -Encoding ASCII -Value '@"%~dp0..\app\Bolt.Cli.exe" %*'
    }

    function Install-Shortcut {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Shortcut) | Out-Null
        $link = (New-Object -ComObject WScript.Shell).CreateShortcut($Shortcut)
        $link.TargetPath = Join-Path $AppFolder 'Bolt.Ide.exe'
        $link.Description = 'Write and run Blitz BASIC programs'
        $link.Save()
    }

    # The user's PATH as it is stored, with its %NAMES%: [Environment]::GetEnvironmentVariable would expand them, and
    # writing that back would change the other entries.
    function Edit-UserPath([bool]$Add) {
        $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Environment', $true)
        try {
            $old = [string]$key.GetValue('Path', '', [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
            $parts = @($old.Split(';') | Where-Object { $_ -and $_.TrimEnd('\') -ne $CommandFolder })
            if ($Add) { $parts += $CommandFolder }
            $new = $parts -join ';'
            if ($new -eq $old) { return $false }
            $key.SetValue('Path', $new, [Microsoft.Win32.RegistryValueKind]::ExpandString)
        }
        finally { $key.Close() }
        # Setting any variable this way tells the running programs that the environment changed.
        [Environment]::SetEnvironmentVariable('Bolt3DInstaller', $null, 'User')
        return $true
    }

    # "Open with" for .bb files, without taking them from another program.
    function Register-FileType {
        New-Item -Force -Path "$ClassesKey\$ProgId\DefaultIcon" | Out-Null
        New-Item -Force -Path "$ClassesKey\$ProgId\shell\open\command" | Out-Null
        Set-Item -Path "$ClassesKey\$ProgId" -Value 'Blitz BASIC program'
        Set-Item -Path "$ClassesKey\$ProgId\DefaultIcon" -Value "$AppFolder\Bolt.Ide.exe,0"
        Set-Item -Path "$ClassesKey\$ProgId\shell\open" -Value 'Open in Bolt3D'
        Set-Item -Path "$ClassesKey\$ProgId\shell\open\command" -Value "`"$AppFolder\Bolt.Ide.exe`" `"%1`""
        if (-not (Test-Path "$ClassesKey\.bb\OpenWithProgids")) { New-Item -Force -Path "$ClassesKey\.bb\OpenWithProgids" | Out-Null }
        New-ItemProperty -Force -Path "$ClassesKey\.bb\OpenWithProgids" -Name $ProgId -Value '' -PropertyType String | Out-Null
    }

    function Unregister-FileType {
        if (Test-Path "$ClassesKey\$ProgId") { Remove-Item -Recurse -Force -Path "$ClassesKey\$ProgId" }
        if (Test-Path "$ClassesKey\.bb\OpenWithProgids") {
            Remove-ItemProperty -Path "$ClassesKey\.bb\OpenWithProgids" -Name $ProgId -ErrorAction SilentlyContinue
        }
        # The two keys go only when nothing else is in them.
        foreach ($path in "$ClassesKey\.bb\OpenWithProgids", "$ClassesKey\.bb") {
            $key = Get-Item -Path $path -ErrorAction SilentlyContinue
            if ($key -and $key.SubKeyCount -eq 0 -and $key.ValueCount -eq 0) { Remove-Item -Path $path }
        }
    }

    # The entry under Settings > Apps.
    function Register-Uninstall {
        New-Item -Force -Path $UninstallKey | Out-Null
        $values = @{
            DisplayName     = 'Bolt3D'
            DisplayVersion  = (Get-Date -Format 'yyyy.MM.dd')
            DisplayIcon     = "$AppFolder\Bolt.Ide.exe"
            InstallLocation = $HomeFolder
            URLInfoAbout    = $Repository
            UninstallString = "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$HomeFolder\install.ps1`" -Uninstall"
        }
        foreach ($name in $values.Keys) { New-ItemProperty -Force -Path $UninstallKey -Name $name -Value $values[$name] | Out-Null }
        New-ItemProperty -Force -Path $UninstallKey -Name NoModify -Value 1 -PropertyType DWord | Out-Null
        New-ItemProperty -Force -Path $UninstallKey -Name NoRepair -Value 1 -PropertyType DWord | Out-Null
    }

    # --- Blitz3D's samples ---

    function Show-AboutSamples {
        Write-Host ''
        Write-Host "Blitz3D's own samples, tutorials, games and media can be added. They are not part of Bolt3D."
        Write-Host "  From:    $Blitz3DRepository (Blitz Research's release of Blitz3D)"
        Write-Host "  Licence: zlib/libpng, (c) 2013 Blitz Research Ltd. Some samples have a readme with their author's own terms."
        Write-Host "  Size:    about 15 MB to download, 56 MB on disk, in $SamplesFolder"
    }

    # Gives the folder, or nothing when there is none to record.
    function Install-Samples {
        if (Test-Path -LiteralPath $SamplesFolder) {
            Write-Warning "$SamplesFolder is there already and was left as it is."
            return ''
        }
        Write-Step "Getting Blitz3D's samples"
        $archive = Join-Path $WorkFolder 'blitz3d.zip'
        try { Get-Download "$Blitz3DRepository/archive/$Blitz3DCommit.zip" $archive }
        catch {
            Write-Warning 'The download failed. Bolt3D is installed; run this again with -Samples to try once more.'
            return ''
        }
        $all = Join-Path $WorkFolder 'blitz3d'
        $new = Join-Path $WorkFolder 'samples'
        Expand-Download $archive $all
        New-Item -ItemType Directory -Path $new | Out-Null
        foreach ($part in 'samples', 'tutorials', 'Games', 'Media') { Move-Item -LiteralPath "$all/_release/$part" -Destination $new }
        Move-Item -LiteralPath "$all/LICENSE.TXT" -Destination $new
        Get-ChildItem -LiteralPath $new -Recurse -File -Filter '*.exe' | Remove-Item -Force     # two old programs; nothing here needs them
        Set-Content -LiteralPath "$new/SOURCE.txt" -Encoding ASCII -Value @(
            'Blitz3D samples, tutorials, games and media, unchanged but for two .exe files left out.', $Blitz3DRepository, "commit $Blitz3DCommit")
        Get-Checksums $new | Set-Content -LiteralPath $SamplesList -Encoding UTF8
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $SamplesFolder) | Out-Null
        Move-Item -LiteralPath $new -Destination $SamplesFolder
        return $SamplesFolder
    }

    function Remove-Samples([string]$Folder) {
        $known = @{}
        foreach ($line in Get-Content -LiteralPath $SamplesList -Encoding UTF8) { $known[$line] = $true }
        foreach ($line in Get-Checksums $Folder) {
            if ($known.ContainsKey($line)) { Remove-Item -LiteralPath (Join-Path $Folder $line.Substring(65)) -Force }
        }
        # Deepest first, and only folders with nothing in them.
        $folders = @(Get-ChildItem -LiteralPath $Folder -Recurse -Directory -Force | Sort-Object { $_.FullName.Length } -Descending | ForEach-Object { $_.FullName }) + $Folder
        foreach ($path in $folders) {
            if (@(Get-ChildItem -LiteralPath $path -Force).Count -eq 0) { Remove-Item -LiteralPath $path -Force }
        }
        if (Test-Path -LiteralPath $Folder) { Write-Host "Files of yours stay in $Folder" }
    }

    # --- The two things this script does ---

    function Write-Record([string]$SamplesInstalled, [string]$OnPath) {
        Set-Content -LiteralPath $RecordFile -Encoding UTF8 -Value @(
            "version=$script:Version", "date=$(Get-Date -Format 'yyyy-MM-dd')", "app=$AppFolder", "path=$OnPath", "samples=$SamplesInstalled")
    }

    function Invoke-Install {
        $updating = Test-Path -LiteralPath $RecordFile
        if ((Test-Path -LiteralPath $AppFolder) -and -not $updating) { throw "$AppFolder is there already and this script did not install it. Move it away first." }
        $samplesInstalled = Get-Recorded 'samples'
        if ($samplesInstalled -and -not (Test-Path -LiteralPath $samplesInstalled)) { $samplesInstalled = '' }

        if ($updating) { Write-Host "Bolt3D is installed (version: $(Get-Recorded 'version')). This updates it." }
        else { Write-Host 'This installs Bolt3D for you alone:' }
        Write-Host "  application  $AppFolder"
        Write-Host "  command      $(Join-Path $CommandFolder 'bolt.cmd')"
        Write-Host "  shortcut     $Shortcut"
        if (-not (Confirm-Choice 'Go on?' $true)) { Write-Host 'Nothing was changed.'; return }

        $hasGit = [bool](Get-Command git -CommandType Application -ErrorAction SilentlyContinue)
        if ($Git -and -not $hasGit) { throw 'git is not installed. Use -Zip to do without it.' }
        $UseGit = $hasGit -and -not $Zip
        if ($UseGit -and -not $Git -and -not $Source) { $UseGit = Confirm-Choice 'Get the source with git? (No: as a zip)' $true }

        $wantSamples = $false
        if (-not $samplesInstalled -and -not $NoSamples) {
            Show-AboutSamples
            $wantSamples = $Samples -or (Confirm-Choice 'Get them?' $false)
        }

        Assert-NotRunning
        New-Item -ItemType Directory -Force -Path $HomeFolder | Out-Null
        Clear-Work      # what a run that was killed may have left
        New-Item -ItemType Directory -Path $WorkFolder | Out-Null
        try {
            $sourceFolder = Get-Source
            $dotnet = Get-Dotnet $sourceFolder
            $build = Invoke-Build $dotnet $sourceFolder
            Assert-NotRunning
            Install-App $build
            Install-Shortcut
            $onPath = Get-Recorded 'path'
            $newTerminal = $false
            if (-not $Prefix) {
                if (-not $NoPath) { $newTerminal = Edit-UserPath $true; $onPath = 'yes' }
                Register-FileType
                Register-Uninstall
            }
            $ownCopy = Join-Path $sourceFolder 'install.ps1'
            if (Test-Path -LiteralPath $ownCopy) { Copy-Item -LiteralPath $ownCopy -Destination (Join-Path $HomeFolder 'install.ps1') -Force }
            Write-Record $samplesInstalled $onPath      # before the samples, so that a failed download leaves a complete installation
            if ($wantSamples) {
                $samplesInstalled = Install-Samples
                Write-Record $samplesInstalled $onPath
            }
        }
        finally {
            Clear-Work
            # An installation that failed: what it downloaded is worth keeping for the next try, but not in silence.
            if (-not (Test-Path -LiteralPath $RecordFile)) {
                Write-Warning "The downloads so far are in $HomeFolder. Another try uses them; delete the folder if you do not want one."
            }
        }
        if (-not $KeepTools) { foreach ($name in 'dotnet', 'nuget', 'source') { Remove-Tree (Join-Path $HomeFolder $name) } }

        Write-Step 'Done'
        Write-Host 'Open Bolt3D from the Start menu.'
        if ($newTerminal) { Write-Host 'Command line: open a new terminal and type  bolt' }
        else { Write-Host "Command line: $(Join-Path $CommandFolder 'bolt.cmd')" }
        if ($samplesInstalled) { Write-Host "Blitz3D's samples: $samplesInstalled" }
        Write-Host 'Update:    run this script again'
        if ($Prefix) { Write-Host "Uninstall: run it with -Prefix `"$Prefix`" -Uninstall" }
        else { Write-Host 'Uninstall: Settings > Apps > Bolt3D, or run this script with -Uninstall' }
    }

    # Only what is on record.
    function Invoke-Uninstall {
        if (-not (Test-Path -LiteralPath $RecordFile)) { throw "There is no Bolt3D installed by this script in $HomeFolder." }
        Assert-NotRunning
        $samplesInstalled = Get-Recorded 'samples'
        Write-Host 'This removes:'
        Write-Host "  $HomeFolder"
        Write-Host "  $Shortcut"
        if ($samplesInstalled) { Write-Host "  $samplesInstalled (files you changed or added stay)" }
        Write-Host 'Your settings, projects and saved games stay.'
        if (-not (Confirm-Choice 'Go on?' $true)) { Write-Host 'Nothing was changed.'; return }

        Copy-Missing (Join-Path $AppFolder 'examples') $SavesFolder @(Get-UserFiles)
        if (Test-Path -LiteralPath $Shortcut) { Remove-Item -LiteralPath $Shortcut }
        if (-not $Prefix) {
            if ((Get-Recorded 'path') -eq 'yes') { Edit-UserPath $false | Out-Null }
            Unregister-FileType
            if (Test-Path $UninstallKey) { Remove-Item -Recurse -Force -Path $UninstallKey }
        }
        if ($samplesInstalled -and (Test-Path -LiteralPath $samplesInstalled) -and (Test-Path -LiteralPath $SamplesList)) { Remove-Samples $samplesInstalled }
        foreach ($name in 'app', 'bin', 'dotnet', 'nuget', 'source', 'work', 'examples.txt', 'samples.txt', 'build.log', 'install.ps1', 'install.txt') {
            Remove-Tree (Join-Path $HomeFolder $name)
        }
        if (@(Get-ChildItem -LiteralPath $HomeFolder -Force).Count -eq 0) { Remove-Item -LiteralPath $HomeFolder -Force }

        Write-Host ''
        Write-Host 'Bolt3D is removed.'
        if (Test-Path -LiteralPath $SavesFolder) { Write-Host "Saved games of the examples are in $SavesFolder; installing again puts them back." }
    }

    # What the build needs in the environment goes back afterwards: "irm ... | iex" runs in the user's own session.
    $names = 'DOTNET_ROOT', 'DOTNET_CLI_HOME', 'NUGET_PACKAGES', 'NUGET_HTTP_CACHE_PATH', 'DOTNET_CLI_TELEMETRY_OPTOUT', 'DOTNET_NOLOGO',
        'DOTNET_GENERATE_ASPNET_CERTIFICATE', 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH', 'GIT_TERMINAL_PROMPT'
    $before = @{}
    foreach ($name in $names) { $before[$name] = [Environment]::GetEnvironmentVariable($name) }
    $protocols = [Net.ServicePointManager]::SecurityProtocol
    $failed = $false
    try {
        if ($env:OS -ne 'Windows_NT') { throw 'This script is for Windows. On macOS and Linux use install.sh.' }
        if ($Git -and $Zip) { throw 'Choose -Git or -Zip, not both.' }
        $machine = if ($env:PROCESSOR_ARCHITEW6432) { $env:PROCESSOR_ARCHITEW6432 } else { $env:PROCESSOR_ARCHITECTURE }
        $Architecture = switch ($machine) { 'AMD64' { 'x64' } 'ARM64' { 'arm64' } default { throw "There is no Bolt3D for this processor ($machine)." } }
        # Older systems offer 5.1 only protocols that the servers no longer take.
        [Net.ServicePointManager]::SecurityProtocol = $protocols -bor [Net.SecurityProtocolType]::Tls12

        if ($Prefix) {
            New-Item -ItemType Directory -Force -Path $Prefix | Out-Null
            $Prefix = (Resolve-Path -LiteralPath $Prefix).ProviderPath
            $HomeFolder = Join-Path $Prefix 'Bolt3D'
            $SamplesFolder = Join-Path $Prefix 'Blitz3D samples'
            $Shortcut = Join-Path $Prefix 'Bolt3D.lnk'
        }
        else {
            $HomeFolder = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\Bolt3D'
            $SamplesFolder = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Blitz3D samples'
            $Shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Bolt3D.lnk'
        }
        $AppFolder = Join-Path $HomeFolder 'app'
        $CommandFolder = Join-Path $HomeFolder 'bin'
        $SavesFolder = Join-Path $HomeFolder 'saved-games'      # what an uninstall keeps of the games' saves
        $WorkFolder = Join-Path $HomeFolder 'work'              # made and removed by every run
        $LogFile = Join-Path $WorkFolder 'log.txt'
        $RecordFile = Join-Path $HomeFolder 'install.txt'
        $ExamplesList = Join-Path $HomeFolder 'examples.txt'
        $SamplesList = Join-Path $HomeFolder 'samples.txt'

        if ($Uninstall) { Invoke-Uninstall } else { Invoke-Install }
    }
    catch {
        Write-Host ''
        Write-Host "Error: $($_.Exception.Message)" -ForegroundColor Red
        $failed = $true
    }
    finally {
        foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, $before[$name]) }
        [Net.ServicePointManager]::SecurityProtocol = $protocols
    }
    # "exit" would close the window of somebody who pasted the one line.
    if ($failed -and $PSCommandPath) { exit 1 }
}
