import { useMutation } from "@tanstack/react-query";
import {
  ArrowLeft,
  ArrowRight,
  Bot,
  Check,
  Clipboard,
  FileCheck2,
  FileSearch,
  FolderLock,
  FolderOpen,
  LoaderCircle,
  PencilLine,
  Plus,
  RefreshCw,
  ShieldCheck,
  Sparkles,
  Trash2,
} from "lucide-react";
import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import { Brand } from "../components/AppShell";
import { ConceptTerm } from "../components/ConceptTerm";
import {
  bootstrapWorkspace,
  chooseWorkspaceFolder,
  prepareWorkThread,
  readWorkThreadBootstrap,
} from "../lib/api";
import { CODING_AGENTS } from "../lib/agents";
import { copyText } from "../lib/clipboard";
import { useFlowLensStore } from "../store/useFlowLensStore";
import type {
  CodingAgent,
  ConversationBindingMode,
  SuggestedSubtaskDto,
  WorkspaceBootstrapDto,
} from "../types";

type Phase = "select" | "waiting" | "preview";

export function NewObservationPage() {
  const navigate = useNavigate();
  const createPendingJourney = useFlowLensStore(
    (state) => state.createPendingJourney,
  );
  const finalizeJourneyBootstrap = useFlowLensStore(
    (state) => state.finalizeJourneyBootstrap,
  );
  const updateWorkThread = useFlowLensStore(
    (state) => state.updateWorkThread,
  );
  const addNotice = useFlowLensStore((state) => state.addNotice);
  const [phase, setPhase] = useState<Phase>("select");
  const [folderPath, setFolderPath] = useState("");
  const [bootstrap, setBootstrap] = useState<WorkspaceBootstrapDto>();
  const [title, setTitle] = useState("");
  const [agent, setAgent] = useState<CodingAgent>("OpenAI Codex");
  const [bindingMode, setBindingMode] = useState<ConversationBindingMode>(
    "existing_conversation",
  );
  const [conversationRef, setConversationRef] = useState("");
  const [focuses, setFocuses] = useState<SuggestedSubtaskDto[]>([]);
  const [journeyId, setJourneyId] = useState("");
  const [threadId, setThreadId] = useState("");
  const [instruction, setInstruction] = useState("");
  const [bootstrapError, setBootstrapError] = useState("");
  const [resultSummary, setResultSummary] = useState("");
  const [starting, setStarting] = useState(false);

  const scanMutation = useMutation({
    mutationFn: (path: string) => bootstrapWorkspace(path.trim()),
    onSuccess: (result) => {
      setFolderPath(result.folder_path);
      setBootstrap(result);
      setTitle(result.title);
      setAgent(result.detected_agent);
      setPhase("select");
    },
    onError: (cause) => {
      addNotice({
        tone: "warning",
        title: "暂时无法连接这个文件夹",
        message:
          cause instanceof Error ? cause.message : "请检查路径和本地服务连接。",
      });
    },
  });

  const pickerMutation = useMutation({
    mutationFn: chooseWorkspaceFolder,
    onSuccess: (path) => {
      if (!path) return;
      setFolderPath(path);
      scanMutation.mutate(path);
    },
    onError: (cause) => {
      addNotice({
        tone: "info",
        title: "请手动输入文件夹路径",
        message:
          cause instanceof Error
            ? `${cause.message} 仍可直接粘贴路径。`
            : "当前环境无法打开系统选择器，但仍可以直接粘贴路径。",
      });
    },
  });

  const checkMutation = useMutation({
    mutationFn: () =>
      readWorkThreadBootstrap(journeyId, threadId, folderPath),
    onSuccess: (payload) => {
      if (!payload.ready || !payload.result) {
        setBootstrapError(payload.error || "");
        return;
      }
      setBootstrapError("");
      const result = payload.result;
      if (result.initialization_status === "needs_user_direction") {
        const message = result.summary || "还没有商量好接下来要推进的事项。";
        setBootstrapError(`${message} 请先在当前 AI 对话中确定下一步，再让它重新生成初始化文件。`);
        updateWorkThread(threadId, {
          status: "waiting_for_agent",
          bindingStatus: "bound",
          lastSummary: message,
        });
        return;
      }
      setTitle(result.title || title);
      setResultSummary(result.summary || bootstrap?.context_summary || "");
      setFocuses(
        result.focuses.map((focus) => ({
          title: focus.title,
          description: focus.description || "",
          next_action: focus.next_action || "",
          completion_signal: focus.completion_signal || "",
          source_kind: focus.source_kind,
          needs_user_confirmation: focus.needs_user_confirmation,
          status: focus.status || "not_started",
          attention_kind: focus.attention_kind || "focus",
          source: "agent_bootstrap_result",
          confidence: 1,
        })),
      );
      updateWorkThread(threadId, {
        status: "needs_assignment",
        bindingStatus: "bound",
        lastSummary: result.summary,
      });
      if (result.validation_warnings?.length) {
        addNotice({
          tone: "info",
          title: "观察点已读取，仍有内容建议调整",
          message: result.validation_warnings.join(" "),
        });
      }
      setPhase("preview");
    },
    onError: (cause) => {
      setBootstrapError(
        cause instanceof Error ? cause.message : "请让 AI Agent 检查 JSON 格式。",
      );
    },
  });

  useEffect(() => {
    if (phase !== "waiting" || !journeyId || !threadId) return;
    const timer = window.setInterval(() => {
      if (!checkMutation.isPending) checkMutation.mutate();
    }, 3000);
    return () => window.clearInterval(timer);
  }, [phase, journeyId, threadId, checkMutation.isPending]);

  useEffect(() => {
    if (!bootstrap || phase !== "select") return;
    if (folderPath.trim() !== bootstrap.folder_path) setBootstrap(undefined);
  }, [bootstrap, folderPath, phase]);

  const useSuggestedFocuses = () => {
    if (!bootstrap?.suggested_focuses.length || !threadId) return;
    setResultSummary(bootstrap.context_summary);
    setFocuses(
      bootstrap.suggested_focuses.map((focus) => ({
        ...focus,
        status: focus.status || "not_started",
        attention_kind: focus.attention_kind || "focus",
        source: focus.source || "workspace_scan",
      })),
    );
    updateWorkThread(threadId, {
      status: "needs_assignment",
      lastSummary: bootstrap.context_summary,
    });
    setBootstrapError("");
    setPhase("preview");
  };

  const installProtocol = async () => {
    if (!bootstrap || !title.trim() || starting) return;
    setStarting(true);
    setBootstrapError("");
    const identity = createPendingJourney({
      title: title.trim(),
      folderPath: bootstrap.folder_path,
      agent,
      contextSummary: bootstrap.context_summary,
      contextSources: bootstrap.context_sources,
      privacyScope: bootstrap.privacy_scope,
      bindingMode,
      conversationRef: conversationRef.trim() || undefined,
    });
    setJourneyId(identity.workspaceId);
    setThreadId(identity.threadId);
    try {
      const workspace = useFlowLensStore
        .getState()
        .workspaces.find((item) => item.workspaceId === identity.workspaceId);
      const thread = workspace?.threads?.find(
        (item) => item.threadId === identity.threadId,
      );
      if (!workspace || !thread) throw new Error("无法建立初始工作线程。");
      const result = await prepareWorkThread(workspace, thread, {
        bootstrapMode: true,
      });
      setInstruction(result.instruction);
      updateWorkThread(thread.threadId, {
        protocolReady: true,
        status: "waiting_for_agent",
        instruction: result.instruction,
      });
      setPhase("waiting");
    } catch (cause) {
      updateWorkThread(identity.threadId, { status: "error" });
      addNotice({
        tone: "warning",
        title: "工作线程观察协议安装失败",
        message: cause instanceof Error ? cause.message : "暂时无法写入 .flowlens。",
      });
    } finally {
      setStarting(false);
    }
  };

  const startObservation = async () => {
    if (!journeyId || !threadId || !title.trim() || !focuses.length || starting) {
      return;
    }
    setStarting(true);
    finalizeJourneyBootstrap(journeyId, {
      title: title.trim(),
      summary: resultSummary || bootstrap?.context_summary || "",
      focuses,
    });
    try {
      const workspace = useFlowLensStore
        .getState()
        .workspaces.find((item) => item.workspaceId === journeyId);
      const thread = workspace?.threads?.find((item) => item.threadId === threadId);
      if (!workspace || !thread) throw new Error("无法同步工作线程上下文。");
      const result = await prepareWorkThread(workspace, thread, {
        bootstrapMode: false,
      });
      updateWorkThread(threadId, {
        protocolReady: true,
        status: "needs_assignment",
        bindingStatus: "bound",
        instruction: result.instruction,
      });
      addNotice({
        tone: "success",
        title: "观察地图已建立",
        message: "观察点目前尚未分配。请在地图中选择观察点，再指定负责它的 AI 对话线程。",
      });
      navigate("/map");
    } catch (cause) {
      addNotice({
        tone: "warning",
        title: "观察地图已建立，工作线程上下文稍后重试",
        message: cause instanceof Error ? cause.message : "同步暂时失败。",
      });
    } finally {
      setStarting(false);
    }
  };

  const copyInstruction = async () => {
    if (await copyText(instruction)) {
      addNotice({ tone: "success", title: "指令已复制" });
    } else {
      addNotice({
        tone: "info",
        title: "请手动复制指令",
        message: instruction,
      });
    }
  };

  return (
    <main className="new-observation-page">
      <header className="new-header">
        <Brand />
        <button type="button" className="button button-ghost" onClick={() => navigate("/")}>
          <ArrowLeft size={17} />
          返回
        </button>
      </header>

      <section className={`new-observation-layout ${bootstrap ? "has-preview" : ""}`}>
        <div className="new-copy">
          <p className="eyebrow">
            <Sparkles size={14} />
            AI Agent-assisted observation journey
          </p>
          <h1>先连接工作文件夹，再把一段真实 AI 对话绑定为工作线程。</h1>
          <p>
            <ConceptTerm concept="observationJourney">观察旅程</ConceptTerm>可以跨越多个工作文件夹。
            <ConceptTerm concept="workThread">工作线程</ConceptTerm>对应一段连续的 AI 对话上下文，
            文件夹只是项目与协议文件的存放位置；新开 AI 对话时需要创建并绑定新的工作线程。
          </p>
          <ol className="quiet-steps">
            <li><span>01</span><div><strong>选择工作文件夹</strong><small>这一步只授权项目位置，不会把文件夹当作 AI 对话。</small></div></li>
            <li><span>02</span><div><strong>绑定一段 AI 对话</strong><small>已有相关对话就直接绑定；没有时先新开对话并讨论接下来准备推进什么。</small></div></li>
            <li><span>03</span><div><strong>确认观察点并完成分配</strong><small>观察点描述下一步关注事项，必须分配给具体对话线程后才能产生观察事件。</small></div></li>
          </ol>
        </div>

        {!bootstrap ? (
          <form
            className="goal-card folder-connect-card"
            onSubmit={(event) => {
              event.preventDefault();
              if (folderPath.trim() && !scanMutation.isPending) scanMutation.mutate(folderPath);
            }}
          >
            <div className="goal-card-top">
              <span className="goal-icon"><FolderLock size={22} /></span>
              <div><span className="mini-label">Authorize folder</span><h2>选择 AI Agent 使用的工作文件夹</h2></div>
            </div>
            <button
              type="button"
              className="folder-picker-button"
              disabled={pickerMutation.isPending || scanMutation.isPending}
              onClick={() => pickerMutation.mutate()}
            >
              <span><FolderOpen size={25} /></span>
              <span><strong>从电脑中选择文件夹</strong><small>这里只授权项目位置，下一步再绑定 AI 对话</small></span>
              <ArrowRight size={19} />
            </button>
            <div className="folder-divider"><span>或粘贴本地路径</span></div>
            <label className="field">
              <span className="field-label">工作文件夹路径</span>
              <span className="input-with-icon">
                <FolderLock size={18} />
                <input value={folderPath} onChange={(event) => setFolderPath(event.target.value)} placeholder="例如 C:\\Project\\my-app" spellCheck={false} />
              </span>
            </label>
            <button type="submit" className="button button-primary button-large button-wide" disabled={!folderPath.trim() || scanMutation.isPending}>
              {scanMutation.isPending ? <><LoaderCircle size={18} className="spin" />正在读取文件夹概要…</> : <><FileSearch size={18} />继续绑定 AI 对话</>}
            </button>
            <div className="privacy-scope-card">
              <ShieldCheck size={18} />
              <span><strong>FlowLens 不调用 LLM API</strong>初步元数据读取在本机完成；项目理解来自你已在使用的 AI Agent。</span>
            </div>
          </form>
        ) : phase === "select" ? (
          <section className="workspace-preview-card">
            <header className="workspace-preview-header">
              <div><span className="mini-label">Bind first conversation</span><h2>把第一段 AI 对话绑定为<ConceptTerm concept="workThread">工作线程</ConceptTerm></h2><p>{bootstrap.context_summary}</p></div>
              <button type="button" className="button button-ghost button-small" onClick={() => setBootstrap(undefined)}>更换文件夹</button>
            </header>
            <div className="bound-folder-row"><FolderLock size={17} /><code>{bootstrap.folder_path}</code></div>
            <label className="field compact-field">
              <span className="field-label"><ConceptTerm concept="observationJourney">观察旅程名称</ConceptTerm></span>
              <span className="input-with-icon"><PencilLine size={17} /><input value={title} onChange={(event) => setTitle(event.target.value.slice(0, 120))} /></span>
            </label>
            <div className="agent-choice-row">
              <span><Bot size={17} /><ConceptTerm concept="aiAgent">本次使用的 AI Agent</ConceptTerm></span>
              <div>{CODING_AGENTS.map((item) => <button key={item} type="button" className={agent === item ? "active" : ""} onClick={() => setAgent(item)}>{agent === item ? <Check size={13} /> : null}{item}</button>)}</div>
            </div>
            <div className="conversation-binding-choice">
              <span className="field-label">你准备绑定哪一种对话？</span>
              <div>
                <button type="button" className={bindingMode === "existing_conversation" ? "active" : ""} onClick={() => setBindingMode("existing_conversation")}>
                  <strong>已有相关对话</strong><small>把绑定指令发送到已经讨论过这项工作的对话中</small>
                </button>
                <button type="button" className={bindingMode === "new_conversation" ? "active" : ""} onClick={() => setBindingMode("new_conversation")}>
                  <strong>准备新开对话</strong><small>先和 AI 讨论下一步，再发送绑定指令</small>
                </button>
              </div>
            </div>
            <label className="field compact-field">
              <span className="field-label">对话名称或引用（可选）</span>
              <input value={conversationRef} onChange={(event) => setConversationRef(event.target.value.slice(0, 200))} placeholder="例如：登录引导用户测试" />
            </label>
            <button type="button" className="button button-primary button-large button-wide" disabled={starting || !title.trim()} onClick={() => void installProtocol()}>
              {starting ? <><LoaderCircle size={18} className="spin" />正在写入对话线程协议…</> : <>创建工作线程并生成绑定指令<ArrowRight size={18} /></>}
            </button>
            <p className="goal-note"><ShieldCheck size={14} />{bootstrap.privacy_scope}</p>
          </section>
        ) : phase === "waiting" ? (
          <section className="workspace-preview-card agent-handoff-card">
            <header className="workspace-preview-header">
              <div><span className="mini-label">Waiting for conversation binding</span><h2>把指令发送到要绑定的 AI 对话</h2><p>{bindingMode === "new_conversation" ? `请先在新的 ${agent} 对话中简单讨论接下来准备推进什么，再发送下面的指令。` : `请把下面的指令发送到已经讨论过这项工作的 ${agent} 对话。`}</p></div>
              <span className="waiting-pulse"><LoaderCircle size={18} className="spin" />等待文件</span>
            </header>
            <div className="instruction-block"><code>{instruction}</code><button type="button" className="icon-button" aria-label="复制指令" onClick={() => void copyInstruction()}><Clipboard size={17} /></button></div>
            <div className="protocol-file-list">
              <span><FileCheck2 size={16} />已生成 SKILL.md、context.md、progress.json</span>
              <span><LoaderCircle size={16} className="spin" />等待对话完成绑定并生成 bootstrap-result.json</span>
            </div>
            {bootstrapError ? <p className="goal-note warning-copy">{bootstrapError}</p> : null}
            <button type="button" className="button button-primary button-large button-wide" disabled={checkMutation.isPending} onClick={() => checkMutation.mutate()}>
              {checkMutation.isPending ? <><LoaderCircle size={18} className="spin" />正在检查…</> : <><RefreshCw size={18} />AI Agent 已生成文件，立即检查</>}
            </button>
            {bootstrap.suggested_focuses.length ? (
              <button
                type="button"
                className="button button-secondary button-wide"
                onClick={useSuggestedFocuses}
              >
                使用文件夹扫描建议继续
              </button>
            ) : null}
            <p className="goal-note">如果 AI 提示还没有明确下一步，请先继续讨论方向；FlowLens 不会用已完成内容强行填满地图。</p>
          </section>
        ) : (
          <section className="workspace-preview-card">
            <header className="workspace-preview-header">
              <div><span className="mini-label">AI Agent-generated observation map</span><h2>修改初始观察地图</h2><p>{resultSummary}</p></div>
              <span className="agent-result-chip"><Check size={15} />结构化结果已读取</span>
            </header>
            <div className="bound-folder-row"><FolderLock size={17} /><code>第一个 AI 对话 · {bootstrap.folder_path}</code></div>
            <label className="field compact-field"><span className="field-label"><ConceptTerm concept="observationJourney">观察旅程名称</ConceptTerm></span><span className="input-with-icon"><PencilLine size={17} /><input value={title} onChange={(event) => setTitle(event.target.value.slice(0, 120))} /></span></label>
            <div className="preview-section-heading">
              <span><strong><ConceptTerm concept="observationPoint">接下来要推进的观察点</ConceptTerm></strong><small>确认后仍需把每个观察点分配给具体 AI 对话</small></span>
              <button type="button" className="text-action" onClick={() => setFocuses((items) => [...items, { title: "新的观察点", description: "说明近期为什么值得关注。", next_action: "补充下一步动作。", completion_signal: "补充可观察的结束信号。", status: "not_started", attention_kind: "focus", source: "user", confidence: 1 }])}><Plus size={15} />添加</button>
            </div>
            <div className="focus-preview-list">
              {focuses.map((focus, index) => (
                <div className="focus-preview-item" key={`${index}-${focus.source || "focus"}`}>
                  <span className="focus-index">{String(index + 1).padStart(2, "0")}</span>
                  <span className="focus-preview-copy">
                    <input aria-label={`第 ${index + 1} 个观察点标题`} value={focus.title} onChange={(event) => setFocuses((items) => items.map((item, itemIndex) => itemIndex === index ? { ...item, title: event.target.value } : item))} />
                    <textarea aria-label={`第 ${index + 1} 个观察点说明`} rows={2} value={focus.description} onChange={(event) => setFocuses((items) => items.map((item, itemIndex) => itemIndex === index ? { ...item, description: event.target.value } : item))} />
                    <input aria-label={`第 ${index + 1} 个观察点下一步`} value={focus.next_action || ""} onChange={(event) => setFocuses((items) => items.map((item, itemIndex) => itemIndex === index ? { ...item, next_action: event.target.value } : item))} placeholder="下一步动作" />
                    <input aria-label={`第 ${index + 1} 个观察点结束信号`} value={focus.completion_signal || ""} onChange={(event) => setFocuses((items) => items.map((item, itemIndex) => itemIndex === index ? { ...item, completion_signal: event.target.value } : item))} placeholder="可观察的结束信号" />
                  </span>
                  <button type="button" className="icon-button" aria-label={`删除${focus.title}`} disabled={focuses.length <= 1} onClick={() => setFocuses((items) => items.filter((_, itemIndex) => itemIndex !== index))}><Trash2 size={16} /></button>
                </div>
              ))}
            </div>
            <button type="button" className="button button-primary button-large button-wide" disabled={starting || !title.trim() || !focuses.length || focuses.some((item) => !item.title.trim())} onClick={() => void startObservation()}>
              {starting ? <><LoaderCircle size={18} className="spin" />正在建立待分配地图…</> : <>确认地图并前往分配工作线程<ArrowRight size={18} /></>}
            </button>
          </section>
        )}
      </section>
    </main>
  );
}
