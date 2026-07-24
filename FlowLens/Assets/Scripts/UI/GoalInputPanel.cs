using System;
using FlowLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlowLens.Gameplay
{
    /// <summary>
    /// 今日目标输入面板（纯 UI 层）：收集观察命名与目标描述。
    /// 对应需求文档 §5.1.3（输入框1=命名，输入框2=描述）。
    /// </summary>
    public class GoalInputPanel : MonoBehaviour
    {
        [Header("Panel Root")]
        [SerializeField] private GameObject _panelRoot;

        [Header("Texts")]
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _helperText;

        [Header("Inputs")]
        [SerializeField] private TMP_InputField _nameInput;
        [SerializeField] private TMP_InputField _descInput;

        [Header("Buttons")]
        [SerializeField] private Button _createButton;
        [SerializeField] private Button _cancelButton;

        public Action<string, string> OnSubmit;
        public Action OnCancel;

        private void Awake()
        {
            if (_createButton != null) _createButton.onClick.AddListener(HandleCreate);
            if (_cancelButton != null) _cancelButton.onClick.AddListener(HandleCancel);
            ApplyStrings();
        }

        private void OnDestroy()
        {
            if (_createButton != null) _createButton.onClick.RemoveListener(HandleCreate);
            if (_cancelButton != null) _cancelButton.onClick.RemoveListener(HandleCancel);
        }

        private void ApplyStrings()
        {
            if (_titleText != null) _titleText.text = UiStrings.GoalTitle;
            if (_helperText != null) _helperText.text = UiStrings.GoalHelper;
            if (_nameInput != null && _nameInput.placeholder is TMP_Text np) np.text = UiStrings.GoalNamePlaceholder;
            if (_descInput != null && _descInput.placeholder is TMP_Text dp) dp.text = UiStrings.GoalDescPlaceholder;
            if (_createButton != null)
            {
                var label = _createButton.GetComponentInChildren<TMP_Text>();
                if (label != null) label.text = UiStrings.BtnCreateMap;
            }
        }

        public void Show()
        {
            ApplyStrings();
            SetActive(true);
        }

        public void Hide() => SetActive(false);

        public void SetInteractable(bool interactable)
        {
            if (_createButton != null) _createButton.interactable = interactable;
            if (_cancelButton != null) _cancelButton.interactable = interactable;
            if (_nameInput != null) _nameInput.interactable = interactable;
            if (_descInput != null) _descInput.interactable = interactable;
        }

        private void SetActive(bool active)
        {
            if (_panelRoot != null) { _panelRoot.SetActive(active); if (active) _panelRoot.transform.SetAsLastSibling(); }
            else gameObject.SetActive(active);
        }

        private void HandleCreate()
        {
            string name = _nameInput != null ? (_nameInput.text ?? string.Empty).Trim() : string.Empty;
            string desc = _descInput != null ? (_descInput.text ?? string.Empty).Trim() : string.Empty;
            OnSubmit?.Invoke(name, desc);
        }

        private void HandleCancel()
        {
            Hide();
            OnCancel?.Invoke();
        }
    }
}
