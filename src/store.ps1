
        $ErrorActionPreference = 'Stop'
        [Console]::OutputEncoding = [Text.Encoding]::UTF8
        Import-Module "$PSHOME\Modules\Appx\Appx.psd1"
        $provisioned = @{}
        $root = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Appx\AppxAllUserStore'
        foreach ($branch in 'Applications','InboxApplications') {
            try {
                foreach ($key in (Get-Item "$root\$branch").GetSubKeyNames()) {
                    $provisioned[$key.Split('_')[0]] = $true
                }
            } catch { }
        }
        $packages = @(Get-AppxPackage -PackageTypeFilter Main | Where-Object {
            !$provisioned.ContainsKey($_.Name) -and
            $_.SignatureKind -eq 'Store' -and $_.Status -eq 'Ok' -and
            $_.NonRemovable -eq $false -and !$_.IsFramework -and !$_.IsResourcePackage -and
            !$_.IsDevelopmentMode -and $_.InstallLocation -and $_.Name -notmatch
            '^(MicrosoftWindows\.|Microsoft\.(Windows|StorePurchaseApp|DesktopAppInstaller|SecHealthUI|VCLibs|UI.Xaml|NET.Native|Edge|GamingServices|Bing|GetHelp|Getstarted|People|OutlookForWindows|MicrosoftStickyNotes|MicrosoftSolitaireCollection|MSPaint|ScreenSketch|Xbox|Zune|YourPhone|549981C3F5F10|Winget\.Source)|.*(Extension|Codec|Runtime|Framework|LanguageExperiencePack))'
        })

        
if ($env:CRYSTALIS_TARGET) {
        $target = @($packages | Where-Object { $_.PackageFullName -ceq $env:CRYSTALIS_TARGET })
        if ($target.Count -ne 1) { throw 'Package changed or protected' }
        Remove-AppxPackage -Package $target[0].PackageFullName -Confirm:$false
        if (Get-AppxPackage -PackageTypeFilter Main | Where-Object { $_.PackageFullName -ceq $env:CRYSTALIS_TARGET }) {
            throw 'Package registration remains'
        }
        
} else {
        $names = @{}
        try {
            foreach ($entry in Get-StartApps) {
                if ($entry.AppID.Contains('!')) { $names[$entry.AppID.Split('!')[0]] = $entry.Name }
            }
        } catch { }
        $apps = @(foreach ($pkg in $packages) {
            if ($names.Count -gt 0 -and !$names.ContainsKey($pkg.PackageFamilyName)) { continue }
            $title = $names[$pkg.PackageFamilyName]
            $publisher = $pkg.Publisher.Split(',')[0] -replace '^CN=', ''
            $icon = ''
            try {
                $manifest = (Get-AppxPackageManifest -Package $pkg.PackageFullName).Package
                $icon = @($manifest.Applications.Application)[0].VisualElements.Square44x44Logo
                $label = $manifest.Properties.PublisherDisplayName
                if ($label -and $label -notlike 'ms-resource:*') { $publisher = $label }
                $label = $manifest.Properties.DisplayName
                if (!$title -and $label -and $label -notlike 'ms-resource:*') { $title = $label }
            } catch { }
            if (!$title) { $title = $pkg.Name }
            [pscustomobject]@{Name=$title; PackageFullName=$pkg.PackageFullName; Publisher=$publisher
                InstallLocation=$pkg.InstallLocation; Version=$pkg.Version; Icon=$icon}
        })
        ConvertTo-Json -Compress -InputObject $apps
        
}

