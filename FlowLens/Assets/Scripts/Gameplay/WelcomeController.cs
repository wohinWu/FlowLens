using System;
using System.Collections;
using System.Collections.Generic;
using FlowLens.Data;
using FlowLens.Manager;
using FlowLens.Net;
using FlowLens.UI;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlowLens.Gameplay
{
    /// <summary>
    /// 开始页流程控制器：欢迎 -> 今日目标 -> 生成候选观察点 -> 直接创建工作区并进入地图。
    /// 候选观察点以「鸟影」态出现在地图上，由用户在地图内编辑/绑定/确认（已取消独立 Review 页）。
    /// </summary>
    public class WelcomeController : MonoBehaviour
    {
        [Header("Welcome UI")]
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _subtitleText;
        [SerializeField] private TMP_Text _emptyHintText;
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _journalButton;

        [Header("Panels")]
        [SerializeField] private GoalInputPanel _goalPanel;

        [Header("Persistence")]
        [SerializeField] private string _customSaveDir = "";

        [Header("Backend")]
        [SerializeField] private bool _useBackend = true;
        [SerializeField] private string _backendBaseUrl = "http://127.0.0.1:8000";
        [SerializeField] private float _jobPollIntervalSeconds = 0.5f;
        [SerializeField] private int _maxJobPollCount = 30;

        private readonly FlowLensHttpClient _http = new FlowLensHttpClient();
        private bool _busy;
        private string _pendingName;
        private string _pendingGoal;

        private void Awake()
        {
            WorkspaceManager.Initialize(string.IsNullOrWhiteSpace(_customSaveDir) ? null : _customSaveDir);
            _http.BaseUrl = string.IsNullOrWhiteSpace(_backendBaseUrl) ? "http://127.0.0.1:8000" : _backendBaseUrl.Trim();

            if (_startButton != null) _startButton.onClick.AddListener(OnClickStart);
            if (_journalButton != null) _journalButton.onClick.AddListener(OnClickJournal);
        }

        private void Start()
        {
            if (_titleText != null) _titleText.text = UiStrings.WelcomeTitle;
            if (_subtitleText != null) _subtitleText.text = UiStrings.WelcomeSubtitle;
            if (_startButton != null) SetLabel(_startButton, UiStrings.BtnStartObservation);
            if (_journalButton != null) SetLabel(_journalButton, UiStrings.BtnOpenJournal);

            if (_emptyHintText != null)
            {
                var index = WorkspaceManager.Instance.ListWorkspaces();
                _emptyHintText.gameObject.SetActive(index == null || index.workspaces.Count == 0);
                _emptyHintText.text = UiStrings.WelcomeEmpty;
            }

            if (_goalPanel != null) _goalPanel.Hide();
        }

        private void OnDestroy()
        {
            if (_startButton != null) _startButton.onClick.RemoveListener(OnClickStart);
            if (_journalButton != null) _journalButton.onClick.RemoveListener(OnClickJournal);
        }

        private void OnClickStart()
        {
            if (_busy || _goalPanel == null) return;
            _goalPanel.OnSubmit = HandleGoalSubmit;
            _goalPanel.OnCancel = () => _goalPanel.Hide();
            _goalPanel.Show();
        }

        private void OnClickJournal()
        {
            SceneFlowManager.Instance.LoadJournalScene();
        }

        private void HandleGoalSubmit(string name, string goal)
        {
            if (_busy) return;
            if (string.IsNullOrWhiteSpace(goal))
            {
                Debug.LogWarning("[WelcomeController] goal cannot be empty.");
                return;
            }
            if (string.IsNullOrWhiteSpace(name)) name = goal;

            _pendingName = name;
            _pendingGoal = goal;
            StartCoroutine(GeneratePointsFlow(name, goal));
        }

        private IEnumerator GeneratePointsFlow(string name, string goal)
        {
            _busy = true;
            if (_goalPanel != null) _goalPanel.SetInteractable(false);

            List<(string, string)> candidates = null;

            if (_useBackend)
            {
                bool done = false;
                yield return RequestPoints(name, goal, result => { candidates = result; done = true; });
                if (!done) Debug.LogWarning("[WelcomeController] generate-points ended unexpectedly.");
            }

            candidates = NormalizeToThree(candidates, goal);

            if (_goalPanel != null) { _goalPanel.SetInteractable(true); _goalPanel.Hide(); }
            _busy = false;

            // 直接建图：候选点作为根的子节点（鸟影态），进入地图由用户编辑/确认。
            CreateWorkspaceFromCandidates(ToDrafts(candidates));
        }

        private IEnumerator RequestPoints(string name, string goal, Action<List<(string, string)>> callback)
        {
            string workspaceId = Guid.NewGuid().ToString();
            var requestDto = new GeneratePointsRequestDto
            {
                workspace_id = workspaceId,
                title = name,
                goal = goal,
                target_count_min = 3,
                target_count_max = 3,
                language = "zh-CN",
            };

            bool accepted = false;
            string body = string.Empty;
            yield return _http.GeneratePoints(JsonConvert.SerializeObject(requestDto), (ok, b) => { accepted = ok; body = b ?? string.Empty; });

            if (!accepted)
            {
                Debug.LogWarning($"[WelcomeController] generate-points failed: {body}");
                callback?.Invoke(null);
                yield break;
            }

            JobAcceptedDto acc = null;
            try { acc = JsonConvert.DeserializeObject<JobAcceptedDto>(body); }
            catch (Exception ex) { Debug.LogWarning("[WelcomeController] accepted parse failed: " + ex.Message); }

            if (acc == null || string.IsNullOrWhiteSpace(acc.job_id)) { callback?.Invoke(null); yield break; }

            for (int i = 0; i < _maxJobPollCount; i++)
            {
                bool qok = false; string qbody = string.Empty;
                yield return _http.GetJob(acc.job_id, (ok, b) => { qok = ok; qbody = b ?? string.Empty; });
                if (!qok) { callback?.Invoke(null); yield break; }

                JobStatusDto status = null;
                try { status = JsonConvert.DeserializeObject<JobStatusDto>(qbody); }
                catch { callback?.Invoke(null); yield break; }

                if (status == null) { callback?.Invoke(null); yield break; }

                if (string.Equals(status.status, "succeeded", StringComparison.OrdinalIgnoreCase))
                {
                    var list = new List<(string, string)>();
                    var subs = status.result != null ? status.result.suggested_subtasks : null;
                    if (subs != null)
                        foreach (var s in subs)
                        {
                            if (s == null || string.IsNullOrWhiteSpace(s.title)) continue;
                            string desc = string.IsNullOrWhiteSpace(s.rationale) ? s.description : $"{s.description}\n\n拆分理由：{s.rationale}";
                            list.Add((s.title, desc));
                        }
                    callback?.Invoke(list);
                    yield break;
                }

                if (string.Equals(status.status, "failed", StringComparison.OrdinalIgnoreCase))
                {
                    callback?.Invoke(null);
                    yield break;
                }

                yield return new WaitForSeconds(_jobPollIntervalSeconds);
            }

            Debug.LogWarning("[WelcomeController] generate-points timed out, using fallback.");
            callback?.Invoke(null);
        }

        private void CreateWorkspaceFromCandidates(List<WorkspaceMutationService.ChildDraft> drafts)
        {
            if (drafts == null || drafts.Count == 0)
            {
                Debug.LogWarning("[WelcomeController] no candidate points to build map.");
                return;
            }

            var state = WorkspaceManager.Instance.CreateNewWorkspace(_pendingName, _pendingGoal);
            var root = WorkspaceQueryService.GetRootNode(state);
            if (root != null)
                // childrenSuggested = true：初始候选点以「鸟影」态呈现，待用户确认
                WorkspaceMutationService.ExpandLeafNodeToChildren(
                    state, root.nodeId, drafts, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), childrenSuggested: true);

            WorkspaceManager.Instance.SetActiveWorkspace(state);
            WorkspaceManager.Instance.Save();

            SceneFlowManager.Instance.LoadMapScene();
        }

        private static List<(string, string)> NormalizeToThree(List<(string, string)> input, string goal)
        {
            var list = new List<(string, string)>();
            if (input != null)
                foreach (var it in input)
                {
                    if (list.Count >= 3) break;
                    if (string.IsNullOrWhiteSpace(it.Item1)) continue;
                    list.Add(it);
                }
            while (list.Count < 3)
            {
                int idx = list.Count + 1;
                list.Add(($"观察点 {idx}", $"围绕目标“{goal}”补充第 {idx} 个可执行观察点。"));
            }
            return list;
        }

        private static List<WorkspaceMutationService.ChildDraft> ToDrafts(List<(string, string)> list)
        {
            var drafts = new List<WorkspaceMutationService.ChildDraft>();
            if (list == null) return drafts;
            foreach (var it in list)
                drafts.Add(new WorkspaceMutationService.ChildDraft { title = it.Item1, description = it.Item2 });
            return drafts;
        }

        private static void SetLabel(Button button, string text)
        {
            var label = button.GetComponentInChildren<TMP_Text>();
            if (label != null) label.text = text;
        }
    }
}
