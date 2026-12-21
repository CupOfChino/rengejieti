param([Parameter(Mandatory)][string]$OutputDir)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
[void][IO.Directory]::CreateDirectory($OutputDir)
Add-Type -AssemblyName System.Drawing

# 离线运行游戏内同一套轮廓函数，按纹理像素中心重新采样。输出 BGRA 供 Bitmap 写入。
function Read-LightMethods([string]$file,[string]$from,[string]$to){
    $source=[IO.File]::ReadAllText("$root/src/$file.cs")
    $start=$source.IndexOf($from)
    $end=$source.IndexOf($to)
    if($start -lt 0 -or $end -le $start){throw "找不到轮廓函数 $file"}
    $source.Substring($start,$end-$start)
}
$code=@'
using System;
using Color32=Color;
public struct Color {
    public float r,g,b,a;
    public Color(float red,float green,float blue,float alpha=1){r=red;g=green;b=blue;a=alpha;}
    public static Color white=>new(1,1,1);
    public static Color Lerp(Color x,Color y,float t){
        t=Math.Clamp(t,0,1);
        return new(x.r+(y.r-x.r)*t,x.g+(y.g-x.g)*t,x.b+(y.b-x.b)*t,x.a+(y.a-x.a)*t);
    }
}
static class Mathf {
    public static float Clamp01(float x)=>Math.Clamp(x,0,1);
    public static float Abs(float x)=>Math.Abs(x);
    public static float Sqrt(float x)=>MathF.Sqrt(x);
    public static float Sin(float x)=>MathF.Sin(x);
    public static float Cos(float x)=>MathF.Cos(x);
    public static float Pow(float x,float n)=>MathF.Pow(x,n);
}
namespace RienPartner {
    public static class LightBake {
        __CONTOURS__
        static byte Channel(float value)=>(byte)Math.Clamp((int)Math.Round(value*255),0,255);
        public static byte[] Draw(int slot,int scale,int width,int height){
            var pixels=slot<=10?TracePixels(slot,scale):AirPixels(slot,scale);
            if(pixels.Length!=width*height)throw new ArgumentException("纹理尺寸不符");
            var data=new byte[width*height*4];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                var c=pixels[y*width+x];
                int k=((height-y-1)*width+x)*4;
                data[k]=Channel(c.b);data[k+1]=Channel(c.g);data[k+2]=Channel(c.r);data[k+3]=Channel(c.a);
            }
            return data;
        }
    }
}
'@
$methods=Read-LightMethods RienLance 'static float Spike(' 'static Sprite ArtFor('
$methods+=Read-LightMethods RienStrikeLight 'const int w=384' 'internal static Sprite Trace('
$code=$code.Replace('__CONTOURS__',$methods)
foreach($file in 'RienTiming','RienMoves'){
    $source=[IO.File]::ReadAllText("$root/src/$file.cs")
    $code+=[char]10+$source.Substring($source.IndexOf('namespace '))
}
Add-Type -TypeDefinition $code
foreach($id in 8,9,10,11,13,14){
    $path=Join-Path $OutputDir "light-$id.png"
    if(Test-Path -LiteralPath $path){throw "输出已存在 $path"}
    $scale=if($id -eq 10){6}else{2}
    $width=if($id -gt 11){112*$scale}else{384*$scale}
    $height=if($id -gt 11){256*$scale}elseif($id -eq 11){144*$scale}else{128*$scale}
    $data=[RienPartner.LightBake]::Draw($id,$scale,$width,$height)
    $image=[Drawing.Bitmap]::new($width,$height)
    try{
        $lock=$image.LockBits([Drawing.Rectangle]::new(0,0,$width,$height),'WriteOnly','Format32bppArgb')
        try{[Runtime.InteropServices.Marshal]::Copy($data,0,$lock.Scan0,$data.Length)}
        finally{$image.UnlockBits($lock)}
        $image.Save($path,[Drawing.Imaging.ImageFormat]::Png)
    }finally{$image.Dispose()}
    Write-Output "light-$id.png  ${width}x${height}"
}
