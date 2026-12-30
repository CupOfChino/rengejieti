#Requires -Version 7.2
# 检查交付的程序集，源码正确并不能保证组合正式包时取到了修复件。
param([Parameter(Mandatory)][string]$Items,[string]$CecilPath)
$ErrorActionPreference='Stop'
if(!('Mono.Cecil.ModuleDefinition' -as [type])){
    if(!$CecilPath){
        $repo=(Get-Item -LiteralPath "$PSScriptRoot/../../..").FullName
        $CecilPath=@(
            "$repo/mods/巴士战斗框架/temp/热更监测/references/BepInEx/core/Mono.Cecil.dll"
            "$repo/tools-external/AssetStudioCLI/AssetStudioModCLI_net472_win32_64/Mono.Cecil.dll"
        ) | Where-Object {Test-Path -LiteralPath $_ -PathType Leaf} | Select-Object -First 1
    }
    if(!$CecilPath){throw '请用 -CecilPath 指定构建引用中的 Mono.Cecil.dll'}
    [void][Reflection.Assembly]::LoadFrom((Get-Item -LiteralPath $CecilPath).FullName)
}

function Get-LayerCalls($layer,[string]$name){
    $method=@($layer.Methods | Where-Object Name -CEQ $name)
    if($method.Count -ne 1 -or !$method[0].HasBody){throw "心光绘制入口缺失或重复 $name"}
    foreach($op in $method[0].Body.Instructions){
        if($op.OpCode.Name -in 'call','callvirt'){
            $op.Operand.DeclaringType.FullName+'::'+$op.Operand.Name
        }
    }
}
$dll=(Get-Item -LiteralPath "$Items/3801085814/Bus/XinEditor.dll.bytes").FullName
$module=[Mono.Cecil.ModuleDefinition]::ReadModule($dll)
try{
    $layer=$module.GetType('XinEditor.ShinPlayer/Layer')
    if(!$layer){throw '自定义心缺少双层心光播放器'}
    $create=@(Get-LayerCalls $layer Create)
    $upload=@(Get-LayerCalls $layer Upload)
    # RawImage 交给 Canvas 默认材质。战斗 MeshRenderer 单独使用预乘粒子材质。
    if($create -match '^UnityEngine\.UI\..+::set_material$' -or
       $create -cnotcontains 'UnityEngine.UI.RawImage::set_texture' -or
       $create -cnotcontains 'UnityEngine.Transform::SetSiblingIndex' -or
       $upload -cnotcontains 'XinEditor.ShinPlayer/Layer::UploadPreview'){
        throw '自定义心编辑预览缺少 UGUI 独立绘制路径，可能显示绿色矩形。请重新编译自定义心并同步框架校验清单。'
    }
    $preview=@(Get-LayerCalls $layer UploadPreview)
    if($preview -cnotcontains 'UnityEngine.Texture2D::SetPixels' -or
       $create -cnotcontains 'UnityEngine.Renderer::set_sharedMaterial' -or
       $upload -cnotcontains 'UnityEngine.Texture2D::LoadRawTextureData'){
        throw '心光预览与战斗的纹理上传或材质设置不完整，请核对 ShinPlayer.Layer'
    }
    Write-Output '心光检查通过，已区分编辑窗双层预览与战斗绘制。'
}finally{$module.Dispose()}
