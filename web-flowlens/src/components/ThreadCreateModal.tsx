import {
  Bot,
  Check,
  Clipboard,
  Code2,
  FileJson2,
  FolderLock,
  FolderOpen,
  LoaderCircle,
  Plus,
} from "lucide-react";
import { useEffect, useState } from "react";
import { chooseWorkspaceFolder, prepareWorkThread } from "../lib/api";
import { copyText } from "../lib/clipboard";
import {
  selectActiveWorkspace,
  useFlowLensStore,
} from "../store/useFlowLensStore";
import type { CodingAgent, ConversationBindingMode } from "../types";
import { ConceptTerm } from "./ConceptTerm";
import { Modal } from "./Modal";

const agentOptions: Array<{
  name: CodingAgent;
  description: string;
  icon: typeof Code2;
}> = [
  { name: "Cursor", description: "绑定一段连续的 Cursor 对话。", icon: Code2 },
  { name: "OpenAI Codex", description: "绑定一段连续的 Codex 对话。", icon: Bot },
  { name: "Claude Code", description: "绑定一段连续的 Claude Code 对话。", icon: FileJson2 },
];

export function ThreadCreateModal({
  open,
  onClose,
}: {
  open: boolean;
  onClose: () => void;
}) {
  const workspace = useFlowLensStore(selectActiveWorkspace);
  const addWorkThread = useFlowLensStore((state) => state.addWorkThread);
  const updateWorkThread = useFlowLensStore((state) => state.updateWorkThread);
  const addNotice = useFlowLensStore((state) => state.addNotice);
  const [agent, setAgent] = useState<CodingAgent>("OpenAI Codex");
  const [title, setTitle] = useState("");
  const [folderPath, setFolderPath] = useState("");
  const [bindingMode, setBindingMode] = useState<ConversationBindingMode>(
    "existing_conversation",
  );
  const [externalContextRef, setExternalContextRef] = useState("");
  const [instruction, setInstruction] = useState("");
  const [working, setWorking] = useState(false);

  useEffect(() => {
    if (!open) return;
    setAgent(workspace?.primaryAgent || "OpenAI Codex");
    setTitle("");
    setFolderPath("");
    setBindingMode("existing_conversation");
    setExternalContextRef("");
    setInstruction("");
    setWorking(false);
  }, [open, workspace?.primaryAgent]);

  const pickFolder = async () => {
    try {
      const path = await chooseWorkspaceFolder();
      if (path) {
        setFolderPath(path);
        if (!title) setTitle(path.split(/[\\/]/).pop() || "新的工作线程");
      }
    } catch {
      addNotice({ tone: "info", title: "请手动输入文件夹路径" });
    }
  };

  const createThread = async () => {
    if (!workspace || !title.trim() || !folderPath.trim() || working) return;
    setWorking(true);
    const threadId = addWorkThread({
      title: title.trim(),
      folderPath: folderPath.trim(),
      agent,
      bindingMode,
      externalContextRef: externalContextRef.trim() || undefined,
    });
    try {
      const currentWorkspace = useFlowLensStore
        .getState()
        .workspaces.find((item) => item.workspaceId === workspace.workspaceId);
      const thread = currentWorkspace?.threads?.find(
        (item) => item.threadId === threadId,
      );
      if (!currentWorkspace || !thread) throw new Error("无法创建工作线程。");
      const result = await prepareWorkThread(currentWorkspace, thread, {
        bootstrapMode: false,
        nodes: [],
      });
      updateWorkThread(threadId, {
        status: "waiting_for_agent",
        protocolReady: true,
        instruction: result.instruction,
      });
      setInstruction(result.instruction);
      addNotice({
        tone: "success",
        title: "工作线程已创建",
        message: "把指令发送到指定 AI 对话；AI 写入绑定确认后，线程才会变为可分配状态。",
      });
    } catch (cause) {
      updateWorkThread(threadId, { status: "error" });
      addNotice({
        tone: "warning",
        title: "工作线程观察协议安装失败",
        message: cause instanceof Error ? cause.message : "无法写入 .flowlens。",
      });
    } finally {
      setWorking(false);
    }
  };

  const copyInstruction = async () => {
    if (await copyText(instruction)) {
      addNotice({ tone: "success", title: "工作线程指令已复制" });
    } else {
      addNotice({ tone: "info", title: "请手动复制指令", message: instruction });
    }
  };

  return (
    <Modal
      open={open}
      onClose={onClose}
      size="large"
      eyebrow="Work thread"
      title={instruction ? "启用工作线程" : "新增工作线程"}
      description={instruction ? "把下面的指令发送到你选择的 AI 对话。新开对话时必须创建新的 FlowLens 工作线程。" : "一个工作线程对应一段连续的 AI 对话；文件夹只是项目与协议的存放位置。"}
      footer={
        instruction ? (
          <>
            <button type="button" className="button button-ghost" onClick={onClose}>稍后完成</button>
            <button type="button" className="button button-primary" onClick={() => void copyInstruction()}><Clipboard size={16} />复制工作线程指令</button>
          </>
        ) : (
          <>
            <button type="button" className="button button-ghost" onClick={onClose}>取消</button>
            <button type="button" className="button button-primary" disabled={!title.trim() || !folderPath.trim() || working} onClick={() => void createThread()}>
              {working ? <><LoaderCircle size={16} className="spin" />正在安装观察协议…</> : <><Plus size={16} />创建工作线程</>}
            </button>
          </>
        )
      }
    >
      {instruction ? (
        <div className="binding-form">
          <div className="instruction-block"><code>{instruction}</code><button type="button" className="icon-button" aria-label="复制工作线程指令" onClick={() => void copyInstruction()}><Clipboard size={17} /></button></div>
          <p className="privacy-note"><FolderLock size={15} />移除工作线程只会停止 FlowLens 观察，不会自动删除本地观察协议文件。</p>
        </div>
      ) : (
        <div className="binding-layout workspace-binding-layout">
          <div>
            <p className="field-label"><ConceptTerm concept="aiAgent">选择 AI Agent</ConceptTerm></p>
            <div className="agent-option-grid">
              {agentOptions.map((option) => {
                const Icon = option.icon;
                const selected = agent === option.name;
                return (
                  <button key={option.name} type="button" className={`agent-option ${selected ? "selected" : ""}`} onClick={() => setAgent(option.name)}>
                    <span className="agent-option-icon"><Icon size={20} /></span>
                    <span><strong>{option.name}</strong><small>{option.description}</small></span>
                    {selected ? <Check size={18} className="agent-check" /> : null}
                  </button>
                );
              })}
            </div>
          </div>
          <div className="binding-form">
            <div className="conversation-binding-choice">
              <span className="field-label">绑定方式</span>
              <div>
                <button type="button" className={bindingMode === "existing_conversation" ? "active" : ""} onClick={() => setBindingMode("existing_conversation")}><strong>已有相关对话</strong><small>把指令发送到正在继续的对话</small></button>
                <button type="button" className={bindingMode === "new_conversation" ? "active" : ""} onClick={() => setBindingMode("new_conversation")}><strong>准备新开对话</strong><small>先讨论下一步，再发送绑定指令</small></button>
              </div>
            </div>
            <label className="field"><span className="field-label"><ConceptTerm concept="workThread">工作线程名称</ConceptTerm></span><input value={title} onChange={(event) => setTitle(event.target.value)} placeholder="例如：FlowLens 前端实现" /></label>
            <label className="field"><span className="field-label">工作文件夹</span><span className="input-with-icon"><FolderLock size={17} /><input value={folderPath} onChange={(event) => setFolderPath(event.target.value)} placeholder="C:\\Project\\flowlens" spellCheck={false} /></span></label>
            <button type="button" className="button button-secondary button-wide" onClick={() => void pickFolder()}><FolderOpen size={17} />从电脑中选择</button>
            <label className="field"><span className="field-label">AI Agent 上下文引用（可选）</span><input value={externalContextRef} onChange={(event) => setExternalContextRef(event.target.value)} placeholder="任务名、项目名或会话标识" /></label>
          </div>
        </div>
      )}
    </Modal>
  );
}
