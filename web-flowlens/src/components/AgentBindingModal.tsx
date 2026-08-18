import { Bot, Check, CircleUserRound, ExternalLink, RadioTower } from "lucide-react";
import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import { prepareWorkThread } from "../lib/api";
import { copyText } from "../lib/clipboard";
import {
  activeThreadAssignments,
  selectActiveWorkspace,
  useFlowLensStore,
} from "../store/useFlowLensStore";
import type { ObservationPoint } from "../types";
import { AgentBadge } from "./AgentBadge";
import { Modal } from "./Modal";

export function AgentBindingModal({
  node,
  open,
  onClose,
}: {
  node?: ObservationPoint;
  open: boolean;
  onClose: () => void;
}) {
  const navigate = useNavigate();
  const workspace = useFlowLensStore(selectActiveWorkspace);
  const assignThreadToNode = useFlowLensStore((state) => state.assignThreadToNode);
  const updateWorkThread = useFlowLensStore((state) => state.updateWorkThread);
  const bindManual = useFlowLensStore((state) => state.bindManual);
  const addNotice = useFlowLensStore((state) => state.addNotice);
  const [selected, setSelected] = useState("");
  const [working, setWorking] = useState(false);

  const assignments = workspace ? activeThreadAssignments(workspace) : [];
  const currentAssignment = assignments.find(
    (assignment) => assignment.nodeId === node?.nodeId && assignment.role === "primary",
  );
  const availableThreads = (workspace?.threads || []).filter(
    (thread) => thread.status !== "archived" && thread.status !== "error",
  );

  useEffect(() => {
    if (!open || !node) return;
    setSelected(
      currentAssignment?.threadId ||
        (node.assigneeType === "user" ? "manual" : ""),
    );
    setWorking(false);
  }, [open, node, currentAssignment?.threadId]);

  const applyAssignment = async () => {
    if (!workspace || !node || working) return;
    setWorking(true);
    if (selected === "manual") {
      assignThreadToNode(node.nodeId, undefined);
      bindManual(node.nodeId);
      addNotice({ tone: "success", title: "这个观察点已改为手动观察" });
      setWorking(false);
      onClose();
      return;
    }
    assignThreadToNode(node.nodeId, selected || undefined);
    if (!selected) {
      addNotice({ tone: "info", title: "已取消负责的工作线程" });
      setWorking(false);
      onClose();
      return;
    }
    if (workspace.isDemo) {
      addNotice({ tone: "success", title: "演示观察点的工作线程已更新" });
      setWorking(false);
      onClose();
      return;
    }
    try {
      const currentWorkspace = useFlowLensStore
        .getState()
        .workspaces.find((item) => item.workspaceId === workspace.workspaceId);
      const thread = currentWorkspace?.threads?.find(
        (item) => item.threadId === selected,
      );
      if (!currentWorkspace || !thread) throw new Error("找不到所选工作线程。");
      const nodes = currentWorkspace.nodes.filter((item) =>
        thread.nodeIds.includes(item.nodeId),
      );
      const result = await prepareWorkThread(currentWorkspace, thread, {
        bootstrapMode: false,
        nodes,
      });
      updateWorkThread(thread.threadId, {
        protocolReady: true,
        status: "active",
        bindingStatus: "bound",
        instruction: result.instruction,
      });
      if (await copyText(result.instruction)) {
        addNotice({
          tone: "success",
          title: "观察点已分配，同步指令已复制",
          message: `请把同步指令发送到对话“${thread.title}”，让 AI 重新读取最新 node_id。`,
        });
      } else {
        addNotice({
          tone: "info",
          title: "观察点已分配，请同步原 AI 对话",
          message: result.instruction,
        });
      }
    } catch (cause) {
      addNotice({
        tone: "warning",
        title: "分配已保存，工作线程上下文稍后同步",
        message: cause instanceof Error ? cause.message : "本地服务暂时离线。",
      });
    } finally {
      setWorking(false);
      onClose();
    }
  };

  return (
    <Modal
      open={open}
      onClose={onClose}
      size="medium"
      eyebrow="Work thread assignment"
      title="指定负责的工作线程"
      description="这里的条目表示你想持续留意的事项；请选择由哪一段实际工作负责推进，重要变化会单独提醒你。"
      footer={
        <>
          <button type="button" className="button button-ghost" onClick={onClose}>取消</button>
          <button type="button" className="button button-primary" disabled={working} onClick={() => void applyAssignment()}>{working ? "正在同步…" : "保存分配"}</button>
        </>
      }
    >
      <div className="thread-assignment-options">
        <button type="button" className={`thread-assignment-option ${selected === "" ? "selected" : ""}`} onClick={() => setSelected("")}>
          <span className="thread-assignment-icon"><RadioTower size={19} /></span>
          <span><strong>暂不分配</strong><small>保留在观察地图中，等实际工作开始后再指定工作线程。</small></span>
          {selected === "" ? <Check size={17} /> : null}
        </button>
        {availableThreads.map((thread) => {
          const selectedThread = selected === thread.threadId;
          const assignable =
            thread.bindingStatus === "bound" ||
            ["active", "paused", "needs_assignment"].includes(thread.status);
          return (
            <button key={thread.threadId} type="button" disabled={!assignable} className={`thread-assignment-option ${selectedThread ? "selected" : ""}`} onClick={() => setSelected(thread.threadId)}>
              <AgentBadge name={thread.agent} compact />
               <span><strong>{thread.title}</strong><small>{assignable ? `${thread.agent} · ${thread.folderPath}` : "请先在工作线程列表中把指令交给 AI Agent"}</small></span>
              {selectedThread ? <Check size={17} /> : null}
            </button>
          );
        })}
        <button type="button" className={`thread-assignment-option ${selected === "manual" ? "selected" : ""}`} onClick={() => setSelected("manual")}>
          <span className="thread-assignment-icon"><CircleUserRound size={19} /></span>
          <span><strong>由我手动推进</strong><small>观察点保留在观察地图中，不分配工作线程。</small></span>
          {selected === "manual" ? <Check size={17} /> : null}
        </button>
      </div>
      {!availableThreads.length ? (
        <button type="button" className="manual-link-card" onClick={() => { onClose(); navigate("/threads"); }}>
          <Bot size={20} /><span><strong>还没有可用的工作线程</strong><small>前往工作线程列表连接真实工作上下文。</small></span><ExternalLink size={16} />
        </button>
      ) : null}
    </Modal>
  );
}
