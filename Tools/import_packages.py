"""Importiert heruntergeladene Asset-Store-Pakete gezielt nach Assets/ThirdParty/<Name>/ (GUIDs bleiben erhalten).

Aufruf im Projektordner: python -I Tools/import_packages.py [--list]
Nicht übernommen werden fremde Skripte, Demoszenen und Varianten für andere Render-Pipelines.
"""
import glob, io, os, re, sys, tarfile

BASE = os.path.expandvars(r"%APPDATA%\Unity\Asset Store-5.x")
TARGET = "Assets/ThirdParty"
# Name im Projekt: (Dateiname beginnt mit, ursprünglicher Ordner, zusätzlich ausschließen)
PACKAGES = {
    "CardboardBoxes": ("Cardboard Boxes with Tape", "Assets/GVOZDY/Cardboard Boxes with Tape/", None),
    "TransportSounds": ("Car and transportation sounds", "Assets/Car and transportation sounds collection/", None),
    "BuildingKit": ("Versatile Building Kit", "Assets/Mellow Fox studios/Versatile Building Kit - 15 Medium Poly Models for Game Development/", None),
    "Trees": ("European Forests", "Assets/Realistic Tree/", r"/(HDRP|Standard|Legacy)/"),
    "StreetLights": ("Street Lights Pack 01", "Assets/Sat Productions/G-01/Street Lights Pack 01/", r"/Scenes/"),
    "IndustrialZone": ("Industrial Zone Modular Pack", "Assets/Industrial_Zone_Modular_Pack/", None),
}
ALLOWED = {".fbx", ".obj", ".mat", ".prefab", ".png", ".tga", ".jpg", ".exr", ".wav", ".mp3", ".ogg",
           ".shadergraph", ".shadersubgraph", ".shader", ".hlsl", ".terrainlayer", ".txt", ".md", ".pdf"}
LIST = "--list" in sys.argv


def read(fileobj):
    entries = {}
    with tarfile.open(fileobj=fileobj, mode="r:gz") as tar:
        for m in tar:
            parts = m.name.lstrip("./").split("/")
            if m.isfile() and len(parts) == 2:
                entries.setdefault(parts[0], {})[parts[1]] = tar.extractfile(m).read()
    return entries


def safe(rel):
    return rel and not os.path.isabs(rel) and ":" not in rel and ".." not in rel.replace("\\", "/").split("/")


def extract(name, fileobj, root, exclude, depth=0):
    count = skipped = 0
    # Unterpakete zuletzt: sie ersetzen Built-in-Materialien durch die URP-Fassung
    entries = sorted(read(fileobj).values(), key=lambda e: b".unitypackage" in e.get("pathname", b""))
    for e in entries:
        if "pathname" not in e or "asset" not in e:
            continue
        path = e["pathname"].decode("utf-8").split("\n")[0]
        ext = os.path.splitext(path)[1].lower()
        if ext == ".unitypackage":
            urp = re.search(r"urp|universal", os.path.basename(path), re.I)
            print("  " * depth + f"  Unterpaket {os.path.basename(path)}: {'übernommen' if urp else 'ausgelassen'}")
            if urp:
                a, b = extract(name, io.BytesIO(e["asset"]), root, exclude, depth + 1)
                count += a; skipped += b
            continue
        rel = path[len(root):] if path.startswith(root) else path[len("Assets/"):]
        if ext not in ALLOWED or (exclude and re.search(exclude, "/" + path)) or not safe(rel):
            skipped += 1
            if LIST: print("    aus:", path)
            continue
        count += 1
        if LIST: continue
        dst = f"{TARGET}/{name}/{rel}"
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        with open(dst, "wb") as f: f.write(e["asset"])
        if "asset.meta" in e:
            with open(dst + ".meta", "wb") as f: f.write(e["asset.meta"])
    return count, skipped


files = glob.glob(BASE + "/**/*.unitypackage", recursive=True)
for name, (prefix, root, exclude) in PACKAGES.items():
    match = [f for f in files if os.path.basename(f).startswith(prefix)]
    if not match:
        print(name, "FEHLT: im Package Manager herunterladen")
        continue
    with open(match[0], "rb") as f:
        print(name, "%d übernommen, %d ausgelassen" % extract(name, f, root, exclude))
