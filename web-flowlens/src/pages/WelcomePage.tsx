import {
  ArrowRight,
  BookOpen,
  CircleCheck,
  Eye,
  Feather,
  ShieldCheck,
} from "lucide-react";
import { useNavigate } from "react-router-dom";
import { Brand } from "../components/AppShell";
import { ConceptTerm } from "../components/ConceptTerm";
import { useFlowLensStore } from "../store/useFlowLensStore";

export function WelcomePage() {
  const navigate = useNavigate();
  const workspaces = useFlowLensStore((state) => state.workspaces);
  const loadDemoWorkspace = useFlowLensStore((state) => state.loadDemoWorkspace);
  const recent = [...workspaces].sort((a, b) => b.updatedAt - a.updatedAt)[0];

  return (
    <main className="welcome-page">
      <header className="welcome-header">
        <Brand />
        <button
          type="button"
          className="button button-ghost"
          onClick={() => navigate("/journal")}
        >
          <BookOpen size={17} />
          打开巢记
        </button>
      </header>
      <section className="welcome-hero">
        <div className="hero-copy">
          <p className="eyebrow">
            <Feather size={14} />
            Quiet workflow observatory
          </p>
          <h1>
            连接 AI Agent 的工作现场，
            <br />
            <em>把注意力留给真正需要你的时刻。</em>
          </h1>
          <p className="hero-lead">
            先授权项目文件夹，再把一段 Cursor、Codex 或 Claude Code 对话绑定为{" "}
            <ConceptTerm concept="workThread">工作线程</ConceptTerm>。由{" "}
            <ConceptTerm concept="aiAgent">AI Agent</ConceptTerm> 根据已经商量好的下一步生成
            <ConceptTerm concept="observationPoint">观察点</ConceptTerm>；分配到具体对话后，
            <ConceptTerm concept="observationMap">观察地图</ConceptTerm>才开始持续观察。
          </p>
          <div className="hero-actions">
            <button
              type="button"
              className="button button-primary button-large"
              onClick={() => navigate("/new")}
            >
              连接文件夹并绑定 AI 对话
              <ArrowRight size={18} />
            </button>
            {recent ? (
              <button
                type="button"
                className="button button-secondary button-large"
                onClick={() => {
                  useFlowLensStore
                    .getState()
                    .setActiveWorkspace(recent.workspaceId);
                  navigate("/map");
                }}
              >
                继续上次观察旅程
              </button>
            ) : (
              <button
                type="button"
                className="button button-secondary button-large"
                onClick={() => {
                  loadDemoWorkspace();
                  navigate("/map");
                }}
              >
                查看示例观察地图
              </button>
            )}
          </div>
          <p className="hero-privacy">
            <ShieldCheck size={15} />
            初始化只读取项目概要；观察开始后只监听 <code>.flowlens</code> 状态。
          </p>
        </div>
        <div className="hero-observatory" aria-label="FlowLens 工作流预览">
          <div className="observatory-glow" />
          <div className="hero-card hero-card-agents">
            <span className="mini-label">正在观察</span>
            <div className="agent-signal-list">
              <div>
                <span className="agent-monogram agent-cursor">Cu</span>
                <span>
                  <strong>Cursor</strong>
                      <small>AI 对话已绑定</small>
                </span>
                <span className="signal-pulse" />
              </div>
              <div>
                <span className="agent-monogram agent-openai-codex">Cx</span>
                <span>
                  <strong>OpenAI Codex</strong>
                  <small>当前观察点正在推进</small>
                </span>
                <Eye size={17} />
              </div>
              <div>
                <span className="agent-monogram agent-claude-code">Cl</span>
                <span>
                  <strong>Claude Code</strong>
                  <small>1 条观察线索</small>
                </span>
                <span className="candidate-dot" />
              </div>
            </div>
          </div>
          <div className="hero-map-preview">
            <span className="preview-line preview-line-a" />
            <span className="preview-line preview-line-b" />
            <span className="preview-line preview-line-c" />
            <span className="preview-hex preview-root">
              <Feather size={22} />
            </span>
            <span className="preview-hex preview-one">
              <CircleCheck size={18} />
            </span>
            <span className="preview-hex preview-two">
              <Eye size={18} />
            </span>
            <span className="preview-hex preview-three">
              <span className="bird-shadow">◒</span>
            </span>
          </div>
          <div className="hero-card hero-card-report">
            <span className="candidate-dot" />
            <span>
              <small>观察线索</small>
              <strong>这里需要你的方向选择</strong>
            </span>
            <ArrowRight size={17} />
          </div>
        </div>
      </section>
      <footer className="welcome-footer">
        <span>工作线程对应一段 AI 对话</span>
        <span>观察点描述接下来要推进什么</span>
        <span>只在值得介入时提醒</span>
      </footer>
    </main>
  );
}
