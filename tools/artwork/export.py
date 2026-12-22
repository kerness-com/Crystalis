"""Export the WPF theme sources to layered PNGs. Run on Windows with Python 3."""
import json
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path

HERE = Path(__file__).resolve().parent
ASSETS = HERE.parents[1] / "crystalis_app" / "Assets"
WPF = "http://schemas.microsoft.com/winfx/2006/xaml/presentation"
XAML = "http://schemas.microsoft.com/winfx/2006/xaml"
UI = "clr-namespace:Crystalis.UI"
ET.register_namespace("", WPF)


def layers():
    yield "cave", "Stone", ET.parse(HERE / "vectors/Cavern.xaml").getroot()[0]
    for scene in ET.parse(HERE / "vectors/Landscapes.xaml").getroot():
        name = scene.attrib[f"{{{XAML}}}Key"].removeprefix("Scene.")
        # Only merge adjacent static drawings. A moving layer can be behind another ridge.
        group = ET.Element(f"{{{WPF}}}DrawingGroup")
        for drawing in scene[0][0]:
            kind = drawing.attrib.pop(f"{{{UI}}}LandscapeMotion.Layer", None)
            if not kind:
                group.append(drawing)
                continue
            if len(group):
                yield name, "Static", group
                group = ET.Element(group.tag)
            yield name, kind, drawing
            if kind == "Petals":
                yield name, "Petal", drawing
        if len(group):
            yield name, "Static", group


def export(folder):
    jobs = []
    for index, (theme, kind, drawing) in enumerate(layers()):
        drawing.attrib.pop(f"{{{XAML}}}Key", None)
        stem = f"{theme}-{kind.lower()}-{index}"
        ET.ElementTree(drawing).write(folder / f"{stem}.xaml", encoding="utf-8")
        batches = {"Stars": 6, "Forest": 5, "Drops": 6}.get(kind, 1)
        jobs.append(dict(theme=theme, kind=kind, stem=stem, batches=batches))
    (folder / "jobs.json").write_text(json.dumps(jobs), encoding="utf-8")
    subprocess.run(["powershell.exe", "-NoProfile", "-STA", "-ExecutionPolicy", "RemoteSigned", "-File",
                    HERE / "Render.ps1", folder], check=True)

    # Only the image rectangles and animation names are needed by the application.
    root = ET.Element("ResourceDictionary", xmlns=WPF, attrib={"xmlns:x": XAML, "xmlns:ui": UI})
    groups = {}
    for row in json.loads((folder / "layers.json").read_text(encoding="utf-8-sig")):
        theme, kind = row["theme"], row["kind"]
        attrs = {"Rect": row["rect"], "ImageSource": "/Crystalis;component/Assets/Themes/" + row["png"]}
        if kind in ("Petal", "Stone"):
            attrs["x:Key"] = "Cave.Gallery" if kind == "Stone" else "Sakura.Petal"
            ET.SubElement(root, "ImageDrawing", attrs)
            continue
        if theme not in groups:
            image = ET.SubElement(root, "DrawingImage", {"x:Key": "Scene." + theme})
            prop = ET.SubElement(image, "DrawingImage.Drawing")
            groups[theme] = ET.SubElement(prop, "DrawingGroup", ClipGeometry="M0 0H1200V820H0Z")
        if kind != "Static":
            attrs["ui:LandscapeMotion.Layer"] = kind
        ET.SubElement(groups[theme], "ImageDrawing", attrs)
    ET.indent(root, space="    ")
    output = ASSETS / "Themes"
    output.mkdir(exist_ok=True)
    for png in folder.glob("*.png"):
        shutil.copyfile(png, output / png.name)
    for png in output.glob("*-*-[0-9]*-[0-9]*.png"):
        if not (folder / png.name).exists():
            png.unlink()
    (ASSETS / "Themes.xaml").write_bytes(ET.tostring(root, encoding="utf-8") + b"\n")
    print(f"Exported {len(list(output.glob('*.png')))} theme layers")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as temp:
        export(Path(temp))
    subprocess.run(["powershell.exe", "-NoProfile", "-STA", "-ExecutionPolicy", "RemoteSigned", "-File", HERE / "ExportIcon.ps1"], check=True)
