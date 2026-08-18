import { BellRing, Bot, Check, Map, MoveRight } from "lucide-react";
import { useState } from "react";
import { Modal } from "./Modal";

const GUIDE_KEY = "flowlens-first-run-guide-v1";
const steps = [
  {
    icon: Bot,
    eyebrow: "01 · Work threads",
    title: "工作线程保存一段真实的智能助手工作",
    description: "先在列表中选择 Codex、Cursor 或 Claude Code。每段新工作只需要发送一次生成的指令。",
  },
  {
    icon: Map,
    eyebrow: "02 · Attention map",
    title: "观察地图保存你对工作的理解",
    description: "图中的条目不是聊天记录。每一项都是你希望持续留意的具体事项，并可以随想法变化而调整。",
  },
  {
    icon: BellRing,
    eyebrow: "03 · Assign & observe",
    title: "把关注事项分配给已有的实际工作",
    description: "后台会安静记录普通进展；只有等待决定、阻塞、偏移或重要分支才会提醒你。",
  },
] as const;

export function FirstRunGuide() {
  const [open, setOpen] = useState(
    () => window.localStorage.getItem(GUIDE_KEY) !== "done",
  );
  const [step, setStep] = useState(0);
  const current = steps[step];
  const Icon = current.icon;

  const dismiss = () => {
    window.localStorage.setItem(GUIDE_KEY, "done");
    setOpen(false);
  };

  return (
    <Modal
      open={open}
      onClose={dismiss}
      size="small"
      eyebrow="Quick guide"
      title="三步理解 FlowLens"
      footer={
        <>
          <button type="button" className="button button-ghost" onClick={dismiss}>跳过</button>
          <button
            type="button"
            className="button button-primary"
            onClick={() => {
              if (step === steps.length - 1) dismiss();
              else setStep((value) => value + 1);
            }}
          >
            {step === steps.length - 1 ? <><Check size={16} />开始使用</> : <>下一步<MoveRight size={16} /></>}
          </button>
        </>
      }
    >
      <div className="first-run-guide">
        <div className="guide-illustration"><span><Icon size={29} /></span><i /><i /><i /></div>
        <div className="guide-copy"><span className="mini-label">{current.eyebrow}</span><h3>{current.title}</h3><p>{current.description}</p></div>
        <div className="guide-dots" aria-label={`第 ${step + 1} 步，共 ${steps.length} 步`}>
          {steps.map((_, index) => <span key={index} className={index === step ? "active" : index < step ? "done" : ""} />)}
        </div>
      </div>
    </Modal>
  );
}
