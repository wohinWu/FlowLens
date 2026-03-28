using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Journey 初始化弹窗（纯 UI 层）：
/// - 负责输入 name / goal 与按钮交互
/// - 通过回调把数据传递给外层流程控制器
/// - 不直接操作 Journey 数据，也不直接切场景
/// </summary>
public class JourneyInitPanelController : MonoBehaviour
{
    [Header("Panel Root")]
    [SerializeField] private GameObject _panelRoot;

    [Header("Inputs")]
    [SerializeField] private TMP_InputField _nameInput;
    [SerializeField] private TMP_InputField _goalInput;
    [SerializeField] private InputField _legacyNameInput;
    [SerializeField] private InputField _legacyGoalInput;

    [Header("Buttons")]
    [SerializeField] private Button _goButton;
    [SerializeField] private Button _cancelButton;

    public Action<string, string> OnSubmit;
    public Action OnCancel;

    private void Awake()
    {
        if (_goButton != null)
            _goButton.onClick.AddListener(OnClickGo);
        if (_cancelButton != null)
            _cancelButton.onClick.AddListener(OnClickCancel);
    }

    private void OnDestroy()
    {
        if (_goButton != null)
            _goButton.onClick.RemoveListener(OnClickGo);
        if (_cancelButton != null)
            _cancelButton.onClick.RemoveListener(OnClickCancel);
    }

    public void Show()
    {
        if (_panelRoot != null)
            _panelRoot.SetActive(true);
        else
            gameObject.SetActive(true);
    }

    public void Hide()
    {
        if (_panelRoot != null)
            _panelRoot.SetActive(false);
        else
            gameObject.SetActive(false);
    }

    public void SetInteractable(bool interactable)
    {
        if (_goButton != null)
            _goButton.interactable = interactable;
        if (_cancelButton != null)
            _cancelButton.interactable = interactable;

        if (_nameInput != null)
            _nameInput.interactable = interactable;
        if (_goalInput != null)
            _goalInput.interactable = interactable;
        if (_legacyNameInput != null)
            _legacyNameInput.interactable = interactable;
        if (_legacyGoalInput != null)
            _legacyGoalInput.interactable = interactable;
    }

    private void OnClickGo()
    {
        string name = GetNameInput().Trim();
        string goal = GetGoalInput().Trim();
        OnSubmit?.Invoke(name, goal);
    }

    private void OnClickCancel()
    {
        Hide();
        OnCancel?.Invoke();
    }

    private string GetNameInput()
    {
        if (_nameInput != null) return _nameInput.text ?? string.Empty;
        if (_legacyNameInput != null) return _legacyNameInput.text ?? string.Empty;
        return string.Empty;
    }

    private string GetGoalInput()
    {
        if (_goalInput != null) return _goalInput.text ?? string.Empty;
        if (_legacyGoalInput != null) return _legacyGoalInput.text ?? string.Empty;
        return string.Empty;
    }
}
