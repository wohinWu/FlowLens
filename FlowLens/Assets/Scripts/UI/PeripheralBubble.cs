using System;
using FlowLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FlowLens.Gameplay
{
    /// <summary>
    /// 望远镜视角边缘的 peripheral 气泡：提示其他观察点有动静。
    /// hover 显示「点击查看观鸟报告」，点击回调切到对应观察点 / 打开报告。
    /// </summary>
    public class PeripheralBubble : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Button _button;
        [SerializeField] private TMP_Text _labelText;
        [SerializeField] private TMP_Text _hoverHintText;

        public Action<string> OnClicked;

        private string _nodeId;

        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(() => OnClicked?.Invoke(_nodeId));
            if (_hoverHintText != null) { _hoverHintText.text = UiStrings.BubbleHover; _hoverHintText.gameObject.SetActive(false); }
        }

        public void Bind(string nodeId, string label)
        {
            _nodeId = nodeId;
            if (_labelText != null) _labelText.text = label ?? string.Empty;
            gameObject.SetActive(true);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_hoverHintText != null) _hoverHintText.gameObject.SetActive(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_hoverHintText != null) _hoverHintText.gameObject.SetActive(false);
        }
    }
}
