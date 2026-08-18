from __future__ import annotations

import json
import tempfile
import unittest
from pathlib import Path

from fastapi.testclient import TestClient

from .main import app, build_manual_report
from .protocol import generate_thread_protocol_files, read_thread_bootstrap_result
from .schemas import ManualSightingRequest
from .watcher import FlowLensWatcher


class ThreadProtocolTests(unittest.TestCase):
    def test_bootstrap_result_and_canonical_focus_sync(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            result = generate_thread_protocol_files(
                folder_path=directory,
                journey_id="journey_test",
                journey_title="Test Journey",
                thread_id="thread_initial",
                thread_title="Initial thread",
                agent_name="OpenAI Codex",
                context_summary="Existing prototype",
                focuses=[],
                bootstrap_mode=True,
            )
            thread_dir = Path(result["thread_dir"])
            self.assertTrue((thread_dir / "SKILL.md").is_file())
            self.assertTrue((thread_dir / "progress.json").is_file())
            self.assertFalse((thread_dir / "bootstrap-result.json").exists())
            skill = (thread_dir / "SKILL.md").read_text(encoding="utf-8")
            self.assertIn("只生成用户与当前对话已经商量好的下一步", skill)
            self.assertIn("观察事件触发标准", skill)
            initial_progress = json.loads(
                (thread_dir / "progress.json").read_text(encoding="utf-8"),
            )
            self.assertEqual(initial_progress["schema_version"], 4)
            self.assertEqual(initial_progress["binding_status"], "waiting_for_agent")

            bootstrap_result = {
                "schema_version": 3,
                "journey_id": "journey_test",
                "thread_id": "thread_initial",
                "title": "Test Journey",
                "summary": "The prototype exists and onboarding is active.",
                "focuses": [
                    {
                        "local_focus_id": "onboarding",
                        "title": "Simplify onboarding",
                        "description": "Use an agent-generated map.",
                        "next_action": "Discuss the next onboarding revision.",
                        "completion_signal": "A revised onboarding draft exists.",
                        "attention_kind": "focus",
                        "status": "in_progress",
                    },
                ],
                "open_questions": [],
                "recent_artifacts": [],
                "generated_at": 1_700_000_000,
            }
            (thread_dir / "bootstrap-result.json").write_text(
                json.dumps(bootstrap_result),
                encoding="utf-8",
            )
            read_result = read_thread_bootstrap_result(
                folder_path=directory,
                journey_id="journey_test",
                thread_id="thread_initial",
            )
            self.assertTrue(read_result["ready"])
            self.assertEqual(
                read_result["result"]["focuses"][0]["title"],
                "Simplify onboarding",
            )

            initial_progress["binding_status"] = "bound"
            initial_progress["bound_at"] = 1_700_000_000
            initial_progress["status"] = "needs_assignment"
            (thread_dir / "progress.json").write_text(
                json.dumps(initial_progress),
                encoding="utf-8",
            )

            generate_thread_protocol_files(
                folder_path=directory,
                journey_id="journey_test",
                journey_title="Test Journey",
                thread_id="thread_initial",
                thread_title="Initial thread",
                agent_name="OpenAI Codex",
                context_summary=bootstrap_result["summary"],
                focuses=[
                    {
                        "node_id": "node_canonical",
                        "title": "Simplify onboarding",
                        "description": "Use an agent-generated map.",
                        "attention_kind": "focus",
                        "status": "in_progress",
                    },
                ],
                bootstrap_mode=False,
            )
            progress = json.loads(
                (thread_dir / "progress.json").read_text(encoding="utf-8"),
            )
            self.assertEqual(progress["focuses"][0]["node_id"], "node_canonical")
            self.assertEqual(progress["status"], "active")
            self.assertEqual(progress["binding_status"], "bound")

    def test_bootstrap_can_pause_when_no_future_direction_exists(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            result = generate_thread_protocol_files(
                folder_path=directory,
                journey_id="journey_direction",
                journey_title="Direction needed",
                thread_id="thread_direction",
                thread_title="First conversation",
                agent_name="OpenAI Codex",
                context_summary="Only completed work is known.",
                focuses=[],
                bootstrap_mode=True,
            )
            thread_dir = Path(result["thread_dir"])
            (thread_dir / "bootstrap-result.json").write_text(
                json.dumps(
                    {
                        "schema_version": 4,
                        "journey_id": "journey_direction",
                        "thread_id": "thread_direction",
                        "initialization_status": "needs_user_direction",
                        "summary": "尚未商量好下一步。",
                        "focuses": [],
                    },
                    ensure_ascii=False,
                ),
                encoding="utf-8",
            )
            read_result = read_thread_bootstrap_result(
                folder_path=directory,
                journey_id="journey_direction",
                thread_id="thread_direction",
            )
            self.assertTrue(read_result["ready"])
            self.assertEqual(read_result["status"], "needs_user_direction")


class MultiThreadWatcherTests(unittest.IsolatedAsyncioTestCase):
    async def test_two_folders_for_one_journey_remain_registered(self) -> None:
        pushed: list[dict] = []

        async def push(message: dict) -> None:
            pushed.append(message)

        with tempfile.TemporaryDirectory() as directory:
            folder_a = Path(directory) / "work-a"
            folder_b = Path(directory) / "work-b"
            folder_a.mkdir()
            folder_b.mkdir()
            for folder, thread_id in (
                (folder_a, "thread_a"),
                (folder_b, "thread_b"),
            ):
                generate_thread_protocol_files(
                    folder_path=str(folder),
                    journey_id="journey_test",
                    journey_title="Test Journey",
                    thread_id=thread_id,
                    thread_title=thread_id,
                    agent_name="OpenAI Codex",
                    context_summary="",
                    focuses=[],
                    bootstrap_mode=False,
                )

            watcher = FlowLensWatcher(push)
            await watcher.register_thread("journey_test", "thread_a", str(folder_a))
            await watcher.register_thread("journey_test", "thread_b", str(folder_b))
            self.assertEqual(watcher.watch_count, 2)

            progress_path = (
                folder_b / ".flowlens" / "threads" / "thread_b" / "progress.json"
            )
            progress = json.loads(progress_path.read_text(encoding="utf-8"))
            progress["focuses"] = [
                {
                    "node_id": "node_b",
                    "title": "Folder B focus",
                    "status": "in_progress",
                },
            ]
            progress["attention_events"] = [
                {
                    "event_id": "event_b",
                    "node_id": "node_b",
                    "event_type": "decision_needed",
                    "title": "Folder B needs a decision",
                    "summary": "Choose the next direction.",
                    "created_at": 1_700_000_000,
                },
            ]
            progress_path.write_text(json.dumps(progress), encoding="utf-8")
            thread_entry = next(
                entry
                for entry in watcher._entries.values()
                if entry.thread_id == "thread_b"
            )
            reports = watcher._build_reports(thread_entry, progress, "signature")
            self.assertTrue(
                any(report.get("thread_id") == "thread_b" for report in reports),
                reports,
            )
            progress_payload, diagnostics = watcher._build_thread_progress(
                thread_entry,
                progress,
            )
            self.assertEqual(progress_payload["focus_count"], 1)
            self.assertEqual(diagnostics, [])

            progress["attention_events"].append(
                {
                    "event_id": "event_unassigned",
                    "node_id": "node_not_assigned",
                    "event_type": "blocked",
                    "title": "Invalid event",
                },
            )
            reports = watcher._build_reports(thread_entry, progress, "signature-2")
            self.assertFalse(
                any(report["node_id"] == "node_not_assigned" for report in reports),
            )
            _, diagnostics = watcher._build_thread_progress(thread_entry, progress)
            self.assertTrue(
                any(item["code"] == "event_node_not_assigned" for item in diagnostics),
            )
            await watcher.shutdown()
            self.assertEqual(watcher.watch_count, 0)


class ThreadApiTests(unittest.TestCase):
    def test_prepare_and_read_bootstrap_routes(self) -> None:
        with tempfile.TemporaryDirectory() as directory, TestClient(app) as client:
            prepared = client.post(
                "/api/agent/flowlens/thread",
                json={
                    "journey_id": "journey_api",
                    "journey_title": "API Journey",
                    "thread_id": "thread_api",
                    "thread_title": "Initial thread",
                    "folder_path": directory,
                    "agent_name": "OpenAI Codex",
                    "context_summary": "Existing work",
                    "focuses": [],
                    "bootstrap_mode": True,
                    "register_watch": False,
                },
            )
            self.assertEqual(prepared.status_code, 200)
            payload = prepared.json()
            self.assertEqual(payload["schema_version"], 4)
            self.assertIn("绑定为工作线程", payload["instruction"])

            thread_dir = Path(payload["thread_dir"])
            (thread_dir / "bootstrap-result.json").write_text(
                json.dumps(
                    {
                        "schema_version": 3,
                        "journey_id": "journey_api",
                        "thread_id": "thread_api",
                        "title": "API Journey",
                        "summary": "Ready",
                        "focuses": [
                            {
                                "title": "Active focus",
                                "description": "Current work",
                                "attention_kind": "focus",
                                "status": "in_progress",
                            },
                        ],
                    },
                ),
                encoding="utf-8",
            )
            read_result = client.post(
                "/api/agent/flowlens/thread/bootstrap-result",
                json={
                    "journey_id": "journey_api",
                    "thread_id": "thread_api",
                    "folder_path": directory,
                },
            )
            self.assertEqual(read_result.status_code, 200)
            self.assertTrue(read_result.json()["ready"])


class ManualSightingCopyTests(unittest.TestCase):
    def test_new_and_legacy_clue_labels_are_supported(self) -> None:
        for prefix in ("观察线索类型", "信号类型"):
            report = build_manual_report(
                ManualSightingRequest(
                    workspace_id="journey_test",
                    node_id="node_test",
                    node_title="Test node",
                    summary_text=f"[{prefix}：工作受阻]\n等待权限。",
                ),
            )
            self.assertEqual(report.report_type, "blocked")
            self.assertEqual(report.title, "这个观察点可能需要帮助才能继续")


if __name__ == "__main__":
    unittest.main()
