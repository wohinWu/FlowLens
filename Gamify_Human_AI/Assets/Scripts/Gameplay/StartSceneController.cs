using System;
using System.Collections.Generic;
using GamifyHumanAI.Data;
using UnityEngine;

public class StartSceneController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private JourneyInitPanelController _initPanel;

    [Header("Persistence")]
    [Tooltip("可选：覆盖 Journey 默认存档目录。留空则使用默认路径。")]
    [SerializeField] private string _customSaveDir = "";

    [Header("Initial Roles")]
    [SerializeField] private List<InitialRoleConfig> _initialRoles = new List<InitialRoleConfig>();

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
    }

    private void Start()
    {
        if (_initPanel != null)
            _initPanel.Hide();
    }

    public void OnClickStartJourney()
    {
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
        if (string.IsNullOrWhiteSpace(journeyName) || string.IsNullOrWhiteSpace(goal))
        {
            Debug.LogWarning("[StartSceneController] Journey name/goal cannot be empty.");
            return;
        }

        // 保持流程层与 UI 解耦：可在此处插入异步 FastAPI 调用后再落库。
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var roles = BuildInitialRoles(now);
        JourneyState state = JourneyFactory.CreateNewJourney(journeyName.Trim(), goal.Trim(), roles, now);

        JourneyManager.Instance.SetActiveJourney(state);
        JourneyManager.Instance.Save();

        SceneFlowManager.Instance.LoadMapScene();
    }

    private void HandleCancel()
    {
        if (_initPanel != null)
            _initPanel.Hide();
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
}