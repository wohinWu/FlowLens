from __future__ import annotations

import unittest
from unittest.mock import patch

from fastapi.testclient import TestClient

from . import folder_picker
from .main import app


class FolderPickerTests(unittest.TestCase):
    def test_macos_native_picker_is_preferred(self) -> None:
        with (
            patch.object(folder_picker.sys, "platform", "darwin"),
            patch.object(
                folder_picker,
                "_pick_with_macos_dialog",
                return_value="/Users/demo/Work",
            ) as native_picker,
            patch.object(folder_picker, "_pick_with_tkinter") as fallback_picker,
        ):
            selected = folder_picker.open_folder_picker()

        self.assertEqual(selected, "/Users/demo/Work")
        native_picker.assert_called_once_with()
        fallback_picker.assert_not_called()

    def test_macos_native_failure_falls_back_to_tkinter(self) -> None:
        with (
            patch.object(folder_picker.sys, "platform", "darwin"),
            patch.object(
                folder_picker,
                "_pick_with_macos_dialog",
                side_effect=folder_picker.FolderPickerUnavailable("native failed"),
            ),
            patch.object(
                folder_picker,
                "_pick_with_tkinter",
                return_value="/Users/demo/Work",
            ) as fallback_picker,
        ):
            selected = folder_picker.open_folder_picker()

        self.assertEqual(selected, "/Users/demo/Work")
        fallback_picker.assert_called_once_with()

    def test_windows_native_picker_is_preferred(self) -> None:
        with (
            patch.object(folder_picker.sys, "platform", "win32"),
            patch.object(
                folder_picker,
                "_pick_with_windows_dialog",
                return_value=r"C:\\Project\\demo",
            ) as native_picker,
            patch.object(folder_picker, "_pick_with_tkinter") as fallback_picker,
        ):
            selected = folder_picker.open_folder_picker()

        self.assertEqual(selected, r"C:\\Project\\demo")
        native_picker.assert_called_once_with()
        fallback_picker.assert_not_called()

    def test_windows_cancel_returns_empty_without_fallback(self) -> None:
        with (
            patch.object(folder_picker.sys, "platform", "win32"),
            patch.object(
                folder_picker,
                "_pick_with_windows_dialog",
                return_value="",
            ),
            patch.object(folder_picker, "_pick_with_tkinter") as fallback_picker,
        ):
            selected = folder_picker.open_folder_picker()

        self.assertEqual(selected, "")
        fallback_picker.assert_not_called()

    def test_windows_native_failure_falls_back_to_tkinter(self) -> None:
        with (
            patch.object(folder_picker.sys, "platform", "win32"),
            patch.object(
                folder_picker,
                "_pick_with_windows_dialog",
                side_effect=folder_picker.FolderPickerUnavailable("native failed"),
            ),
            patch.object(
                folder_picker,
                "_pick_with_tkinter",
                return_value=r"D:\\Work",
            ) as fallback_picker,
        ):
            selected = folder_picker.open_folder_picker()

        self.assertEqual(selected, r"D:\\Work")
        fallback_picker.assert_called_once_with()

    def test_all_pickers_failed_uses_safe_api_message(self) -> None:
        with (
            patch.object(folder_picker.sys, "platform", "win32"),
            patch.object(
                folder_picker,
                "_pick_with_windows_dialog",
                side_effect=folder_picker.FolderPickerUnavailable("native failed"),
            ),
            patch.object(
                folder_picker,
                "_pick_with_tkinter",
                side_effect=folder_picker.FolderPickerUnavailable("tk failed"),
            ),
        ):
            with self.assertRaisesRegex(
                folder_picker.FolderPickerUnavailable,
                "系统文件夹选择器不可用",
            ):
                folder_picker.open_folder_picker()

    def test_select_folder_route_returns_selected_path(self) -> None:
        with (
            patch("server.main.open_folder_picker", return_value=r"C:\\Project\\demo"),
            TestClient(app) as client,
        ):
            response = client.post("/api/system/select-folder")

        self.assertEqual(response.status_code, 200)
        self.assertEqual(response.json(), {"folder_path": r"C:\\Project\\demo"})

    def test_select_folder_route_maps_desktop_failure_to_503(self) -> None:
        with (
            patch(
                "server.main.open_folder_picker",
                side_effect=folder_picker.FolderPickerUnavailable("picker unavailable"),
            ),
            TestClient(app) as client,
        ):
            response = client.post("/api/system/select-folder")

        self.assertEqual(response.status_code, 503)
        self.assertEqual(response.json(), {"detail": "picker unavailable"})


if __name__ == "__main__":
    unittest.main()
