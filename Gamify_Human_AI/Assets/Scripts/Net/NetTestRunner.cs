using System;
using System.Collections;
using GamifyHumanAI.Data;
using Newtonsoft.Json;
using UnityEngine;

namespace GamifyHumanAI.Net
{
    /// <summary>
    /// 任务拆分联调脚本（MVP）：
    /// 1) 创建 task-decomposition job
    /// 2) 轮询 job 直到完成
    /// 3) 在 Unity Console 打印拆分结果
    /// </summary>
    public class NetTestRunner : MonoBehaviour
    {
        [Header("Backend")]
        [SerializeField] private string _baseUrl = "http://127.0.0.1:8000";

        [Header("Polling")]
        [SerializeField] private float _pollIntervalSec = 0.6f;
        [SerializeField] private int _maxPollCount = 30;

        [Header("Input (simulate frontend user input.raw_description)")]
        [TextArea(3, 6)]
        [SerializeField] private string _rawTaskInput = "把 related work 拆成2-3个可执行步骤，重点是资料检索、分类和写作结构。";

        [Header("Optional Save Dir")]
        [SerializeField] private string _customSaveDir = "";

        private readonly PythonHttpClient _client = new PythonHttpClient();
        private const int LogMax = 800;

        private IEnumerator Start()
        {
            JourneyManager.Initialize(string.IsNullOrWhiteSpace(_customSaveDir) ? null : _customSaveDir);
            _client.BaseUrl = _baseUrl;

            var manager = JourneyManager.Instance;
            EnsureActiveJourney(manager);

            bool healthOk = false;
            string healthBody = string.Empty;
            LogInfo($"[Step1] GET {_client.BaseUrl}/health");
            yield return _client.HealthCheck((ok, body) =>
            {
                healthOk = ok;
                healthBody = body ?? string.Empty;
            });
            LogInfo($"[Health] code={_client.LastResponseCode} {(healthOk ? "SUCCESS" : "FAIL")} body={Short(healthBody)}");
            if (!healthOk)
            {
                LogInfo("后端未启动，请先运行 Backend/start_agent.bat");
                yield break;
            }

            string createReqJson = BuildTaskDecompositionCreateJson(manager, _rawTaskInput);
            bool createOk = false;
            string createResp = string.Empty;

            LogInfo("[Step2] POST /agent/task-decomposition/jobs");
            LogInfo($"[Input] raw_description={_rawTaskInput}");
            LogInfo($"[CreateReq] {Short(createReqJson)}");
            yield return _client.PostTaskDecompositionJob(createReqJson, (ok, body) =>
            {
                createOk = ok;
                createResp = body ?? string.Empty;
            });
            LogInfo($"[CreateResp] code={_client.LastResponseCode} {(createOk ? "SUCCESS" : "FAIL")} body={Short(createResp)}");
            if (!createOk)
                yield break;

            JobAcceptedResponse createJob;
            if (!TryParseJson(createResp, out createJob) || string.IsNullOrWhiteSpace(createJob.job_id))
            {
                LogInfo("[Error] 创建 job 成功但响应格式不符合预期");
                yield break;
            }

            yield return PollJobUntilFinished(createJob.job_id);
        }

        private IEnumerator PollJobUntilFinished(string jobId)
        {
            LogInfo($"[Step3] 开始轮询 job_id={jobId}");
            for (int i = 1; i <= _maxPollCount; i++)
            {
                bool ok = false;
                string body = string.Empty;
                yield return _client.GetAgentJob(jobId, (x, y) =>
                {
                    ok = x;
                    body = y ?? string.Empty;
                });

                if (!ok)
                {
                    LogInfo($"[Poll#{i}] FAIL code={_client.LastResponseCode} body={Short(body)}");
                    yield break;
                }

                JobStatusResponse status;
                if (!TryParseJson(body, out status))
                {
                    LogInfo($"[Poll#{i}] Parse failed body={Short(body)}");
                    yield break;
                }

                LogInfo($"[Poll#{i}] status={status.status}");

                if (status.status == "succeeded")
                {
                    PrintTaskDecompositionResult(status);
                    yield break;
                }

                if (status.status == "failed")
                {
                    string err = status.error != null ? $"{status.error.code} {status.error.message}" : "(no detail)";
                    LogInfo($"[Result] FAILED {err}");
                    yield break;
                }

                yield return new WaitForSeconds(_pollIntervalSec);
            }

            LogInfo($"[Result] timeout: exceeded {_maxPollCount} polls");
        }

