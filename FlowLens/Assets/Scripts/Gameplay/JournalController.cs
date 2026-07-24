using System.Collections.Generic;
using System.Text;
using FlowLens.Data;
using FlowLens.Manager;
using FlowLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlowLens.Gameplay
{
    /// <summary>
    /// 巢记场景控制器（活页书形态）。
    /// 以「一次一个工作区」的翻页浏览历史工作区记录：
    ///   左页 = 概览（标题/目标/进度/状态/时间）；右页 = 记录详情（摘要/已确认观察点/成就）。
    /// 用户用 上一页/下一页 翻阅，选定某个工作区后「进入此工作区」设为 active 并进入地图。
    /// </summary>
    public class JournalController : MonoBehaviour
    {
        [Header("Header")]
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _descText;
        [SerializeField] private TMP_Text _emptyText;

        [Header("Book Pages（两个矩形界面）")]
        [Tooltip("左页：当前工作区概览。")]
        [SerializeField] private TMP_Text _leftPageText;
        [Tooltip("右页：当前工作区记录详情。")]
        [SerializeField] private TMP_Text _rightPageText;
        [Tooltip("页码指示：第 i/N 页。")]
        [SerializeField] private TMP_Text _pageIndicatorText;

        [Header("Buttons")]
        [SerializeField] private Button _prevButton;
        [SerializeField] private Button _nextButton;
        [Tooltip("选定当前工作区为 active 并进入地图。")]
        [SerializeField] private Button _enterButton;
        [SerializeField] private Button _backButton;

        private readonly List<WorkspaceIndexEntry> _entries = new List<WorkspaceIndexEntry>();
        private int _index;

        private void Awake()
        {
            WorkspaceManager.Initialize();
            if (_prevButton != null) { _prevButton.onClick.AddListener(Prev); SetLabel(_prevButton, UiStrings.BtnPrevPage); }
            if (_nextButton != null) { _nextButton.onClick.AddListener(Next); SetLabel(_nextButton, UiStrings.BtnNextPage); }
            if (_enterButton != null) { _enterButton.onClick.AddListener(EnterCurrent); SetLabel(_enterButton, UiStrings.BtnEnterWorkspace); }
            if (_backButton != null) _backButton.onClick.AddListener(() => SceneFlowManager.Instance.LoadWelcomeScene());
        }

        private void Start()
        {
            if (_titleText != null) _titleText.text = UiStrings.JournalTitle;
            if (_descText != null) _descText.text = UiStrings.JournalDesc;

            BuildEntries();
            // 默认定位到当前 active 工作区（若在列表中），否则第一页。
            _index = ResolveInitialIndex();
            ShowCurrent();
        }

        private void BuildEntries()
        {
            _entries.Clear();
            var index = WorkspaceManager.Instance.ListWorkspaces();
            if (index == null || index.workspaces == null) return;
            _entries.AddRange(index.workspaces);
            _entries.Sort((a, b) => b.updatedAt.CompareTo(a.updatedAt));
        }

        private int ResolveInitialIndex()
        {
            var active = WorkspaceManager.Instance.GetActiveWorkspace();
            if (active != null)
            {
                int i = _entries.FindIndex(e => e != null && e.workspaceId == active.workspaceId);
                if (i >= 0) return i;
            }
            return 0;
        }

        private void ShowCurrent()
        {
            bool empty = _entries.Count == 0;
            if (_emptyText != null) { _emptyText.gameObject.SetActive(empty); _emptyText.text = UiStrings.JournalEmpty; }

            if (_index < 0) _index = 0;
            if (_index >= _entries.Count) _index = _entries.Count - 1;

            UpdateNav(empty);

            if (empty)
            {
                if (_leftPageText != null) _leftPageText.text = string.Empty;
                if (_rightPageText != null) _rightPageText.text = string.Empty;
                if (_pageIndicatorText != null) _pageIndicatorText.text = string.Empty;
                return;
            }

            var entry = _entries[_index];
            var state = WorkspaceManager.Instance.Repository.TryLoad(entry.workspaceId);

            if (_leftPageText != null) _leftPageText.text = BuildOverview(entry);
            if (_rightPageText != null) _rightPageText.text = BuildDetail(state, entry);
            if (_pageIndicatorText != null) _pageIndicatorText.text = UiStrings.JournalPageIndicator(_index + 1, _entries.Count);
        }

        private void UpdateNav(bool empty)
        {
            if (_prevButton != null) _prevButton.interactable = !empty && _index > 0;
            if (_nextButton != null) _nextButton.interactable = !empty && _index < _entries.Count - 1;
            if (_enterButton != null) _enterButton.interactable = !empty;
        }

        private void Prev()
        {
            if (_index <= 0) return;
            _index--;
            ShowCurrent();
        }

        private void Next()
        {
            if (_index >= _entries.Count - 1) return;
            _index++;
            ShowCurrent();
        }

        private void EnterCurrent()
        {
            if (_entries.Count == 0) return;
            var entry = _entries[_index];
            if (entry == null || string.IsNullOrWhiteSpace(entry.workspaceId)) return;

            var state = WorkspaceManager.Instance.Repository.TryLoad(entry.workspaceId);
            if (state == null) { Debug.LogWarning("[JournalController] cannot load workspace " + entry.workspaceId); return; }
            WorkspaceManager.Instance.SetActiveWorkspace(state);
            SceneFlowManager.Instance.LoadMapScene();
        }

        // 左页：工作区概览
        private static string BuildOverview(WorkspaceIndexEntry entry)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"<b>{(string.IsNullOrWhiteSpace(entry.title) ? "(未命名工作区)" : entry.title)}</b>");
            sb.AppendLine();
            if (!string.IsNullOrWhiteSpace(entry.goal))
            {
                sb.AppendLine($"目标：{entry.goal}");
                sb.AppendLine();
            }
            sb.AppendLine($"进度：已点亮 {entry.verifiedCount}/{entry.leafCount}");
            sb.AppendLine($"状态：{StatusLabel(entry.status)}");
            sb.AppendLine();
            sb.AppendLine($"创建：{FormatDate(entry.createdAt)}");
            sb.AppendLine($"更新：{FormatDate(entry.updatedAt)}");
            return sb.ToString();
        }

        // 右页：记录详情（需要完整 state）
        private static string BuildDetail(WorkspaceState state, WorkspaceIndexEntry entry)
        {
            var sb = new StringBuilder();
            if (state == null)
            {
                sb.AppendLine("（无法读取该工作区的详情）");
                return sb.ToString();
            }

            if (state.journal != null && !string.IsNullOrWhiteSpace(state.journal.summary))
            {
                sb.AppendLine(state.journal.summary);
                sb.AppendLine();
            }

            sb.AppendLine("已确认完成的观察点：");
            int done = 0;
            foreach (var node in WorkspaceQueryService.GetLeafNodes(state))
            {
                if (node.status != PointStatus.verified_complete) continue;
                sb.AppendLine($"· {node.title}");
                done++;
            }
            if (done == 0) sb.AppendLine("（暂无）");

            if (state.achievements != null && state.achievements.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("成就：");
                foreach (var a in state.achievements)
                    sb.AppendLine($"★ {a.title}");
            }

            return sb.ToString();
        }

        private static string FormatDate(long unixSeconds)
        {
            if (unixSeconds <= 0) return "—";
            return System.DateTimeOffset.FromUnixTimeSeconds(unixSeconds).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        }

        private static string StatusLabel(WorkspaceStatus status)
        {
            switch (status)
            {
                case WorkspaceStatus.completed: return "已完成";
                case WorkspaceStatus.archived: return "已归档";
                default: return "进行中";
            }
        }

        private static void SetLabel(Button button, string text)
        {
            if (button == null) return;
            var t = button.GetComponentInChildren<TMP_Text>();
            if (t != null) t.text = text;
        }
    }
}
