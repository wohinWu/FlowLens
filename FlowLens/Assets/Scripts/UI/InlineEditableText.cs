using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FlowLens.Gameplay
{
    /// <summary>
    /// 内联可编辑文本：默认以 TMP_Text 呈现；鼠标悬浮时显示下划线提示可编辑，
    /// 点击后切换为 TMP_InputField 直接编辑，失焦/回车提交。
    ///
    /// 用于替代「重命名/编辑」独立按钮（视觉提示方案：下划线）。
    ///
    /// 挂载位置：建议挂在同时包含 Label 与 Input 的容器物体上；
    /// 该容器需有一个可接收射线的 Graphic（Label 的 TMP_Text 即可，或加一张透明 Image）。
    ///
    /// 提交回调 OnCommit 返回 bool：true=接受（更新显示），false=拒绝（回滚到原值）。
    /// </summary>
    public class InlineEditableText : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [Header("显示 / 编辑")]
        [SerializeField] private TMP_Text _label;
        [SerializeField] private TMP_InputField _input;

        [Header("悬浮提示（下划线）")]
        [SerializeField] private GameObject _underline;

        [Header("选项")]
        [SerializeField] private bool _multiLine;
        [Tooltip("值为空时 Label 显示的占位文案（编辑时仍从空开始）。")]
        [SerializeField] private string _emptyDisplay = "";

        /// <summary>提交回调：返回是否接受。为空则默认接受。</summary>
        public Func<string, bool> OnCommit;

        private bool _editable = true;
        private bool _editing;
        private string _current = string.Empty;

        private void Awake()
        {
            if (_input != null)
            {
                _input.onEndEdit.RemoveListener(HandleEndEdit);
                _input.onEndEdit.AddListener(HandleEndEdit);
                SetActive(_input.gameObject, false);
            }
            if (_underline != null) _underline.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_input != null) _input.onEndEdit.RemoveListener(HandleEndEdit);
        }

        /// <summary>设置当前值与是否可编辑（非叶子节点应传 editable=false）。</summary>
        public void SetValue(string value, bool editable)
        {
            _current = value ?? string.Empty;
            _editable = editable;
            _editing = false;

            if (_input != null) SetActive(_input.gameObject, false);
            if (_underline != null) _underline.SetActive(false);
            if (_label != null)
            {
                SetActive(_label.gameObject, true);
                _label.text = string.IsNullOrEmpty(_current) ? _emptyDisplay : _current;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_editable && !_editing && _underline != null) _underline.SetActive(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_editing && _underline != null) _underline.SetActive(false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_editable && !_editing) BeginEdit();
        }

        private void BeginEdit()
        {
            if (_input == null || _label == null) return;

            _editing = true;
            if (_underline != null) _underline.SetActive(false);
            SetActive(_label.gameObject, false);

            _input.lineType = _multiLine ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
            SetActive(_input.gameObject, true);
            _input.text = _current;
            _input.ActivateInputField();
            _input.Select();
            _input.caretPosition = _current.Length;
        }

        private void HandleEndEdit(string value)
        {
            if (!_editing) return;
            _editing = false;

            string trimmed = (value ?? string.Empty).Trim();
            bool accepted = trimmed != _current ? (OnCommit == null || OnCommit.Invoke(trimmed)) : true;
            if (accepted) _current = trimmed;

            // 无论接受与否都回到显示态；未接受则显示回滚后的 _current
            if (_input != null) SetActive(_input.gameObject, false);
            if (_underline != null) _underline.SetActive(false);
            if (_label != null)
            {
                SetActive(_label.gameObject, true);
                _label.text = string.IsNullOrEmpty(_current) ? _emptyDisplay : _current;
            }
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }
}
