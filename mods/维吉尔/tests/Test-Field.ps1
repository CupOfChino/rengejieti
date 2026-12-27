#Requires -Version 7.2
param([string]$Trace)
# 加载游戏中同一份位置、分层和生命周期代码，只用替身提供相机及图形 API。
$ErrorActionPreference='Stop'
$mod=Split-Path $PSScriptRoot
$code=Get-Content -LiteralPath "$mod/src/Field.cs" -Raw -Encoding utf8
foreach($src in 'FieldMotion','DustPitScene'){
 $p=Get-Content -LiteralPath "$mod/src/$src.cs" -Raw -Encoding utf8
 $code+=[Environment]::NewLine+$p.Substring($p.IndexOf('namespace Vergil945'))
}
$code+=[Environment]::NewLine+(Get-Content -LiteralPath "$PSScriptRoot/FieldCases.cs" -Raw -Encoding utf8)
Add-Type -TypeDefinition $code -CompilerOptions '/warn:0'
if($Trace){$Trace=[IO.Path]::GetFullPath($Trace)}
[Vergil945.FieldCases]::Run("$mod/resource",$Trace)