        private static void EnsureActiveJourney(JourneyManager manager)
        {
            var state = manager.GetActiveJourney();
            if (state == null)
            {
                state = manager.CreateNewJourney("Async Job Test", "Verify Unity-Python async job contract");
            }

            if (!state.roadmap.Exists(n => n.nodeId == "n1"))
            {
                manager.AddRoadmapNode(new RoadmapNode
                {
                    nodeId = "n1",
                    title = "Related Work Section",
                    description = "Need to expand this section into actionable subtasks",
                    order = state.roadmap.Count,
                    status = NodeStatus.in_progress,
                });
            }
        }

        private static string BuildTaskDecompositionCreateJson(JourneyManager manager, string rawTaskInput)
        {
            var active = manager.GetActiveJourney();
            string journeyName = active != null ? active.name : "Untitled Journey";
            string journeyGoal = active != null ? active.goal : "Unknown Goal";
            string input = string.IsNullOrWhiteSpace(rawTaskInput)
                ? "请将当前任务拆分为2-3个可执行步骤。"
                : rawTaskInput.Trim();

            var payload = new
            {
                request_id = "req_" + Guid.NewGuid().ToString("N"),
                journey_id = active != null ? active.journeyId : "journey_unity_stage1",
                parent_node_id = "n1",
                context = new
                {
                    journey_name = journeyName,
                    journey_goal = journeyGoal,
                    parent_node_title = "Related Work Section",
                    parent_node_description = "Need to expand this section into actionable subtasks",
                    existing_sibling_titles = new[] { "Collect key papers", "Summarize contribution gaps" },
                    available_roles = new[]
                    {
                        new { role_id = "role_1", name = "Planner" },
                        new { role_id = "role_2", name = "Researcher" },
                    }
                },
                user_input = new
                {
                    raw_description = input
                },
                constraints = new
                {
                    target_subtask_count_min = 2,
                    target_subtask_count_max = 3,
                    language = "zh-CN"
                }
            };

            return JsonConvert.SerializeObject(payload, Formatting.None);
        }

        private void PrintTaskDecompositionResult(JobStatusResponse status)
        {
            LogInfo("[Result] SUCCEEDED");
            if (status.result == null)
            {
                LogInfo("[Result] result is null");
                return;
            }

            var json = JsonConvert.SerializeObject(status.result);
            LogInfo($"[Result] raw_result={Short(json)}");
            TaskDecompositionResult result;
            if (!TryParseJson(json, out result))
            {
                LogInfo($"[Result] parse result failed raw={Short(json)}");
                return;
            }

            LogInfo($"[Result] parent_node_id={result.parent_node_id}");
            LogInfo($"[Result] model_name={result.meta?.model_name}");

            if (result.suggested_subtasks == null || result.suggested_subtasks.Length == 0)
            {
                LogInfo("[Result] suggested_subtasks is empty");
                return;
            }

            for (int i = 0; i < result.suggested_subtasks.Length; i++)
            {
                var item = result.suggested_subtasks[i];
                string title = string.IsNullOrWhiteSpace(item.title) ? "(EMPTY_TITLE_FROM_BACKEND)" : item.title;
                LogInfo($"[Subtask#{i + 1}] title={title}");
                LogInfo($"[Subtask#{i + 1}] description={Short(item.description)}");
                LogInfo($"[Subtask#{i + 1}] rationale={Short(item.rationale)}");
            }
        }

        private static bool TryParseJson<T>(string json, out T data)
        {
            data = default(T);
            if (string.IsNullOrWhiteSpace(json))
                return false;

            try
            {
                data = JsonConvert.DeserializeObject<T>(json);
                return data != null;
            }
            catch
            {
                return false;
            }
        }

        private static string Short(string s)
        {
            if (string.IsNullOrEmpty(s))
                return string.Empty;
            return s.Length <= LogMax ? s : s.Substring(0, LogMax) + "...(truncated)";
        }

        private static void LogInfo(string msg)
        {
            UnityEngine.Debug.Log("[NetTestRunner] " + msg);
        }

        [Serializable]
        private class JobAcceptedResponse
        {
            public string job_id;
            public string job_type;
            public string status;
            public long created_at;
        }

        [Serializable]
        private class JobStatusResponse
        {
            public string job_id;
            public string job_type;
            public string status;
            public long created_at;
            public long updated_at;
            public object result;
            public JobError error;
        }

        [Serializable]
        private class JobError
        {
            public string code;
            public string message;
            public object details;
        }

        [Serializable]
        private class TaskDecompositionResult
        {
            public string parent_node_id;
            public SuggestedSubtask[] suggested_subtasks;
            public ResultMeta meta;
        }

        [Serializable]
        private class ResultMeta
        {
            public string model_name;
            public long generated_at;
        }

        [Serializable]
        private class SuggestedSubtask
        {
            public string title;
            public string description;
            public string rationale;
        }
    }
}
