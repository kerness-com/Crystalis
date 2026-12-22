# Crystalis mark

[Mark.xaml](Mark.xaml) contains the vector drawing used in the title bar. Three crystal blades use flat facets with transparent gaps to preserve their outline at small sizes.

Run `./crystalis_app/Assets/ExportIcon.ps1` in PowerShell on Windows after editing the drawing. The script renders [crystalis.png](crystalis.png) and the [Windows icon](crystalis.ico) with 16, 20, 24, 32, 40, 48, 64, 96, 128 and 256 pixel frames. Rebuild to embed the new resource.
