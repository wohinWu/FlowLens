using System;
using GamifyHumanAI.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 节点详情弹窗控制器（纯展示层）：
/// - 负责打开/关闭弹窗
/// - 负责绑定节点展示信息
/// - 不直接修改 JourneyState
/// </summary>
public class NodeDetailPanelController : MonoBehaviour
{
    [Header("Panel Root")]
    [SerializeField] private GameObject _panelRoot;

    [Header("Basic Fields")]
    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private TMP_Text _descriptionText;
    [SerializeField] private TMP_Text _statusText;
    [SerializeField] private Text _legacyTitleText;
    [SerializeField] private Text _legacyDescriptionText;
    [SerializeField] private Text _legacyStatusText;

    [Header("Leaf-only Role Info")]
    [SerializeField] private GameObject _roleInfoRoot;
    [SerializeField] private TMP_Text _roleInfoText;
    [SerializeField] private Text _legacyRoleInfoText;

    [Header("Buttons")]
    [SerializeField] private Button _editButton;
    [SerializeField] private Button _roleButton;
    [SerializeField] private Button _deleteButton;
    [SerializeField] private Button _expandButton;
    [SerializeField] private Button _closeButton;

    public Action<string> OnEditRequested;
    public Action<string> OnRoleRequested;
    public Action<string> OnDeleteRequested;
    public Action<string> OnExpandRequested;
    public Action OnCloseRequested;

    private string _currentNodeId;

    private void Awake()
    {
        if (_editButton != null) _editButton.onClick.AddListener(HandleEdit);
        if (_roleButton != null) _roleButton.onClick.AddListener(HandleRole);
        if (_deleteButton != null) _deleteButton.onClick.AddListener(HandleDelete);
        if (_expandButton != null) _expandButton.onClick.AddListener(HandleExpand);
        if (_closeButton != null) _closeButton.onClick.AddListener(HandleClose);
    }

    private void OnDestroy()
    {
        if (_editButton != null) _editButton.onClick.RemoveListener(HandleEdit);
        if (_roleButton != null) _roleButton.onClick.RemoveListener(HandleRole);
        if (_deleteButton != null) _deleteButton.onClick.RemoveListener(HandleDelete);
        if (_expandButton != null) _expandButton.onClick.RemoveListener(HandleExpand);
        if (_closeButton != null) _closeButton.onClick.RemoveListener(HandleClose);
    }

    public void ShowNode(JourneyState state, RoadmapNode node)
    {
        if (node == null)
            return;

        _currentNodeId = node.nodeId;

        SetText(_titleText, _legacyTitleText, node.title);
        SetText(_descriptionText, _legacyDescriptionText, string.IsNullOrWhiteSpace(node.description) ? "(no description)" : node.description);
        SetText(_statusText, _legacyStatusText, node.status.ToString());

        bool isLeaf = node.isLeaf;
        bool hasRole = !string.IsNullOrWhiteSpace(node.assignedRoleId);
        var role = hasRole ? JourneyQueryService.GetRoleById(state, node.assignedRoleId) : null;

        if (_roleInfoRoot != null)
            _roleInfoRoot.SetActive(isLeaf);

        string roleInfo = "Unassigned";
        if (isLeaf && role != null)
            roleInfo = $"{role.name} ({role.roleId})";
        else if (isLeaf && hasRole)
            roleInfo = $"AssignedRoleId: {node.assignedRoleId}";

        SetText(_roleInfoText, _legacyRoleInfoText, roleInfo);

        if (_editButton != null) _editButton.gameObject.SetActive(isLeaf);
        if (_roleButton != null) _roleButton.gameObject.SetActive(isLeaf);
        if (_deleteButton != null) _deleteButton.gameObject.SetActive(isLeaf);
        if (_expandButton != null) _expandButton.gameObject.SetActive(isLeaf);

        Show();
    }

    public void Show()
    {
        if (_panelRoot != null)
        {
            _panelRoot.SetActive(true);
            _panelRoot.transform.SetAsLastSibling();
        }
        else
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }
    }

    public void Hide()
    {
        if (_panelRoot != null) _panelRoot.SetActive(false);
        else gameObject.SetActive(false);
    }

    private void HandleEdit()
    {
        if (!string.IsNullOrWhiteSpace(_currentNodeId))
            OnEditRequested?.Invoke(_currentNodeId);
    }

    private void HandleDelete()
    {
        if (!string.IsNullOrWhiteSpace(_currentNodeId))
            OnDeleteRequested?.Invoke(_currentNodeId);
    }

    private void HandleRole()
    {
        if (!string.IsNullOrWhiteSpace(_currentNodeId))
            OnRoleRequested?.Invoke(_currentNodeId);
    }

    private void HandleExpand()
    {
        if (!string.IsNullOrWhiteSpace(_currentNodeId))
            OnExpandRequested?.Invoke(_currentNodeId);
    }

    private void HandleClose()
    {
        Hide();
        OnCloseRequested?.Invoke();
    }

    private static void SetText(TMP_Text tmp, Text legacy, string value)
    {
        string text = value ?? string.Empty;
        if (tmp != null) tmp.text = text;
        if (legacy != null) legacy.text = text;
    }
}
