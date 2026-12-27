#Requires -Version 7.2
$ErrorActionPreference='Stop'
$mod=(Get-Item -LiteralPath "$PSScriptRoot/..").FullName
$source=[IO.File]::ReadAllText("$mod/src/CoinClash.cs")
$tests=[IO.File]::ReadAllText("$PSScriptRoot/CoinClashCases.cs")
$program=$source.Replace("using System.Collections.Generic;","using System.Collections.Generic;`nusing System.Linq;`nusing BusCombat;")+"`n"+$tests.Substring($tests.IndexOf('public static class CoinClashCases'))
Add-Type -TypeDefinition $program
[CoinClashCases]::Main()
