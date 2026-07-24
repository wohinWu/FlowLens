// ============================================================
// UiStrings.cs
// 集中存放 UX 文案（来源：指引文字.md），中英双语。
// 默认显示中文（校验清单第 15 条）；切换 UiStrings.Lang = Language.En 即可整体切英文。
// 交互元素措辞按 功能需求文档.md 校准。
// ============================================================

namespace FlowLens.UI
{
    public enum Language { Zh, En }

    public static class UiStrings
    {
        public static Language Lang = Language.Zh;

        private static string Pick(string zh, string en) => Lang == Language.En ? en : zh;

        // ── Welcome ──
        public static string WelcomeTitle => Pick("欢迎来到 FlowLens", "Welcome to FlowLens");
        public static string WelcomeSubtitle => Pick(
            "在 AI 工作流中设置观察点，看见进展，并由你确认哪些发现真正改变地图。",
            "Set observation points in your AI workflow, observe progress signals, and decide which findings should change the map.");
        public static string BtnStartObservation => Pick("开始今天的观察", "Start Today's Observation");
        public static string BtnOpenJournal => Pick("打开巢记", "Open Nest Journal");
        public static string WelcomeEmpty => Pick(
            "还没有观察记录。开始一次新的观察后，被你确认的进展会保存在这里。",
            "No observations yet. Once you confirm progress, your sightings will be saved here.");

        // ── Today's Goal ──
        public static string GoalTitle => Pick("今天想观察什么？", "What are you observing today?");
        public static string GoalNamePlaceholder => Pick("为这次观察命名", "Name your new observation");
        public static string GoalDescPlaceholder => Pick(
            "例如：完成 FlowLens 的状态报告流程设计",
            "Example: Design the progress report flow for FlowLens");
        public static string GoalHelper => Pick(
            "写下一个你希望推进的目标。FlowLens 会帮你把它变成可以观察和确认的工作地图。",
            "Write down a goal you want to move forward. FlowLens will help turn it into a map you can observe and confirm.");
        public static string BtnCreateMap => Pick("生成观察地图", "Create Observation Map");

        // ── Common ──
        public static string BtnEdit => Pick("修改", "Edit");

        // ── Map ──
        public static string MapTitle => Pick("观察地图", "Observation Map");
        public static string MapEmpty => Pick(
            "地图还没有观察点。添加一个任务节点，开始观察你的 AI 工作流。",
            "Your map has no observation points yet. Add a task node to start observing your AI workflow.");
        public static string BtnAddObservationPoint => Pick("添加观察点", "Add Observation Point");
        public static string NodeOpenTelescopeHint => Pick("进入望远镜观察这个点", "Open Telescope View for this point");
        public static string MapFooter => Pick(
            "模糊的鸟影代表系统发现了线索；只有你确认后，观察点才会被点亮。",
            "A bird shadow means FlowLens has found a signal. A point only lights up after you confirm it.");

        // ── Point Detail ──
        public static string DetailTitle => Pick("观察点详情", "Observation Point Details");
        public static string DetailNoThread => Pick(
            "这个观察点还没有绑定工作线程。绑定后，FlowLens 才能发现进展线索。",
            "This point has no linked work thread yet. Link one so FlowLens can detect progress signals.");
        public static string BtnRename => Pick("重命名", "Rename");
        public static string BtnExpand => Pick("拆分子节点", "Expand");
        public static string BtnDelete => Pick("删除", "Delete");
        public static string BtnLinkThread => Pick("绑定工作线程", "Link Work Thread");
        public static string BtnEnterTelescope => Pick("进入望远镜", "Enter Telescope");
        public static string BtnClose => Pick("关闭", "Close");

