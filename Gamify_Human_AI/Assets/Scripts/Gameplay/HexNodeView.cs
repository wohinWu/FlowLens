using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 单个六边形节点视图：
/// - 负责展示标题/状态
/// - 转发点击与悬停事件
/// - 不直接读取或修改 Journey 数据
/// </summary>
public class HexNodeView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("UI")]
    [SerializeField] private Button _button;
    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private TMP_Text _statusText;
    [SerializeField] private Text _legacyTitleText;
    [SerializeField] private Text _legacyStatusText;

    private string _nodeId;
    private bool _hasBoundNode;

    public Action<string> OnNodeClicked;
    public Action<string> OnNodeHoverEnter;
    public Action<string> OnNodeHoverExit;

    private void Awake()
    {
        if (_button != null)
            _button.onClick.AddListener(HandleClick);
    }

    private void OnDestroy()
    {
        if (_button != null)
            _button.onClick.RemoveListener(HandleClick);
    }

    public void BindNode(string nodeId, string title, string statusLabel, bool interactable = true)
    {
        _nodeId = nodeId;
        _hasBoundNode = !string.IsNullOrWhiteSpace(nodeId);

        SetTitle(title);
        SetStatus(statusLabel);
        SetInteractable(interactable && _hasBoundNode);
        gameObject.SetActive(true);
    }

    public void SetEmpty(bool hideWhenEmpty)
    {
        _nodeId = null;
        _hasBoundNode = false;

        if (hideWhenEmpty)
        {
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);
        SetTitle("(empty)");
        SetStatus(string.Empty);
        SetInteractable(false);
    }

    public void SetInteractable(bool interactable)
    {
        if (_button != null)
            _button.interactable = interactable;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_hasBoundNode)
            OnNodeHoverEnter?.Invoke(_nodeId);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (_hasBoundNode)
            OnNodeHoverExit?.Invoke(_nodeId);
    }

    private void HandleClick()
    {
        if (_hasBoundNode)
            OnNodeClicked?.Invoke(_nodeId);
    }

    private void SetTitle(string value)
    {
        if (_titleText != null) _titleText.text = value ?? string.Empty;
        if (_legacyTitleText != null) _legacyTitleText.text = value ?? string.Empty;
    }

    private void SetStatus(string value)
    {
        if (_statusText != null) _statusText.text = value ?? string.Empty;
        if (_legacyStatusText != null) _legacyStatusText.text = value ?? string.Empty;
    }
}
