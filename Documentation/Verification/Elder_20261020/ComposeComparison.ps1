Add-Type -AssemblyName System.Drawing
$dir=Join-Path $PSScriptRoot '.'
$canvas=New-Object System.Drawing.Bitmap 2328,1150
$g=[System.Drawing.Graphics]::FromImage($canvas)
$g.Clear([System.Drawing.Color]::FromArgb(248,249,252))
$g.TextRenderingHint=[System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
$ink=[System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(28,36,53))
$muted=[System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(86,101,119))
$font=[System.Drawing.Font]::new('Microsoft YaHei',30,[System.Drawing.FontStyle]::Bold)
$small=[System.Drawing.Font]::new('Microsoft YaHei',19)
$g.DrawString('Level04 · 原图与 Unity 实际布局对照',$font,$ink,36,24)
$g.DrawString('固定地形按统一比例描摹；图纸换行展开后首尾相接。',$small,$muted,38,80)
$g.DrawString('已确认：第 3 处通道净高 1.92m；第 4 处顶盖下沿抬高 0.56m、入口净高 1.92m；顶部与左右边界不变。',$small,$muted,38,110)
$g.DrawString('用户原图',$font,$ink,36,135)
$g.DrawString('Unity 实际网格（按图纸重新分行展示）',$font,$ink,1188,135)
$source=[System.Drawing.Image]::FromFile((Resolve-Path 'Documentation\Reference\Level04_Layout_20261020.png'))
$upper=[System.Drawing.Image]::FromFile((Join-Path $dir '02_Unity_Upper_Diagnostic.png'))
$lower=[System.Drawing.Image]::FromFile((Join-Path $dir '03_Unity_Lower_Diagnostic.png'))
$whole=[System.Drawing.Image]::FromFile((Join-Path $dir '04_Unity_Continuous_Diagnostic.png'))
$g.DrawImage($source,[System.Drawing.Rectangle]::new(36,195,1104,511))
$g.FillRectangle([System.Drawing.Brushes]::WhiteSmoke,1188,195,1104,511)
$g.DrawImage($upper,[System.Drawing.Rectangle]::new(1188,235,1104,180))
$g.DrawImage($lower,[System.Drawing.Rectangle]::new(1188,425,1104,240))
$g.DrawString('橙色为隐藏通道诊断标色；黄色点和截图中的蓝色选框不属于地形。',$small,$muted,1188,709)
$g.DrawString('游戏中的连续横向路线 · 无新增下坡或连接平台',$font,$ink,36,773)
$g.DrawImage($whole,[System.Drawing.Rectangle]::new(36,836,2256,308))
$canvas.Save((Join-Path $dir 'Level04_Layout_Comparison.png'),[System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose();$canvas.Dispose();$source.Dispose();$upper.Dispose();$lower.Dispose();$whole.Dispose();$font.Dispose();$small.Dispose();$ink.Dispose();$muted.Dispose()