        // ── Link Work Thread ──
        public static string LinkTitle => Pick("绑定工作线程", "Link a Work Thread");
        public static string LinkDesc => Pick(
            "告诉 FlowLens 这个观察点由哪里推进。你可以连接对话式 AI，也可以选择项目文件夹。",
            "Tell FlowLens where this observation point is being worked on. You can link a chat-based AI thread or a project folder.");
        public static string LinkConvAi => Pick(
            "适用于 ChatGPT、Claude 网页对话等。你可以填写对话链接，或手动粘贴阶段性摘要。",
            "For ChatGPT, Claude web chats, and similar tools. Add a conversation link or paste a progress summary manually.");
        public static string LinkAgentAi => Pick(
            "适用于 Cursor、Claude Code、Codex 等 coding agent。FlowLens 会在项目中生成状态文件，供游戏读取。",
            "For Cursor, Claude Code, Codex, and similar coding agents. FlowLens will create state files in the project for the game to read.");
        public static string LinkManual => Pick(
            "适用于暂时无法自动连接的工作。你可以手动更新进展。",
            "For work that cannot be connected automatically. You can update progress manually.");
        public static string BtnLinkThreadConfirm => Pick("绑定线程", "Link Thread");
        public static string BtnCheckConnection => Pick("检查连接", "Check Connection");
        public static string BtnLinkLater => Pick("稍后绑定", "Link Later");
        public static string PhConversationUrl => Pick("粘贴对话链接", "Paste conversation URL");
        public static string PhProjectPath => Pick("选择或输入项目文件夹路径", "Select or enter project folder path");
        public static string PhManualSummary => Pick("粘贴这条工作线程的当前进展摘要", "Paste the current progress summary for this thread");
        public static string LinkSuccess => Pick(
            "工作线程已绑定。这个观察点现在可以被 FlowLens 观察。",
            "Work thread linked. FlowLens can now observe this point.");
        public static string LinkFailure => Pick(
            "暂时无法读取这个线程。你仍然可以手动粘贴摘要来生成候选报告。",
            "FlowLens cannot read this thread yet. You can still paste a summary manually to generate a suggested report.");

        // ── Skill Setup（生成并绑定，内联在 LinkWorkThreadPanel Agent 段） ──
        public static string BtnCreateAndLink => Pick("生成并绑定", "Create and Link");

        // ── Telescope ──
        public static string TelescopeTitle => Pick("望远镜视角", "Telescope View");
        public static string TelescopeObserving => Pick("正在观察：", "Observing: ");
        public static string TelescopeQuiet => Pick(
            "这里还很安静。继续工作后，FlowLens 会在发现进展线索时显示鸟影。",
            "It is quiet here for now. As you keep working, FlowLens will show a bird shadow when it finds a progress signal.");
        public static string TelescopeShadow => Pick(
            "有鸟影出现。FlowLens 发现了一些活动，但还需要更多证据。",
            "A bird shadow appeared. FlowLens found some activity, but needs more evidence.");
        public static string TelescopeSighted => Pick(
            "发现一只鸟。查看观鸟报告，决定是否更新地图。",
            "A bird has been sighted. Review the sighting report and decide whether to update the map.");
        public static string BtnViewReport => Pick("查看报告", "View Report");
        public static string BtnBackToMap => Pick("返回地图", "Back to Map");
        public static string BtnPauseObservation => Pick("暂停观察", "Pause Observation");
        public static string BubbleHover => Pick("点击查看观鸟报告", "Click to view sighting report");
        public static string OtherPointsActive => Pick("其他观察点也有动静。", "Other observation points have activity too.");

        // ── Sighting Report ──
        public static string ReportTitle => Pick("观鸟报告", "Sighting Report");
        public static string BtnPrevReport => Pick("← 上一条", "← Prev");
        public static string BtnNextReport => Pick("下一条 →", "Next →");
        // 参数：{0}=待处理总数，{1}=当前序号(从1起)，{2}=总数
        public static string ReportPagerCount(int pending, int index, int total) =>
            Pick($"待处理 {pending} · 第 {index}/{total}", $"{pending} pending · {index}/{total}");
        public static string ReportProgress => Pick(
            "这个观察点出现了阶段性进展，但是否点亮仍需要你确认。",
            "This observation point shows signs of progress, but it needs your confirmation before it lights up.");
        public static string ReportBlocked => Pick(
            "这个观察点可能遇到阻塞。建议检查工作线程或拆出新的子任务。",
            "This observation point may be blocked. Consider checking the work thread or splitting out a new subtask.");
        public static string ReportBranched => Pick(
            "FlowLens 发现这个观察点可能包含新的子路线。",
            "FlowLens found that this observation point may contain a new sub-route.");
        public static string BtnConfirm => Pick("确认完成", "Confirm");
        public static string BtnMarkPending => Pick("标记待验证", "Mark Pending");
        public static string BtnContinueObserving => Pick("继续观察", "Keep Observing");
        public static string BtnSplitNode => Pick("拆分新节点", "Split Node");
        public static string BtnIgnore => Pick("忽略本次", "Ignore");
        // 3 按钮方案 + 两步确认
        public static string BtnStopObserving => Pick("删除并停止观察", "Delete & Stop");
        public static string BtnViewNode => Pick("查看节点", "View Node");
        public static string BtnConfirmVerified => Pick("已验证完成", "Verified Done");
        public static string BtnConfirmPending => Pick("待验证", "Mark Pending");
        public static string BtnConfirmBack => Pick("返回", "Back");
        public static string DecisionConfirmed => Pick(
            "已确认发现。观察点已更新，报告已保存到巢记。",
            "Sighting confirmed. The observation point has been updated and the report was saved to the Nest Journal.");
        public static string DecisionLitUp => Pick("观察点已点亮。", "Observation point lit up.");
        public static string DecisionIgnored => Pick("已忽略这次发现。地图不会改变。", "Sighting ignored. The map will not change.");

