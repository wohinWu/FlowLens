using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 单个角色头顶气泡：
/// - Working: 仅展示文本
/// - FinishedWaitingClaim: 展示“可收获”文本 + 按钮
/// </summary>
public class RoleBubbleController : MonoBehaviour
{
    [Header("Root")]
    [SerializeField] private GameObject _bubbleRoot;

    [Header("Message")]
    [SerializeField] private TMP_Text _messageText;
    [SerializeField] private Text _legacyMessageText;

    [Header("Claim")]
    [SerializeField] private GameObject _claimButtonRoot;
    [SerializeField] private Button _claimButton;
    [SerializeField] private TMP_Text _claimButtonText;
    [SerializeField] private Text _legacyClaimButtonText;

    public event Action OnClaimClicked;

    private void Awake()
    {
        if (_claimButton != null)
            _claimButton.onClick.AddListener(HandleClaimClicked);
    }

    private void OnDestroy()
    {
        if (_claimButton != null)
            _claimButton.onClick.RemoveListener(HandleClaimClicked);
    }

    public void ShowWorking(string message)
    {
        SetMessage(message);
        if (_claimButtonRoot != null) _claimButtonRoot.SetActive(false);
        ShowBubble();
    }

    public void ShowClaimable(string message, string buttonLabel = "收获")
    {
        SetMessage(message);
        if (_claimButtonRoot != null) _claimButtonRoot.SetActive(true);
        SetText(_claimButtonText, _legacyClaimButtonText, buttonLabel);
        ShowBubble();
    }

    public void Hide()
    {
        if (_bubbleRoot != null) _bubbleRoot.SetActive(false);
        else gameObject.SetActive(false);
    }

    private void ShowBubble()
    {
        if (_bubbleRoot != null)
        {
            _bubbleRoot.SetActive(true);
            _bubbleRoot.transform.SetAsLastSibling();
        }
        else
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }
    }

    private void HandleClaimClicked()
    {
        OnClaimClicked?.Invoke();
    }

    private void SetMessage(string message)
    {
        SetText(_messageText, _legacyMessageText, message);
    }

    private static void SetText(TMP_Text tmp, Text legacy, string value)
    {
        string v = value ?? string.Empty;
        if (tmp != null) tmp.text = v;
        if (legacy != null) legacy.text = v;
    }
}
