# Lädt CC0-Modelle von Poly Haven nach Assets/Models/PolyHaven/<Name>/ (FBX, Farbe, Normalen).
# Durchsichtige Blätter: Farbe und Alpha werden zu einer PNG verbunden.
# Aufruf im Projektordner: powershell -ExecutionPolicy Bypass -File Tools/get_polyhaven.ps1 [Name ...]
param([string[]]$Names = @(
    'modular_street_seating', 'metal_trash_can', 'trashbag', 'utility_box_02', 'water_manhole_cover', 'street_lamp_01', 'covered_car',
    'planter_box_01', 'planter_box_03', 'outdoor_table_chair_set_01', 'rollershutter_window_01',
    'shrub_02', 'fern_02', 'flower_gazania'))
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class AlphaMerge {
    static byte[] Read(Bitmap b) {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var r = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, r, 0, r.Length); b.UnlockBits(d); return r;
    }
    public static void Run(string color, string alpha, string output) {
        using (var c = new Bitmap(color)) using (var a = new Bitmap(alpha)) using (var o = new Bitmap(c.Width, c.Height, PixelFormat.Format32bppArgb)) {
            byte[] x = Read(c), y = Read(a);
            for (int i = 0; i < x.Length; i += 4) x[i + 3] = y[i];
            var d = o.LockBits(new Rectangle(0, 0, o.Width, o.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(x, 0, d.Scan0, x.Length); o.UnlockBits(d); o.Save(output, ImageFormat.Png);
        }
    }
}
'@
function Save-Map($url, $file) {
    if ($url -notmatch '^https://([a-z.]+\.)?polyhaven\.(com|org)/') { throw "Fremde Adresse: $url" }
    Invoke-WebRequest $url -UserAgent 'asset-downloader/1.0' -UseBasicParsing -OutFile $file
}
foreach ($n in $Names) {
    $dir = "Assets/Models/PolyHaven/$n"
    New-Item -ItemType Directory -Force $dir | Out-Null
    $files = Invoke-RestMethod "https://api.polyhaven.com/files/$n" -UserAgent 'asset-downloader/1.0'
    Save-Map $files.fbx.'1k'.fbx.url "$dir/$n.fbx"
    $color = $null; $alpha = $null
    foreach ($map in $files.PSObject.Properties | Where-Object { $_.Name -match '^(Diffuse|nor_gl|Alpha|opacity)$|_(diff|nor_gl)$' -and $_.Name -notmatch 'rust|graffiti' }) {
        $url = $map.Value.'1k'.jpg.url
        $file = "$dir/" + ($url -split '/')[-1]
        Save-Map $url $file
        if ($map.Name -eq 'Diffuse') { $color = $file }
        if ($map.Name -match '^(Alpha|opacity)$') { $alpha = $file }
    }
    if ($alpha) {
        [AlphaMerge]::Run((Resolve-Path $color).Path, (Resolve-Path $alpha).Path, (Join-Path (Get-Location) ($color -replace '\.jpg$', '.png')))
        Remove-Item $color, $alpha
    }
    "$n geladen"
}
