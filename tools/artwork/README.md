# Theme artwork

Run `python tools/artwork/export.py` from the project root on Windows with Python 3.9+ and Windows PowerShell. The exporter uses the standard library and the system WPF renderer. It does not install packages or change the machine execution policy. Only export trusted local XAML.

1. Edit the WPF drawings under `vectors/`. Landscapes use a 1200 × 820 canvas. Keep each moving layer tagged with its existing `ui:LandscapeMotion.Layer` name. For Sakura, the first petal supplies the animated sprite.
2. Run the exporter. It combines adjacent static drawings, renders moving shapes in transparent batches and writes their placement to `crystalis_app/Assets/Themes.xaml`. The `Themes/` PNG directory is generated. Mark.xaml also produces the title bar PNG and multi-resolution Windows icon.
3. Rebuild with `build.bat`. Commit the vector sources and regenerated assets together. Building and running the app use the committed images.

C# animates the layers and draws Cave's procedural crystals, fog and particles. If you move the ledges in Cavern.xaml or the branches in Landscapes.xaml, update their anchors in Cave.cs or LandscapeMotion.cs.
