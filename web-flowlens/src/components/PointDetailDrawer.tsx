import {
  Binoculars,
  Bot,
  FolderLock,
  GitBranchPlus,
  PencilLine,
  Plus,
  Trash2,
  X,
} from "lucide-react";
import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import { statusLabel } from "../lib/labels";
import {
  selectActiveWorkspace,
  useFlowLensStore,
} from "../store/useFlowLensStore";
import { AgentBadge } from "./AgentBadge";
import { AgentBindingModal } from "./AgentBindingModal";
import { ConceptTerm } from "./ConceptTerm";
import { ManualSightingModal } from "./ManualSightingModal";
import { StatusBadge } from "./StatusBadge";

export function PointDetailDrawer({
  nodeId,
  onClose,
}: {
  nodeId?: string;
  onClose: () => void;
}) {
  const navigate = useNavigate();
  const workspace = useFlowLensStore(selectActiveWorkspace);
  const updateNode = useFlowLensStore((state) => state.updateNode);
  const deleteNode = useFlowLensStore((state) => state.deleteNode);
  const expandNode = useFlowLensStore((state) => state.expandNode);
  const addChildNode = useFlowLensStore((state) => state.addChildNode);
  const node = workspace?.nodes.find((item) => item.nodeId === nodeId);
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [bindingOpen, setBindingOpen] = useState(false);
  const [manualOpen, setManualOpen] = useState(false);

  useEffect(() => {
    setTitle(node?.title || "");
    setDescription(node?.description || "");
  }, [node]);

  if (!node) return null;
  const relatedThreads = (workspace?.threads || []).filter((thread) =>
    node.threadIds?.includes(thread.threadId),
  );
  const assignee =
    node.assigneeType !== "unassigned" || relatedThreads.length > 0;
  const commit = () => {
    const trimmed = title.trim();
    if (!trimmed) {
      setTitle(node.title);
      return;
    }
    if (trimmed !== node.title || description !== (node.description || "")) {
      updateNode(node.nodeId, { title: trimmed, description });
    }
  };

  return (
    <>
      <aside className="detail-drawer" aria-label="观察点详情">
        <header className="detail-header">
          <div>
            <p className="eyebrow">Observation point</p>
            <h2><ConceptTerm concept="observationPoint">观察点详情</ConceptTerm></h2>
          </div>
          <button
            type="button"
            className="icon-button"
            aria-label="关闭详情"
            onClick={onClose}
          >
            <X size={19} />
          </button>
        </header>
        <div className="detail-scroll">
          {node.isSuggested ? (
            <div className="suggested-banner">
              <span className="bird-shadow">◒</span>
              <span>
                <strong>这是系统建议的观察点</strong>
                它来自观察旅程概要，可以随时修改。
              </span>
            </div>
          ) : null}
          <div className="detail-status-row">
            <StatusBadge status={node.status} />
            <span>{statusLabel[node.status]}</span>
          </div>
          <label className="field detail-title-field">
            <span className="field-label">
              标题 <PencilLine size={13} />
            </span>
            <input
              value={title}
              readOnly={!node.isLeaf}
              onChange={(event) => setTitle(event.target.value)}
              onBlur={commit}
            />
          </label>
          {node.nextAction || node.completionSignal ? (
            <div className="observation-action-card">
              <span><strong>下一步动作</strong>{node.nextAction || "等待与 AI 明确下一步"}</span>
              <span><strong>可观察的结束信号</strong>{node.completionSignal || "等待补充"}</span>
            </div>
          ) : null}
          <label className="field">
            <span className="field-label">观察说明</span>
            <textarea
              rows={5}
              value={description}
              readOnly={!node.isLeaf}
              onChange={(event) => setDescription(event.target.value)}
              onBlur={commit}
              placeholder="补充为什么这个事项值得关注，以及最近发生了什么"
            />
          </label>

          <div className="detail-section">
            <div className="section-heading">
              <div>
                <span className="field-label">协作来源</span>
                <strong>
                  {relatedThreads.length
                    ? `${relatedThreads.length} 个负责的工作线程`
                    : assignee
                      ? node.toolName || "手动记录"
                      : "尚未连接"}
                </strong>
              </div>
              {assignee ? <AgentBadge name={node.toolName} compact /> : null}
            </div>
            {assignee ? (
              relatedThreads.length ? (
                <div className="thread-detail-list">
                  {relatedThreads.map((thread) => (
                    <div className="thread-summary" key={thread.threadId}>
                      <FolderLock size={15} />
                      <span>
                        <strong>{thread.agent} · {thread.title}</strong>
                        <small title={thread.folderPath}>{thread.folderPath}</small>
                      </span>
                      <span className={thread.protocolReady && thread.status !== "error" ? "dot-online" : "dot-waiting"} />
                    </div>
                  ))}
                </div>
              ) : (
                <div className="thread-summary">
                  <span className="dot-waiting" />
                  <span>由你手动提交观察线索</span>
                </div>
              )
            ) : (
              <p className="muted-copy">
                这个观察点还没有负责人；请从已有工作线程中选择。
              </p>
            )}
          </div>

          {node.isLeaf ? (
            <>
              <div className="detail-primary-actions">
                <button
                  type="button"
                  className="button button-primary"
                  onClick={() => setBindingOpen(true)}
                >
                  <Bot size={17} />
                  分配到具体 AI 对话线程
                </button>
                <button
                  type="button"
                  className="button button-secondary"
                  onClick={() => setManualOpen(true)}
                >
                  <Plus size={17} />
                  手动添加观察线索
                </button>
              </div>
              <button
                type="button"
                className="telescope-entry"
                disabled={!assignee}
                onClick={() => navigate(`/telescope/${node.nodeId}`)}
              >
                <span className="telescope-entry-icon">
                  <Binoculars size={21} />
                </span>
                <span>
                  <strong><ConceptTerm concept="telescope" focusable={false}>进入望远镜</ConceptTerm></strong>
                  <small>
                    {assignee
                      ? "以安静画面查看是否出现值得处理的变化"
                      : "请先选择协作来源"}
                  </small>
                </span>
              </button>
            </>
          ) : (
            <button
              type="button"
              className="button button-secondary button-wide"
              onClick={() => addChildNode(node.nodeId)}
            >
              <Plus size={17} />
              添加子观察点
            </button>
          )}
        </div>
        {node.isLeaf && node.nodeId !== workspace?.rootNodeId ? (
          <footer className="detail-footer">
            <button
              type="button"
              className="text-action"
              onClick={() => {
                expandNode(node.nodeId);
              }}
            >
              <GitBranchPlus size={16} />
              拆分为子路线
            </button>
            <button
              type="button"
              className="text-action danger"
              onClick={() => {
                if (window.confirm(`删除观察点“${node.title}”？`)) {
                  deleteNode(node.nodeId);
                  onClose();
                }
              }}
            >
              <Trash2 size={16} />
              删除
            </button>
          </footer>
        ) : null}
      </aside>
      <AgentBindingModal
        node={node}
        open={bindingOpen}
        onClose={() => setBindingOpen(false)}
      />
      <ManualSightingModal
        node={node}
        open={manualOpen}
        onClose={() => setManualOpen(false)}
      />
    </>
  );
}
