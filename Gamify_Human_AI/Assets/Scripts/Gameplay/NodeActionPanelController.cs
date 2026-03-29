using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 节点操作弹窗（Edit / Role / Expand / Delete 共用）：
/// - 仅负责展示与收集输入
/// - 通过回调把操作参数传递给流程层
/// - 不直接修改 Journey 数据
/// </summary>
public class NodeActionPanelController : MonoBehaviour
{
    [Header("Panel Root")]
    [SerializeField] private GameObject _panelRoot;

    [Header("Texts")]
    [SerializeField] private TMP_Text _headerText;
    [SerializeField] private TMP_Text _messageText;
    [SerializeField] private Text _legacyHeaderText;
    [SerializeField] private Text _legacyMessageText;

    [Header("Inputs Root")]
    [SerializeField] private GameObject _nameRowRoot;
    [SerializeField] private GameObject _descriptionRowRoot;
    [SerializeField] private GameObject _urlRowRoot;

    [Header("Inputs")]
    [SerializeField] private TMP_InputField _nameInput;
    [SerializeField] private TMP_InputField _descriptionInput;
    [SerializeField] private TMP_InputField _urlInput;
    [SerializeField] private InputField _legacyNameInput;
    [SerializeField] private InputField _legacyDescriptionInput;
    [SerializeField] private InputField _legacyUrlInput;

    [Header("Buttons")]
    [SerializeField] private Button _saveButton;
    [SerializeField] private Button _cancelButton;

    public Action<string, string, string, string> OnEditSubmit;
    public Action<string, string, string> OnRoleSubmit;
    public Action<string, string> OnExpandSubmit;
    public Action<string> OnDeleteConfirm;
    public Action OnCancel;

    private enum PanelMode
    {
        None,
        Edit,
        Role,
        Expand,
        Delete
    }

    private PanelMode _mode = PanelMode.None;
    private string _currentNodeId;

    private void Awake()
    {
        if (_saveButton != null) _saveButton.onClick.AddListener(HandleSave);
        if (_cancelButton != null) _cancelButton.onClick.AddListener(HandleCancel);
    }

    private void OnDestroy()
    {
        if (_saveButton != null) _saveButton.onClick.RemoveListener(HandleSave);
        if (_cancelButton != null) _cancelButton.onClick.RemoveListener(HandleCancel);
    }

    public void ShowEdit(string nodeId, string title, string description, string defaultUrl)
    {
        _mode = PanelMode.Edit;
        _currentNodeId = nodeId;

        SetText(_headerText, _legacyHeaderText, "Edit Task");
        SetText(_messageText, _legacyMessageText, "修改任务名称与内容。");
        SetRowsVisible(nameVisible: true, descriptionVisible: true, urlVisible: false);

        SetInputValue(_nameInput, _legacyNameInput, title);
        SetInputValue(_descriptionInput, _legacyDescriptionInput, description);
        SetInputValue(_urlInput, _legacyUrlInput, string.Empty);

        Show();
    }

    public void ShowRoleBinding(string nodeId, string defaultRoleId, string defaultUrl)
    {
        _mode = PanelMode.Role;
        _currentNodeId = nodeId;

        SetText(_headerText, _legacyHeaderText, "Bind Role");
        SetText(_messageText, _legacyMessageText, "绑定 role_id 与外部聊天 URL。保存后会通过 Playwright 新开标签页。");
        SetRowsVisible(nameVisible: true, descriptionVisible: false, urlVisible: true);

        SetInputValue(_nameInput, _legacyNameInput, defaultRoleId);
        SetInputValue(_descriptionInput, _legacyDescriptionInput, string.Empty);
        SetInputValue(_urlInput, _legacyUrlInput, defaultUrl);

        Show();
    }

    public void ShowExpand(string nodeId, string currentDescription)
    {
        _mode = PanelMode.Expand;
        _currentNodeId = nodeId;

        SetText(_headerText, _legacyHeaderText, "Expand Task");
        SetText(_messageText, _legacyMessageText, "请输入拆分提示，将当前任务进一步分解为子任务。");
        SetRowsVisible(nameVisible: false, descriptionVisible: true, urlVisible: false);

        SetInputValue(_descriptionInput, _legacyDescriptionInput, currentDescription);
        SetInputValue(_nameInput, _legacyNameInput, string.Empty);
        SetInputValue(_urlInput, _legacyUrlInput, string.Empty);

        Show();
    }

    public void ShowDeleteConfirm(string nodeId, string nodeTitle)
    {
        _mode = PanelMode.Delete;
        _currentNodeId = nodeId;

        SetText(_headerText, _legacyHeaderText, "Delete Task");
        SetText(_messageText, _legacyMessageText, $"确认删除任务：{nodeTitle} ?\n该操作不可撤销。");
        SetRowsVisible(nameVisible: false, descriptionVisible: false, urlVisible: false);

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

    public void SetInteractable(bool interactable)
    {
        if (_saveButton != null) _saveButton.interactable = interactable;
        if (_cancelButton != null) _cancelButton.interactable = interactable;
        if (_nameInput != null) _nameInput.interactable = interactable;
        if (_descriptionInput != null) _descriptionInput.interactable = interactable;
        if (_urlInput != null) _urlInput.interactable = interactable;
        if (_legacyNameInput != null) _legacyNameInput.interactable = interactable;
        if (_legacyDescriptionInput != null) _legacyDescriptionInput.interactable = interactable;
        if (_legacyUrlInput != null) _legacyUrlInput.interactable = interactable;
    }

    private void HandleSave()
    {
        switch (_mode)
        {
            case PanelMode.Edit:
                OnEditSubmit?.Invoke(
                    _currentNodeId,
                    GetInputValue(_nameInput, _legacyNameInput).Trim(),
                    GetInputValue(_descriptionInput, _legacyDescriptionInput).Trim(),
                    GetInputValue(_urlInput, _legacyUrlInput).Trim());
                break;
            case PanelMode.Role:
                OnRoleSubmit?.Invoke(
                    _currentNodeId,
                    GetInputValue(_nameInput, _legacyNameInput).Trim(),
                    GetInputValue(_urlInput, _legacyUrlInput).Trim());
                break;
            case PanelMode.Expand:
                OnExpandSubmit?.Invoke(
                    _currentNodeId,
                    GetInputValue(_descriptionInput, _legacyDescriptionInput).Trim());
                break;
            case PanelMode.Delete:
                OnDeleteConfirm?.Invoke(_currentNodeId);
                break;
        }
    }

    private void HandleCancel()
    {
        Hide();
        OnCancel?.Invoke();
    }

    private void SetRowsVisible(bool nameVisible, bool descriptionVisible, bool urlVisible)
    {
        if (_nameRowRoot != null) _nameRowRoot.SetActive(nameVisible);
        if (_descriptionRowRoot != null) _descriptionRowRoot.SetActive(descriptionVisible);
        if (_urlRowRoot != null) _urlRowRoot.SetActive(urlVisible);
    }

    private static string GetInputValue(TMP_InputField tmp, InputField legacy)
    {
        if (tmp != null) return tmp.text ?? string.Empty;
        if (legacy != null) return legacy.text ?? string.Empty;
        return string.Empty;
    }

    private static void SetInputValue(TMP_InputField tmp, InputField legacy, string value)
    {
        string v = value ?? string.Empty;
        if (tmp != null) tmp.text = v;
        if (legacy != null) legacy.text = v;
    }

    private static void SetText(TMP_Text tmp, Text legacy, string value)
    {
        string v = value ?? string.Empty;
        if (tmp != null) tmp.text = v;
        if (legacy != null) legacy.text = v;
    }
}