        // ── Nest Journal ──
        public static string JournalTitle => Pick("巢记", "Nest Journal");
        public static string JournalDesc => Pick(
            "这里保存的是你确认过的发现，而不是系统自动生成的流水账。",
            "This journal saves findings you confirmed, not an automatic activity log.");
        public static string JournalEmpty => Pick(
            "还没有保存的发现。点亮观察点后，报告会出现在这里。",
            "No saved sightings yet. Reports will appear here after you light up observation points.");
        public static string BtnEnterWorkspace => Pick("进入此工作区", "Enter Workspace");
        public static string BtnPrevPage => Pick("← 上一页", "← Prev");
        public static string BtnNextPage => Pick("下一页 →", "Next →");
        // 参数：{0}=当前序号(从1起)，{1}=总数
        public static string JournalPageIndicator(int index, int total) =>
            Pick($"第 {index}/{total} 页", $"{index}/{total}");

        // ── Manual Sighting ──
        public static string ManualTitle => Pick("手动添加观鸟报告", "Add Sighting Manually");
        public static string ManualSubtitle => Pick(
            "如果这个工作线程无法自动连接，你可以粘贴一段摘要，让 FlowLens 生成候选报告。",
            "If this work thread cannot be connected automatically, paste a summary and FlowLens will create a suggested report.");
        public static string ManualPlaceholder => Pick(
            "粘贴 AI 对话总结、阶段性结果或你自己的工作备注",
            "Paste an AI conversation summary, checkpoint result, or your own work note");
        public static string BtnCreateSuggestedReport => Pick("生成候选报告", "Create Suggested Report");
        public static string ManualHelper => Pick(
            "生成的报告不会直接改变地图。你仍然需要确认、修改或忽略。",
            "The report will not change the map automatically. You can confirm, edit, or ignore it.");

        // ── Error / Edge ──
        public static string ErrFolderRead => Pick(
            "FlowLens 暂时无法读取这个项目文件夹。请检查路径是否正确，或改用手动报告。",
            "FlowLens cannot read this project folder yet. Check the path or use a manual report instead.");
        public static string ErrStateFormat => Pick(
            "FlowLens 找到了状态文件，但格式不完整。你可以重新生成 Skill 文件，或继续手动观察。",
            "FlowLens found the state file, but its format is incomplete. You can recreate the Skill file or continue manually.");
        public static string ErrConvLink => Pick(
            "FlowLens 暂时无法访问这个对话链接。你可以粘贴摘要来继续。",
            "FlowLens cannot access this conversation link yet. Paste a summary to continue.");
        public static string NoNewProgress => Pick(
            "暂时没有发现新的鸟影。继续工作后再回来看看。",
            "No new bird shadows for now. Keep working and check back later.");
        public static string LeaveWithUnread => Pick("还有未处理的观鸟报告。要先查看吗？", "You have unreviewed sighting reports. Review them before leaving?");

        // ── 状态名（功能需求文档 §6.3 展示用 4 态）──
        public static string StatusNotStarted => Pick("未开始", "Not Started");
        public static string StatusInProgress => Pick("进行中", "In Progress");
        public static string StatusCandidate => Pick("候选完成", "Candidate Complete");
        public static string StatusVerified => Pick("已确认完成", "Verified Complete");
        public static string StatusBlocked => Pick("阻塞", "Blocked");
        public static string StatusPending => Pick("待验证", "Pending Verification");
        public static string StatusSuggested => Pick("鸟影 · 待确认", "Suggested");

        // ── 执行者类型 ──
        public static string AssigneeUnassigned => Pick("未分配", "Unassigned");
        public static string AssigneeUser => Pick("由你执行", "User");
        public static string AssigneeConversationAi => Pick("对话式 AI", "Conversation AI");
        public static string AssigneeAgentAi => Pick("Agent AI", "Agent AI");
        public static string AssigneeExternalTool => Pick("外部工具", "External Tool");
    }
}
