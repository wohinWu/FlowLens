from __future__ import annotations

import asyncio
from dataclasses import dataclass
from datetime import datetime, timezone
from typing import Any
from uuid import uuid4

from progress_evaluation_llm import AIHubMixProgressEvaluator
from schemas import (
    EvidenceResult,
    JobAcceptedResponse,
    JobError,
    JobStatusResponse,
    ProgressEvaluationJobRequest,
    ProgressEvaluationResult,
    ResultMeta,
    SuggestedSubtask,
    TaskDecompositionJobRequest,
    TaskDecompositionResult,
)
from task_decomposition_llm import AIHubMixTaskDecomposer


def _now_ts() -> int:
    return int(datetime.now(timezone.utc).timestamp())


def _model_to_dict(model: Any) -> dict[str, Any]:
    if hasattr(model, "model_dump"):
        return model.model_dump()
    return model.dict()


@dataclass
class JobRecord:
    job_id: str
    job_type: str
    status: str
    created_at: int
    updated_at: int
    result: dict[str, Any] | None = None
    error: JobError | None = None
    payload: Any = None


class AgentJobService:
    def __init__(self) -> None:
        self._jobs: dict[str, JobRecord] = {}
        self._lock = asyncio.Lock()
        self._task_decomposer = AIHubMixTaskDecomposer()
        self._progress_evaluator = AIHubMixProgressEvaluator()

    async def create_task_decomposition_job(
        self, request: TaskDecompositionJobRequest
    ) -> JobAcceptedResponse:
        return await self._create_job("task_decomposition", request)

    async def create_progress_evaluation_job(
        self, request: ProgressEvaluationJobRequest
    ) -> JobAcceptedResponse:
        return await self._create_job("progress_evaluation", request)

    async def get_job(self, job_id: str) -> JobStatusResponse | None:
        async with self._lock:
            record = self._jobs.get(job_id)
            if record is None:
                return None
            return self._to_status_response(record)

    async def _create_job(self, job_type: str, payload: Any) -> JobAcceptedResponse:
        now = _now_ts()
        job_id = f"job_{job_type}_{uuid4().hex[:10]}"
        record = JobRecord(
            job_id=job_id,
            job_type=job_type,
            status="queued",
            created_at=now,
            updated_at=now,
            payload=payload,
        )
        async with self._lock:
            self._jobs[job_id] = record

        asyncio.create_task(self._run_job(job_id))
        return JobAcceptedResponse(
            job_id=job_id,
            job_type=job_type,
            status="queued",
            created_at=now,
        )

    async def _run_job(self, job_id: str) -> None:
        record = await self._set_status(job_id, "running")
        if record is None:
            return
        try:
            if record.job_type == "task_decomposition":
                result = self._build_task_decomposition_result(record.payload)
            else:
                result = self._build_progress_evaluation_result(record.payload)
            await self._complete_job(job_id, result)
        except Exception as exc:
            await self._fail_job(
                job_id,
                JobError(
                    code="JOB_EXECUTION_FAILED",
                    message=str(exc),
                    details={"job_type": record.job_type},
                ),
            )

    async def _set_status(self, job_id: str, status: str) -> JobRecord | None:
        async with self._lock:
            record = self._jobs.get(job_id)
            if record is None:
                return None
            record.status = status
            record.updated_at = _now_ts()
            return record

    async def _complete_job(self, job_id: str, result: dict[str, Any]) -> None:
        async with self._lock:
            record = self._jobs[job_id]
            record.status = "succeeded"
            record.result = result
            record.error = None
            record.updated_at = _now_ts()

    async def _fail_job(self, job_id: str, error: JobError) -> None:
        async with self._lock:
            record = self._jobs[job_id]
            record.status = "failed"
            record.error = error
            record.updated_at = _now_ts()

    @staticmethod
    def _to_status_response(record: JobRecord) -> JobStatusResponse:
        return JobStatusResponse(
            job_id=record.job_id,
            job_type=record.job_type,
            status=record.status,
            created_at=record.created_at,
            updated_at=record.updated_at,
            result=record.result,
            error=record.error,
        )

    def _build_task_decomposition_result(
        self, request: TaskDecompositionJobRequest
    ) -> dict[str, Any]:
        min_count = max(2, min(request.constraints.target_subtask_count_min, 3))
        max_count = max(min_count, min(request.constraints.target_subtask_count_max, 3))

        llm_items = self._task_decomposer.generate(
            request_payload=_model_to_dict(request),
            min_count=min_count,
            max_count=max_count,
        )
        if not llm_items:
            raise ValueError("TASK_DECOMPOSITION_LLM_INVALID_OUTPUT")

        subtasks = [
            SuggestedSubtask(
                title=item["title"],
                description=item["description"],
                rationale=item["rationale"],
            )
            for item in llm_items
        ]
        result = TaskDecompositionResult(
            parent_node_id=request.parent_node_id,
            suggested_subtasks=subtasks,
            meta=ResultMeta(
                model_name="aihubmix-gpt-4o-mini",
                generated_at=_now_ts(),
            ),
        )
        return _model_to_dict(result)

    def _build_progress_evaluation_result(
        self, request: ProgressEvaluationJobRequest
    ) -> dict[str, Any]:
        llm_result = self._progress_evaluator.evaluate(_model_to_dict(request))
        if not llm_result:
            raise ValueError("PROGRESS_EVALUATION_LLM_INVALID_OUTPUT")

        result = ProgressEvaluationResult(
            node_id=str(llm_result["node_id"]),
            progress_detected=bool(llm_result["progress_detected"]),
            completion_detected=bool(llm_result["completion_detected"]),
            progress_kind=str(llm_result["progress_kind"]),
            confidence=round(float(llm_result["confidence"]), 2),
            evidence=EvidenceResult(
                source_role_id=str(llm_result["evidence"]["source_role_id"]),
                quote=str(llm_result["evidence"]["quote"]),
                rule=str(llm_result["evidence"]["rule"]),
                confidence=round(float(llm_result["evidence"]["confidence"]), 2),
            ),
            summary=str(llm_result["summary"]),
            suggested_actions=[str(x) for x in llm_result["suggested_actions"]],
            meta=ResultMeta(
                model_name="aihubmix-gpt-4o-mini",
                evaluated_at=_now_ts(),
            ),
        )
        return _model_to_dict(result)
