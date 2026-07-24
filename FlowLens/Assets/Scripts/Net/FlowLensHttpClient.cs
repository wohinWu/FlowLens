using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace FlowLens.Net
{
    /// <summary>
    /// FlowLens 后端 HTTP 客户端（UnityWebRequest）。
    /// 仅负责网络收发，JSON 解析交由调用方（Newtonsoft）。
    /// </summary>
    [Serializable]
    public class FlowLensHttpClient
    {
        public string BaseUrl = "http://127.0.0.1:8000";
        public long LastResponseCode { get; private set; }
        public string LastError { get; private set; }

        private const int TimeoutSeconds = 25;

        public IEnumerator HealthCheck(Action<bool, string> cb) => GetJson("/health", cb);

        public IEnumerator GeneratePoints(string json, Action<bool, string> cb) =>
            PostJson("/workspace/generate-points", json, cb);

        public IEnumerator GetJob(string jobId, Action<bool, string> cb)
        {
            if (string.IsNullOrWhiteSpace(jobId))
            {
                cb?.Invoke(false, "jobId is empty");
                yield break;
            }
            yield return GetJson("/agent/jobs/" + jobId.Trim(), cb);
        }

        public IEnumerator CreateSkill(string json, Action<bool, string> cb) =>
            PostJson("/agent/flowlens/skill", json, cb);

        public IEnumerator RegisterFolder(string json, Action<bool, string> cb) =>
            PostJson("/agent/flowlens/register", json, cb);

        public IEnumerator UnregisterFolder(string json, Action<bool, string> cb) =>
            PostJson("/agent/flowlens/unregister", json, cb);

        public IEnumerator ManualSighting(string json, Action<bool, string> cb) =>
            PostJson("/agent/manual-sighting", json, cb);

        public IEnumerator StartSession(string json, Action<bool, string> cb) =>
            PostJson("/start-session", json, cb);

        // ── 内部 ─────────────────────────────────────────────

        private IEnumerator PostJson(string path, string json, Action<bool, string> cb)
        {
            string url = BuildUrl(path);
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
            bool ok = req.responseCode >= 200 && req.responseCode < 300;
            if (ok) cb?.Invoke(true, body);
            else cb?.Invoke(false, $"HTTP {(int)req.responseCode}; error={req.error}; body={body}");
        }

        private string BuildUrl(string path)
        {
            string baseUrl = string.IsNullOrWhiteSpace(BaseUrl) ? "http://127.0.0.1:8000" : BaseUrl.TrimEnd('/');
            return $"{baseUrl}{path}";
        }
    }
}
