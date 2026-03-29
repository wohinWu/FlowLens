using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 单个角色视图（仅负责展示/交互）：
/// - 展示 role、node、状态
/// - Hover 时显示工作气泡
/// - 完成待收获时持续显示收获气泡
/// </summary>
public class RoleActorView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public enum VisualState
    {
        Working,
        FinishedWaitingClaim
    }

    [Header("Labels")]
    [SerializeField] private TMP_Text _roleNameText;
    [SerializeField] private TMP_Text _taskTitleText;
    [SerializeField] private TMP_Text _statusText;
    [SerializeField] private Text _legacyRoleNameText;
    [SerializeField] private Text _legacyTaskTitleText;
    [SerializeField] private Text _legacyStatusText;

    [Header("Bubble")]
    [SerializeField] private RoleBubbleController _bubble;

    public event Action<string> OnClaimRequested;

    public string RoleId => _roleId;
    public string NodeId => _nodeId;

    private string _roleId;
    private string _nodeId;
    private string _taskTitle;
    private string _taskStatus;
    private VisualState _visualState = VisualState.Working;
    private bool _hovering;

    private void Awake()
    {
        if (_bubble != null)
            _bubble.OnClaimClicked += HandleClaimClicked;
    }

    private void OnDestroy()
    {
        if (_bubble != null)
            _bubble.OnClaimClicked -= HandleClaimClicked;
    }

    public void Bind(
        string roleId,
        string nodeId,
        string roleName,
        string taskTitle,
        string taskStatus,
        VisualState visualState)
    {
        _roleId = roleId;
        _nodeId = nodeId;
        _taskTitle = taskTitle ?? string.Empty;
        _taskStatus = taskStatus ?? string.Empty;
        _visualState = visualState;

        SetText(_roleNameText, _legacyRoleNameText, roleName);
        SetText(_taskTitleText, _legacyTaskTitleText, _taskTitle);
        SetText(_statusText, _legacyStatusText, BuildStatusLabel());
        RefreshBubble();
    }

    public void SetVisualState(VisualState state, string taskStatus = null)
    {
        _visualState = state;
        if (!string.IsNullOrWhiteSpace(taskStatus))
            _taskStatus = taskStatus;
        SetText(_statusText, _legacyStatusText, BuildStatusLabel());
        RefreshBubble();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _hovering = true;
        RefreshBubble();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _hovering = false;
        RefreshBubble();
    }

    private void RefreshBubble()
    {
        if (_bubble == null)
            return;

        if (_visualState == VisualState.FinishedWaitingClaim)
        {
            _bubble.ShowClaimable("任务完成，可收获", "收获");
            return;
        }

        if (_hovering)
        {
            _bubble.ShowWorking($"任务：{_taskTitle}\n状态：{_taskStatus}");
            return;
        }

        _bubble.Hide();
    }

    private string BuildStatusLabel()
    {
        return _visualState == VisualState.FinishedWaitingClaim
            ? "状态：FinishedWaitingClaim"
            : $"状态：{_taskStatus}";
    }

    private void HandleClaimClicked()
    {
        if (!string.IsNullOrWhiteSpace(_roleId))
            OnClaimRequested?.Invoke(_roleId);
    }

    private static void SetText(TMP_Text tmp, Text legacy, string value)
    {
        string v = value ?? string.Empty;
        if (tmp != null) tmp.text = v;
        if (legacy != null) legacy.text = v;
    }
}
