using System;
using System.Collections;
using FlowLens.Data;
using FlowLens.Manager;
using FlowLens.Net;
using FlowLens.UI;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlowLens.Gameplay
{
    /// <summary>
    /// 绑定工作线程面板。三条路径（用户先单选模式，再显示对应控件）：
    ///   A 对话式 AI（填链接 / 手动摘要）
    ///   B 项目文件夹（生成 Skill 文件 -> 登记 watcher，agent_ai）
    ///   C 手动 / 自己执行（user）
    /// </summary>
    public class LinkWorkThreadPanel : MonoBehaviour
    {
        private enum LinkMode { None, Conversation, Agent, Manual }

        [Header("Panel Root")]
        [SerializeField] private GameObject _panelRoot;

        [Header("Texts")]
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _descText;
        [SerializeField] private TMP_Text _convDescText;
        [SerializeField] private TMP_Text _agentDescText;
        [SerializeField] private TMP_Text _manualDescText;
        [SerializeField] private TMP_Text _statusText;

        [Header("Mode Select (三选一)")]
        [SerializeField] private Button _modeConvButton;
        [SerializeField] private Button _modeAgentButton;
        [SerializeField] private Button _modeManualButton;

        [Header("A · Conversation AI")]
        [Tooltip("对话式 AI 模式的控件容器，选中该模式时显示。")]
        [SerializeField] private GameObject _convSection;
        [SerializeField] private TMP_InputField _convToolNameInput;
        [SerializeField] private TMP_InputField _convUrlInput;
        [SerializeField] private Button _convBindButton;
        [SerializeField] private Button _convManualButton;

        [Header("B · Project Folder (Agent AI)")]
        [Tooltip("项目文件夹模式的控件容器，选中该模式时显示。")]
        [SerializeField] private GameObject _agentSection;
        [SerializeField] private TMP_InputField _folderInput;
        [Tooltip("可选：coding agent 的工具名，留空默认 Coding Agent。")]
        [SerializeField] private TMP_InputField _agentToolNameInput;
        [SerializeField] private Button _createSkillButton;

        [Header("C · Manual / User")]
        [Tooltip("手动模式的控件容器，选中该模式时显示。")]
        [SerializeField] private GameObject _manualSection;
        [SerializeField] private Button _userBindButton;

        [Header("Common")]
        [SerializeField] private Button _laterButton;

        [Header("Child Panels")]
        [SerializeField] private ManualSightingPanel _manualPanel;

        [Header("Backend")]
        [SerializeField] private string _backendBaseUrl = "http://127.0.0.1:8000";

        private readonly FlowLensHttpClient _http = new FlowLensHttpClient();
        private string _nodeId;
        private bool _busy;

        private void Awake()
        {
            _http.BaseUrl = string.IsNullOrWhiteSpace(_backendBaseUrl) ? "http://127.0.0.1:8000" : _backendBaseUrl.Trim();

            if (_modeConvButton != null) { _modeConvButton.onClick.AddListener(() => SelectMode(LinkMode.Conversation)); SetLabel(_modeConvButton, UiStrings.AssigneeConversationAi); }
            if (_modeAgentButton != null) { _modeAgentButton.onClick.AddListener(() => SelectMode(LinkMode.Agent)); SetLabel(_modeAgentButton, UiStrings.AssigneeAgentAi); }
            if (_modeManualButton != null) { _modeManualButton.onClick.AddListener(() => SelectMode(LinkMode.Manual)); SetLabel(_modeManualButton, UiStrings.AssigneeUser); }

            if (_convBindButton != null) { _convBindButton.onClick.AddListener(BindConversation); SetLabel(_convBindButton, UiStrings.BtnLinkThreadConfirm); }
            if (_convManualButton != null) { _convManualButton.onClick.AddListener(OpenManual); SetLabel(_convManualButton, UiStrings.BtnCreateSuggestedReport); }
            if (_createSkillButton != null) { _createSkillButton.onClick.AddListener(CreateSkill); SetLabel(_createSkillButton, UiStrings.BtnCreateAndLink); }
            if (_userBindButton != null) { _userBindButton.onClick.AddListener(BindUser); SetLabel(_userBindButton, UiStrings.BtnLinkThreadConfirm); }
            if (_laterButton != null) { _laterButton.onClick.AddListener(Hide); SetLabel(_laterButton, UiStrings.BtnLinkLater); }
        }

        public void Show(string nodeId)
        {
            _nodeId = nodeId;
            ApplyStrings();
            if (_statusText != null) _statusText.text = string.Empty;

            var node = WorkspaceQueryService.GetNodeById(WorkspaceManager.Instance.GetActiveWorkspace(), nodeId);
            if (_convUrlInput != null) _convUrlInput.text = node != null ? node.toolLink ?? string.Empty : string.Empty;
            if (_folderInput != null) _folderInput.text = node != null ? node.projectFolderPath ?? string.Empty : string.Empty;

            // 默认全部收起，等用户先单选一种模式（方案 A）
            SelectMode(LinkMode.None);
            SetActive(true);
        }

        public void Hide() => SetActive(false);

        private void SelectMode(LinkMode mode)
        {
            if (_convSection != null) _convSection.SetActive(mode == LinkMode.Conversation);
            if (_agentSection != null) _agentSection.SetActive(mode == LinkMode.Agent);
            if (_manualSection != null) _manualSection.SetActive(mode == LinkMode.Manual);
        }

        private void ApplyStrings()
        {
            if (_titleText != null) _titleText.text = UiStrings.LinkTitle;
            if (_descText != null) _descText.text = UiStrings.LinkDesc;
            if (_convDescText != null) _convDescText.text = UiStrings.LinkConvAi;
            if (_agentDescText != null) _agentDescText.text = UiStrings.LinkAgentAi;
            if (_manualDescText != null) _manualDescText.text = UiStrings.LinkManual;
            if (_convToolNameInput != null && _convToolNameInput.placeholder is TMP_Text tp) tp.text = "对话工具名（如 ChatGPT）";
            if (_convUrlInput != null && _convUrlInput.placeholder is TMP_Text up) up.text = UiStrings.PhConversationUrl;
            if (_folderInput != null && _folderInput.placeholder is TMP_Text fp) fp.text = UiStrings.PhProjectPath;
            if (_agentToolNameInput != null && _agentToolNameInput.placeholder is TMP_Text ap) ap.text = "coding agent 名（默认 Coding Agent）";
        }

        private void BindConversation()
        {
            string tool = _convToolNameInput != null && !string.IsNullOrWhiteSpace(_convToolNameInput.text)
                ? _convToolNameInput.text.Trim() : "Conversation AI";
            string url = _convUrlInput != null ? (_convUrlInput.text ?? string.Empty).Trim() : string.Empty;

            WorkspaceManager.Instance.SetAssignee(_nodeId, AssigneeType.conversation_ai, tool, url, null, AiRole.collaborator);
            if (_statusText != null) _statusText.text = UiStrings.LinkSuccess;
            Hide();
        }

        private void BindUser()
        {
            WorkspaceManager.Instance.SetAssignee(_nodeId, AssigneeType.user, "You", null, null, AiRole.human_led);
            if (_statusText != null) _statusText.text = UiStrings.LinkSuccess;
            Hide();
        }

        // 直接用本面板已填写的项目文件夹生成 .flowlens/* 与 SKILL.md，并绑定为 agent_ai。
        private void CreateSkill()
        {
            if (_busy) return;
            string folder = _folderInput != null ? (_folderInput.text ?? string.Empty).Trim() : string.Empty;
            if (string.IsNullOrWhiteSpace(folder))
            {
                if (_statusText != null) _statusText.text = "请先填写项目文件夹路径。";
                return;
            }
            StartCoroutine(CreateSkillFlow(folder));
        }

        private IEnumerator CreateSkillFlow(string folder)
        {
            _busy = true;
            if (_createSkillButton != null) _createSkillButton.interactable = false;
            if (_statusText != null) _statusText.text = "正在生成 Skill 文件…";

            var state = WorkspaceManager.Instance.GetActiveWorkspace();
            var node = WorkspaceQueryService.GetNodeById(state, _nodeId);
            string toolName = _agentToolNameInput != null && !string.IsNullOrWhiteSpace(_agentToolNameInput.text)
                ? _agentToolNameInput.text.Trim()
                : "Coding Agent";

            var dto = new FlowLensSkillRequestDto
            {
                workspace_id = state != null ? state.workspaceId : string.Empty,
                node_id = _nodeId,
                node_title = node != null ? node.title : string.Empty,
                node_description = node != null ? node.description : string.Empty,
                folder_path = folder,
                register_watch = true,
                poll_interval_sec = 3.0f,
            };

            bool ok = false; string body = string.Empty;
            yield return _http.CreateSkill(JsonConvert.SerializeObject(dto), (s, b) => { ok = s; body = b ?? string.Empty; });

            if (_createSkillButton != null) _createSkillButton.interactable = true;
            _busy = false;

            if (!ok)
            {
                if (_statusText != null) _statusText.text = UiStrings.ErrFolderRead;
                Debug.LogWarning("[LinkWorkThreadPanel] create-skill failed: " + body);
                yield break;
            }

            WorkspaceManager.Instance.SetAssignee(_nodeId, AssigneeType.agent_ai, toolName, null, folder, AiRole.executor);
            if (_statusText != null) _statusText.text = UiStrings.LinkSuccess;
            Hide();
        }

        private void OpenManual()
        {
            if (_manualPanel == null) { Debug.LogWarning("[LinkWorkThreadPanel] ManualSightingPanel not assigned."); return; }
            // 手动摘要前，先确保该节点至少绑定为 conversation_ai
            var node = WorkspaceQueryService.GetNodeById(WorkspaceManager.Instance.GetActiveWorkspace(), _nodeId);
            if (node != null && node.assigneeType == AssigneeType.unassigned)
            {
                string tool = _convToolNameInput != null && !string.IsNullOrWhiteSpace(_convToolNameInput.text)
                    ? _convToolNameInput.text.Trim() : "Conversation AI";
                string url = _convUrlInput != null ? (_convUrlInput.text ?? string.Empty).Trim() : string.Empty;
                WorkspaceManager.Instance.SetAssignee(_nodeId, AssigneeType.conversation_ai, tool, url, null, AiRole.collaborator);
            }
            _manualPanel.Show(_nodeId);
        }

        private void SetActive(bool active)
        {
            if (_panelRoot != null) { _panelRoot.SetActive(active); if (active) _panelRoot.transform.SetAsLastSibling(); }
            else gameObject.SetActive(active);
        }

        private static void SetLabel(Button button, string text)
        {
            var l = button.GetComponentInChildren<TMP_Text>();
            if (l != null) l.text = text;
        }
    }
}
