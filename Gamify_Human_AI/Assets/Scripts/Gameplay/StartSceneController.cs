using System;
using System.Collections;
using System.Collections.Generic;
using GamifyHumanAI.Data;
using GamifyHumanAI.Net;
using Newtonsoft.Json;
using UnityEngine;

public class StartSceneController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private JourneyInitPanelController _initPanel;

    [Header("Persistence")]
    [Tooltip("可选：覆盖 Journey 默认存档目录。留空则使用默认路径。")]
    [SerializeField] private string _customSaveDir = "";

    [Header("Backend")]
    [SerializeField] private bool _useTaskDecompositionBackend = true;
    [SerializeField] private string _backendBaseUrl = "http://127.0.0.1:8000";
    [SerializeField] private float _jobPollIntervalSeconds = 0.5f;
    [SerializeField] private int _maxJobPollCount = 20;

    [Header("Initial Roles")]
    [SerializeField] private List<InitialRoleConfig> _initialRoles = new List<InitialRoleConfig>();

    private readonly PythonHttpClient _httpClient = new PythonHttpClient();
    private bool _isCreatingJourney;

    [Serializable]
    private class InitialRoleConfig
    {
        public string roleId = "";
        public string name = "New Role";
        public string avatarKey = "avatar_default";
        public string windowId = "win-default";
        public string titleHint = "Agent Window";
        public string urlHint = "";
    }

    private void Awake()
    {
        JourneyManager.Initialize(string.IsNullOrWhiteSpace(_customSaveDir) ? null : _customSaveDir);
        _httpClient.BaseUrl = string.IsNullOrWhiteSpace(_backendBaseUrl) ? "http://127.0.0.1:8000" : _backendBaseUrl.Trim();
    }

    private void Start()
    {
        if (_initPanel != null)
        {
            _initPanel.Hide();
            _initPanel.SetInteractable(true);
        }
    }

    public void OnClickStartJourney()
    {
        if (_isCreatingJourney)
            return;

        if (_initPanel == null)
        {
            Debug.LogError("[StartSceneController] JourneyInitPanelController is not assigned.");
            return;
        }

        _initPanel.OnSubmit = HandleSubmit;
        _initPanel.OnCancel = HandleCancel;
        _initPanel.Show();
    }

    private void HandleSubmit(string journeyName, string goal)
    {
        if (_isCreatingJourney)
            return;

        if (string.IsNullOrWhiteSpace(journeyName) || string.IsNullOrWhiteSpace(goal))
        {
            Debug.LogWarning("[StartSceneController] Journey name/goal cannot be empty.");
            return;
        }

        StartCoroutine(CreateJourneyFlow(journeyName.Trim(), goal.Trim()));
    }

    private void HandleCancel()
    {
        if (_isCreatingJourney)
            return;

        if (_initPanel != null)
            _initPanel.Hide();
    }

    private IEnumerator CreateJourneyFlow(string journeyName, string goal)
    {
        _isCreatingJourney = true;
        if (_initPanel != null)
            _initPanel.SetInteractable(false);

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var roles = BuildInitialRoles(now);
        JourneyState state = JourneyFactory.CreateNewJourney(journeyName, goal, roles, now);

        var rootNode = JourneyQueryService.GetRootNode(state);
        List<DecomposedSubtask> subtasks = null;

        if (_useTaskDecompositionBackend && rootNode != null)
        {
            bool finished = false;
            yield return RequestTaskDecomposition(
                state,
                rootNode,
                journeyName,
                goal,
                roles,
                result =>
                {
                    subtasks = result;
                    finished = true;
                });

            if (!finished)
                Debug.LogWarning("[StartSceneController] Task decomposition request ended unexpectedly.");
        }

        subtasks = NormalizeToThreeSubtasks(subtasks, goal);
        var childDrafts = new List<JourneyMutationService.ChildDraft>(subtasks.Count);
        for (int i = 0; i < subtasks.Count; i++)
        {
            var item = subtasks[i];
            string description = string.IsNullOrWhiteSpace(item.rationale)
                ? item.description
                : $"{item.description}\n\n拆分理由：{item.rationale}";

            childDrafts.Add(new JourneyMutationService.ChildDraft
            {
                title = item.title,
                description = description
            });
        }

        long nodeNow = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var addedChildren = JourneyMutationService.ExpandLeafNodeToChildren(
            state,
            rootNode.nodeId,
            childDrafts,
            nodeNow);
        if (addedChildren.Count != childDrafts.Count)
        {
            Debug.LogWarning($"[StartSceneController] Root split added {addedChildren.Count}/{childDrafts.Count} children.");
        }

        JourneyManager.Instance.SetActiveJourney(state);
        JourneyManager.Instance.Save();

        if (_initPanel != null)
        {
            _initPanel.Hide();
            _initPanel.SetInteractable(true);
        }

        _isCreatingJourney = false;
        SceneFlowManager.Instance.LoadMapScene();
    }

    private IEnumerator RequestTaskDecomposition(
        JourneyState state,
        RoadmapNode rootNode,
        string journeyName,
        string goal,
        List<Role> roles,
        Action<List<DecomposedSubtask>> callback)
    {
        var request = new TaskDecompositionJobRequestDto
        {
            request_id = $"req_task_decomposition_{Guid.NewGuid().ToString("N").Substring(0, 10)}",
            journey_id = state.journeyId,
            parent_node_id = rootNode.nodeId,
            context = new TaskDecompositionContextDto
            {
                journey_name = journeyName,
                journey_goal = goal,
                parent_node_title = rootNode.title,
                parent_node_description = rootNode.description ?? string.Empty,
                existing_sibling_titles = new List<string>(),
                available_roles = BuildAvailableRoles(roles),
            },
            user_input = new TaskDecompositionUserInputDto
            {
                raw_description = goal,
            },
            constraints = new TaskDecompositionConstraintsDto
            {
                target_subtask_count_min = 3,
                target_subtask_count_max = 3,
                language = "zh-CN",
            }
        };

        string requestJson = JsonConvert.SerializeObject(request);
        bool accepted = false;
        string acceptedBody = string.Empty;

        yield return _httpClient.PostTaskDecompositionJob(requestJson, (ok, body) =>
        {
            accepted = ok;
            acceptedBody = body ?? string.Empty;
        });

        if (!accepted)
        {
            Debug.LogWarning($"[StartSceneController] Task decomposition job create failed: {acceptedBody}");
            callback?.Invoke(null);
            yield break;
        }

        TaskJobAcceptedResponseDto acceptedResponse = null;
        try
        {
            acceptedResponse = JsonConvert.DeserializeObject<TaskJobAcceptedResponseDto>(acceptedBody);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[StartSceneController] Task decomposition accepted response parse failed: {ex.Message}");
        }

        if (acceptedResponse == null || string.IsNullOrWhiteSpace(acceptedResponse.job_id))
        {
            callback?.Invoke(null);
            yield break;
        }

        for (int i = 0; i < _maxJobPollCount; i++)
        {
            bool queryOk = false;
            string queryBody = string.Empty;

            yield return _httpClient.GetAgentJob(acceptedResponse.job_id, (ok, body) =>
            {
                queryOk = ok;
                queryBody = body ?? string.Empty;
            });

            if (!queryOk)
            {
                Debug.LogWarning($"[StartSceneController] Task decomposition job query failed: {queryBody}");
                callback?.Invoke(null);
                yield break;
            }

            TaskJobStatusResponseDto status = null;
            try
            {
                status = JsonConvert.DeserializeObject<TaskJobStatusResponseDto>(queryBody);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[StartSceneController] Task decomposition status parse failed: {ex.Message}");
                callback?.Invoke(null);
                yield break;
            }

            if (status == null)
            {
                callback?.Invoke(null);
                yield break;
            }

            if (string.Equals(status.status, "succeeded", StringComparison.OrdinalIgnoreCase))
            {
                var items = status.result != null ? status.result.suggested_subtasks : null;
                callback?.Invoke(items);
                yield break;
            }

            if (string.Equals(status.status, "failed", StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning("[StartSceneController] Task decomposition job failed.");
                callback?.Invoke(null);
                yield break;
            }

            yield return new WaitForSeconds(_jobPollIntervalSeconds);
        }

        Debug.LogWarning("[StartSceneController] Task decomposition job timed out, using fallback subtasks.");
        callback?.Invoke(null);
    }

    private List<Role> BuildInitialRoles(long nowUnixSeconds)
    {
        var roles = new List<Role>();
        for (int i = 0; i < _initialRoles.Count; i++)
        {
            var cfg = _initialRoles[i];
            if (cfg == null) continue;

            string roleId = string.IsNullOrWhiteSpace(cfg.roleId)
                ? Guid.NewGuid().ToString()
                : cfg.roleId.Trim();

            roles.Add(new Role
            {
                roleId = roleId,
                name = string.IsNullOrWhiteSpace(cfg.name) ? $"Role-{i + 1}" : cfg.name.Trim(),
                avatarKey = string.IsNullOrWhiteSpace(cfg.avatarKey) ? "avatar_default" : cfg.avatarKey.Trim(),
                windowBinding = new WindowBinding
                {
                    windowId = string.IsNullOrWhiteSpace(cfg.windowId) ? $"win-{i + 1}" : cfg.windowId.Trim(),
                    titleHint = string.IsNullOrWhiteSpace(cfg.titleHint) ? "Agent Window" : cfg.titleHint.Trim(),
                    urlHint = string.IsNullOrWhiteSpace(cfg.urlHint) ? null : cfg.urlHint.Trim(),
                },
                roleState = RoleState.Idle,
                currentNodeId = null,
                spawnedInWalkingScene = false,
                lastUpdateAt = nowUnixSeconds,
            });
        }

        return roles;
    }

    private List<AvailableRoleDto> BuildAvailableRoles(List<Role> roles)
    {
        var availableRoles = new List<AvailableRoleDto>();
        if (roles == null) return availableRoles;

        for (int i = 0; i < roles.Count; i++)
        {
            var role = roles[i];
            if (role == null || string.IsNullOrWhiteSpace(role.roleId)) continue;

            availableRoles.Add(new AvailableRoleDto
            {
                role_id = role.roleId,
                name = string.IsNullOrWhiteSpace(role.name) ? $"Role-{i + 1}" : role.name,
            });
        }

        return availableRoles;
    }

    private List<DecomposedSubtask> NormalizeToThreeSubtasks(List<DecomposedSubtask> subtasks, string goal)
    {
        var normalized = new List<DecomposedSubtask>();
        if (subtasks != null)
        {
            for (int i = 0; i < subtasks.Count && normalized.Count < 3; i++)
            {
                var item = subtasks[i];
                if (item == null) continue;
                if (string.IsNullOrWhiteSpace(item.title) || string.IsNullOrWhiteSpace(item.description)) continue;
                normalized.Add(item);
            }
        }

        while (normalized.Count < 3)
        {
            int index = normalized.Count + 1;
            normalized.Add(new DecomposedSubtask
            {
                title = $"子任务 {index}",
                description = $"围绕目标“{goal}”补充第 {index} 个可执行子任务。",
                rationale = "后端拆分结果不足 3 项，使用本地兜底任务补齐。",
            });
        }

        return normalized;
    }

    [Serializable]
    private class AvailableRoleDto
    {
        public string role_id;
        public string name;
    }

    [Serializable]
    private class TaskDecompositionContextDto
    {
        public string journey_name;
        public string journey_goal;
        public string parent_node_title;
        public string parent_node_description;
        public List<string> existing_sibling_titles;
        public List<AvailableRoleDto> available_roles;
    }

    [Serializable]
    private class TaskDecompositionUserInputDto
    {
        public string raw_description;
    }

    [Serializable]
    private class TaskDecompositionConstraintsDto
    {
        public int target_subtask_count_min;
        public int target_subtask_count_max;
        public string language;
    }

    [Serializable]
    private class TaskDecompositionJobRequestDto
    {
        public string request_id;
        public string journey_id;
        public string parent_node_id;
        public TaskDecompositionContextDto context;
        public TaskDecompositionUserInputDto user_input;
        public TaskDecompositionConstraintsDto constraints;
    }

    [Serializable]
    private class TaskJobAcceptedResponseDto
    {
        public string job_id;
        public string job_type;
        public string status;
        public long created_at;
    }

    [Serializable]
    private class DecomposedSubtask
    {
        public string title;
        public string description;
        public string rationale;
    }

    [Serializable]
    private class TaskDecompositionResultDto
    {
        public string parent_node_id;
        public List<DecomposedSubtask> suggested_subtasks;
    }

    [Serializable]
    private class TaskJobStatusResponseDto
    {
        public string job_id;
        public string job_type;
        public string status;
        public long created_at;
        public long updated_at;
        public TaskDecompositionResultDto result;
    }
}