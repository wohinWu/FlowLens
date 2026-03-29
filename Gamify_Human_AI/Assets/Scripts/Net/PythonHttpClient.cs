using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace GamifyHumanAI.Net
{
    /// <summary>
    /// Python HTTP 通信客户端（UnityWebRequest 版本）。
    /// 说明：当前项目已稳定使用 Newtonsoft.Json，System.Text.Json 在 Unity 2022.3
    /// 默认环境不总是可用，故本文件仅负责网络收发，JSON 解析交由调用方处理。
    /// </summary>
    [Serializable]
    public class PythonHttpClient
    {
        public string BaseUrl = "http://127.0.0.1:8000";
        public long LastResponseCode { get; private set; }
        public string LastRequestUrl { get; private set; }
        public string LastError { get; private set; }

        // 调用外部 LLM 时偶发会超过 5 秒，这里放宽超时避免误报失败。
        private const int TimeoutSeconds = 20;

        public IEnumerator HealthCheck(Action<bool, string> cb)
        {
            string url = BuildUrl("/health");
            LastRequestUrl = url;
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = TimeoutSeconds;
                yield return req.SendWebRequest();

                string body = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;
                LastResponseCode = req.responseCode;
                LastError = req.error;
                bool ok = req.result == UnityWebRequest.Result.Success &&
                          req.responseCode >= 200 && req.responseCode < 300;

                if (ok)
                {
                    cb?.Invoke(true, body);
                }
                else
                {
                    string msg = $"HTTP {(int)req.responseCode}; error={req.error}; body={body}";
                    cb?.Invoke(false, msg);
                }
            }
        }

        public IEnumerator PostAgentEvent(string eventJson, Action<bool, string> cb)
        {
            yield return PostJson("/agent/event", eventJson, cb);
        }

        /// <summary>
        /// 启动/重启 Playwright 聊天会话窗口。
        /// 与 ChatGptBridgeClient 保持一致：POST /start-session { url }。
        /// </summary>
        public IEnumerator PostStartSession(string requestJson, Action<bool, string> cb)
        {
            yield return PostJson("/start-session", requestJson, cb);
        }

        /// <summary>
        /// 第一步联调：创建“任务拆分”异步任务。
        /// </summary>
        public IEnumerator PostTaskDecompositionJob(string requestJson, Action<bool, string> cb)
        {
            yield return PostJson("/agent/task-decomposition/jobs", requestJson, cb);
        }

        /// <summary>
        /// 绑定当前 progress 判定上下文。
        /// </summary>
        public IEnumerator PostProgressContext(string requestJson, Action<bool, string> cb)
        {
            yield return PostJson("/agent/progress-context", requestJson, cb);
        }

        /// <summary>
        /// 第一步联调：创建“进展判定”异步任务。
        /// </summary>
        public IEnumerator PostProgressEvaluationJob(string requestJson, Action<bool, string> cb)
        {
            yield return PostJson("/agent/progress-evaluation/jobs", requestJson, cb);
        }

        /// <summary>
        /// 轮询查询异步任务状态，直到 succeeded / failed。
        /// </summary>
        public IEnumerator GetAgentJob(string jobId, Action<bool, string> cb)
        {
            if (string.IsNullOrWhiteSpace(jobId))
            {
                cb?.Invoke(false, "jobId is empty");
                yield break;
            }

            string path = "/agent/jobs/" + jobId.Trim();
            yield return GetJson(path, cb);
        }

        private IEnumerator PostJson(string path, string json, Action<bool, string> cb)
        {
            string url = BuildUrl(path);
            LastRequestUrl = url;
            byte[] payload = Encoding.UTF8.GetBytes(string.IsNullOrEmpty(json) ? "{}" : json);

            using (var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(payload);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.timeout = TimeoutSeconds;
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("Accept", "application/json");

                yield return req.SendWebRequest();
                HandleResponse(req, cb);
            }
        }

        private IEnumerator GetJson(string path, Action<bool, string> cb)
        {
            string url = BuildUrl(path);
            LastRequestUrl = url;
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = TimeoutSeconds;
                req.SetRequestHeader("Accept", "application/json");
                yield return req.SendWebRequest();
                HandleResponse(req, cb);
            }
        }

        private void HandleResponse(UnityWebRequest req, Action<bool, string> cb)
        {
            string body = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;
            LastResponseCode = req.responseCode;
            LastError = req.error;
            // 以 HTTP 状态码为主：只要是 2xx 就视为成功，避免出现“202 但被 timeout 标为失败”的情况。
            bool ok = req.responseCode >= 200 && req.responseCode < 300;

            if (ok)
            {
                cb?.Invoke(true, body);
            }
            else
            {
                string msg = $"HTTP {(int)req.responseCode}; error={req.error}; body={body}";
                cb?.Invoke(false, msg);
            }
        }

        private string BuildUrl(string path)
        {
            string baseUrl = string.IsNullOrWhiteSpace(BaseUrl) ? "http://127.0.0.1:8000" : BaseUrl.TrimEnd('/');
            return $"{baseUrl}{path}";
        }
    }
}
