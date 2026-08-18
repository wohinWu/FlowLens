from __future__ import annotations

import logging
import shutil
import subprocess
import sys

logger = logging.getLogger(__name__)


class FolderPickerUnavailable(RuntimeError):
    """Raised when the local desktop cannot present a folder picker."""


_WINDOWS_PICKER_SCRIPT = r"""
Add-Type -AssemblyName System.Windows.Forms
[System.Windows.Forms.Application]::EnableVisualStyles()
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)

$owner = New-Object System.Windows.Forms.Form
$owner.Width = 1
$owner.Height = 1
$owner.ShowInTaskbar = $false
$owner.TopMost = $true
$owner.Opacity = 0
$owner.StartPosition = [System.Windows.Forms.FormStartPosition]::CenterScreen

$dialog = New-Object System.Windows.Forms.FolderBrowserDialog
$dialog.Description = '选择 AI Agent 的工作文件夹'
$dialog.ShowNewFolderButton = $true

try {
    $owner.Show()
    $owner.Activate()
    $result = $dialog.ShowDialog($owner)
    if ($result -eq [System.Windows.Forms.DialogResult]::OK) {
        [Console]::Write($dialog.SelectedPath)
    }
}
finally {
    $dialog.Dispose()
    $owner.Close()
    $owner.Dispose()
}
"""

_MACOS_PICKER_SCRIPT = """
try
    POSIX path of (choose folder with prompt "选择 AI Agent 的工作文件夹")
on error number -128
    return ""
end try
"""


def _pick_with_windows_dialog() -> str:
    powershell = shutil.which("powershell.exe") or shutil.which("powershell")
    if not powershell:
        raise FolderPickerUnavailable("Windows PowerShell 不可用。")

    startupinfo = None
    creationflags = 0
    if hasattr(subprocess, "STARTUPINFO"):
        startupinfo = subprocess.STARTUPINFO()
        startupinfo.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        startupinfo.wShowWindow = subprocess.SW_HIDE
    if hasattr(subprocess, "CREATE_NO_WINDOW"):
        creationflags = subprocess.CREATE_NO_WINDOW

    try:
        result = subprocess.run(
            [
                powershell,
                "-NoLogo",
                "-NoProfile",
                "-STA",
                "-Command",
                _WINDOWS_PICKER_SCRIPT,
            ],
            capture_output=True,
            check=False,
            encoding="utf-8",
            errors="replace",
            timeout=115,
            startupinfo=startupinfo,
            creationflags=creationflags,
        )
    except (OSError, subprocess.SubprocessError) as error:
        raise FolderPickerUnavailable("Windows 文件夹选择器启动失败。") from error

    if result.returncode != 0:
        detail = result.stderr.strip() or f"exit code {result.returncode}"
        raise FolderPickerUnavailable(
            f"Windows 文件夹选择器异常退出：{detail}"
        )
    return result.stdout.strip()


def _pick_with_macos_dialog() -> str:
    osascript = shutil.which("osascript")
    if not osascript:
        raise FolderPickerUnavailable("macOS osascript 不可用。")

    try:
        result = subprocess.run(
            [osascript, "-e", _MACOS_PICKER_SCRIPT],
            capture_output=True,
            check=False,
            encoding="utf-8",
            errors="replace",
            timeout=115,
        )
    except (OSError, subprocess.SubprocessError) as error:
        raise FolderPickerUnavailable("macOS 文件夹选择器启动失败。") from error

    if result.returncode != 0:
        detail = result.stderr.strip() or f"exit code {result.returncode}"
        raise FolderPickerUnavailable(f"macOS 文件夹选择器异常退出：{detail}")
    return result.stdout.strip()


def _pick_with_tkinter() -> str:
    root = None
    try:
        import tkinter as tk
        from tkinter import filedialog

        root = tk.Tk()
        root.withdraw()
        root.attributes("-topmost", True)
        root.update_idletasks()
        return filedialog.askdirectory(
            parent=root,
            title="选择 AI Agent 的工作文件夹",
            mustexist=True,
        )
    except Exception as error:
        raise FolderPickerUnavailable("Python 桌面文件夹选择器不可用。") from error
    finally:
        if root is not None:
            try:
                root.destroy()
            except Exception:
                pass


def open_folder_picker() -> str:
    """Open a native desktop picker and return an empty string when cancelled."""

    if sys.platform == "win32":
        try:
            return _pick_with_windows_dialog()
        except FolderPickerUnavailable as windows_error:
            logger.warning("Native Windows folder picker failed: %s", windows_error)
            try:
                return _pick_with_tkinter()
            except FolderPickerUnavailable as tkinter_error:
                raise FolderPickerUnavailable(
                    "系统文件夹选择器不可用，请手动输入路径。"
                ) from tkinter_error
    if sys.platform == "darwin":
        try:
            return _pick_with_macos_dialog()
        except FolderPickerUnavailable as macos_error:
            logger.warning("Native macOS folder picker failed: %s", macos_error)
            try:
                return _pick_with_tkinter()
            except FolderPickerUnavailable as tkinter_error:
                raise FolderPickerUnavailable(
                    "系统文件夹选择器不可用，请手动输入路径。"
                ) from tkinter_error
    try:
        return _pick_with_tkinter()
    except FolderPickerUnavailable as error:
        raise FolderPickerUnavailable(
            "系统文件夹选择器不可用，请手动输入路径。"
        ) from error
