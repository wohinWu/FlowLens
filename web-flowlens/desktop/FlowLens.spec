from __future__ import annotations

import sys
from pathlib import Path

project_dir = Path(SPECPATH).resolve().parent
if sys.platform == "win32":
    hidden_imports = [
        "webview.platforms.winforms",
        "webview.platforms.edgechromium",
        "webview.platforms.mshtml",
    ]
elif sys.platform == "darwin":
    hidden_imports = ["webview.platforms.cocoa"]
else:
    hidden_imports = ["webview.platforms.gtk", "webview.platforms.qt"]

# Conda-based Python installations can encounter an unrelated OpenSSL DLL with
# the same name elsewhere on PATH. Explicitly bundle the matching runtime DLLs.
binaries = []
if sys.platform == "win32":
    runtime_bin = Path(sys.base_prefix) / "Library" / "bin"
    for dll_name in ("libcrypto-3-x64.dll", "libssl-3-x64.dll"):
        dll_path = runtime_bin / dll_name
        if dll_path.is_file():
            binaries.append((str(dll_path), "."))

a = Analysis(
    [str(project_dir / "desktop" / "launcher.py")],
    pathex=[str(project_dir)],
    binaries=binaries,
    datas=[(str(project_dir / "dist"), "dist")],
    hiddenimports=hidden_imports,
    hookspath=[],
    hooksconfig={},
    runtime_hooks=[],
    excludes=[],
    noarchive=False,
    optimize=0,
)
pyz = PYZ(a.pure)

exe = EXE(
    pyz,
    a.scripts,
    a.binaries,
    a.datas,
    [],
    name="FlowLens",
    debug=False,
    bootloader_ignore_signals=False,
    strip=False,
    upx=True,
    console=False,
    disable_windowed_traceback=False,
    argv_emulation=False,
    target_arch=None,
    codesign_identity=None,
    entitlements_file=None,
)

if sys.platform == "darwin":
    app = BUNDLE(
        exe,
        name="FlowLens.app",
        icon=None,
        bundle_identifier="com.flowlens.desktop",
        info_plist={
            "NSHighResolutionCapable": True,
            "LSMinimumSystemVersion": "11.0",
        },
    )
