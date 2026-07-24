using System;
using FlowLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlowLens.Gameplay
{
    /// <summary>
    /// 观察点操作弹窗（Edit / Rename / Expand / Delete 共用）。
    /// 仅收集输入并回调，不直接修改数据。
    /// </summary>
    public class NodeActionPanel : MonoBehaviour
    {
        [Header("Panel Root")]
        [SerializeField] private GameObject _panelRoot;

        [Header("Texts")]
        [SerializeField] private TMP_Text _headerText;
        [SerializeField] private TMP_Text _messageText;

        [Header("Rows")]
        [SerializeField] private GameObject _nameRow;
        [SerializeField] private GameObject _descRow;

        [Header("Inputs")]
        [SerializeField] private TMP_InputField _nameInput;
        [SerializeField] private TMP_InputField _descInput;

        [Header("Buttons")]
        [SerializeField] private Button _saveButton;
        [SerializeField] private Button _cancelButton;

        public Action<string, string, string> OnEditSubmit;   // nodeId, title, desc
        public Action<string, string> OnRenameSubmit;          // nodeId, title
        public Action<string, string> OnExpandSubmit;          // nodeId, rawDescription
        public Action<string> OnDeleteConfirm;                 // nodeId
        public Action OnCancel;

        private enum Mode { None, Edit, Rename, Expand, Delete }
        private Mode _mode = Mode.None;
        private string _nodeId;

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

        public void ShowEdit(string nodeId, string title, string description)
        {
            _mode = Mode.Edit; _nodeId = nodeId;
            SetHeader("Edit", "修改观察点的标题与内容。");
            SetRows(true, true);
            SetInput(_nameInput, title);
            SetInput(_descInput, description);
            Show();
        }

        public void ShowRename(string nodeId, string title)
        {
            _mode = Mode.Rename; _nodeId = nodeId;
            SetHeader("Rename", "修改观察点标题。");
            SetRows(true, false);
            SetInput(_nameInput, title);
            Show();
        }

        public void ShowExpand(string nodeId, string currentDescription)
        {
            _mode = Mode.Expand; _nodeId = nodeId;
            SetHeader("Expand", "输入拆分提示，把这个观察点进一步分解为子观察点。");
            SetRows(false, true);
            SetInput(_descInput, currentDescription);
            Show();
        }

        public void ShowDelete(string nodeId, string title)
        {
            _mode = Mode.Delete; _nodeId = nodeId;
            SetHeader("Delete", $"确认删除观察点：{title}？\n该操作不可撤销。");
            SetRows(false, false);
            Show();
        }

        public void Show()
        {
            if (_panelRoot != null) { _panelRoot.SetActive(true); _panelRoot.transform.SetAsLastSibling(); }
            else { gameObject.SetActive(true); transform.SetAsLastSibling(); }
        }

        public void Hide()
        {
            if (_panelRoot != null) _panelRoot.SetActive(false);
            else gameObject.SetActive(false);
        }

        public void SetInteractable(bool v)
        {
            if (_saveButton != null) _saveButton.interactable = v;
            if (_cancelButton != null) _cancelButton.interactable = v;
            if (_nameInput != null) _nameInput.interactable = v;
            if (_descInput != null) _descInput.interactable = v;
        }

        private void HandleSave()
        {
            string title = _nameInput != null ? (_nameInput.text ?? string.Empty).Trim() : string.Empty;
            string desc = _descInput != null ? (_descInput.text ?? string.Empty).Trim() : string.Empty;
            switch (_mode)
            {
                case Mode.Edit: OnEditSubmit?.Invoke(_nodeId, title, desc); break;
                case Mode.Rename: OnRenameSubmit?.Invoke(_nodeId, title); break;
                case Mode.Expand: OnExpandSubmit?.Invoke(_nodeId, desc); break;
                case Mode.Delete: OnDeleteConfirm?.Invoke(_nodeId); break;
            }
        }

        private void HandleCancel()
        {
            Hide();
            OnCancel?.Invoke();
        }

        private void SetHeader(string header, string message)
        {
            if (_headerText != null) _headerText.text = header;
            if (_messageText != null) _messageText.text = message;
        }

        private void SetRows(bool name, bool desc)
        {
            if (_nameRow != null) _nameRow.SetActive(name);
            if (_descRow != null) _descRow.SetActive(desc);
        }

        private static void SetInput(TMP_InputField input, string value)
        {
            if (input != null) input.text = value ?? string.Empty;
        }
    }
}
