param([string]$Dir,[string]$Out,[int]$W=2400,[int]$Pad=12)
# PDF -> PNG con Windows.Data.Pdf, recorta el blanco
Add-Type -AssemblyName System.Runtime.WindowsRuntime,System.Drawing
[void][Windows.Data.Pdf.PdfDocument,Windows.Data.Pdf,ContentType=WindowsRuntime]
[void][Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime]
$as=([System.WindowsRuntimeSystemExtensions].GetMethods()|?{$_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'})[0]
$aa=([System.WindowsRuntimeSystemExtensions].GetMethods()|?{$_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction'})[0]
function Wait-Op($o,$t){ $k=$as.MakeGenericMethod($t).Invoke($null,@($o)); $k.Wait(); $k.Result }
Add-Type -ReferencedAssemblies System.Drawing @"
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class Trim { public static Rectangle Box(Bitmap b){ var d=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
 var a=new int[b.Width*b.Height]; Marshal.Copy(d.Scan0,a,0,a.Length); b.UnlockBits(d); int x0=b.Width,y0=b.Height,x1=-1,y1=-1;
 for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++){int c=a[y*b.Width+x]; if(((c>>16)&255)<245||((c>>8)&255)<245||(c&255)<245){ if(x<x0)x0=x; if(x>x1)x1=x; if(y<y0)y0=y; if(y>y1)y1=y; }}
 return x1<0?Rectangle.Empty:Rectangle.FromLTRB(x0,y0,x1+1,y1+1);} }
"@
New-Item -ItemType Directory -Force $Out|Out-Null
foreach($f in Get-ChildItem $Dir -Filter *.pdf){
 $sf=Wait-Op ([Windows.Storage.StorageFile]::GetFileFromPathAsync($f.FullName)) ([Windows.Storage.StorageFile])
 $doc=Wait-Op ([Windows.Data.Pdf.PdfDocument]::LoadFromFileAsync($sf)) ([Windows.Data.Pdf.PdfDocument])
 $pg=$doc.GetPage(0); $ms=New-Object Windows.Storage.Streams.InMemoryRandomAccessStream
 $op=New-Object Windows.Data.Pdf.PdfPageRenderOptions; $op.DestinationWidth=$W
 $aa.Invoke($null,@($pg.RenderToStreamAsync($ms,$op))).Wait()
 $st=[System.IO.WindowsRuntimeStreamExtensions]::AsStream($ms)
 $bm=New-Object Drawing.Bitmap $st; $r=[Trim]::Box($bm)
 if($r.IsEmpty){ "$($f.BaseName) VACIO"; continue }
 $n=New-Object Drawing.Bitmap ($r.Width+2*$Pad),($r.Height+2*$Pad); $g=[Drawing.Graphics]::FromImage($n); $g.Clear([Drawing.Color]::White)
 $g.DrawImage($bm,(New-Object Drawing.Rectangle $Pad,$Pad,$r.Width,$r.Height),$r,'Pixel'); $g.Dispose()
 $n.Save("$Out\$($f.BaseName).png"); $n.Dispose(); $bm.Dispose(); $pg.Dispose()
}
