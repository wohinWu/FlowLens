import { useId, type ReactNode } from "react";

export const conceptGlossary = {
  observationJourney: {
    label: "观察旅程",
    description: "你想长期跟进的一整项工作，可跨越多个文件夹和多次智能协作。",
  },
  workThread: {
    label: "工作线程",
    description: "一段连续的 AI 对话上下文；它引用工作文件夹，但不等同于文件夹。",
  },
  observationPoint: {
    label: "观察点",
    description: "接下来准备推进或持续留意的事项；分配给具体 AI 对话后才能被观察。",
  },
  observationClue: {
    label: "观察线索",
    description: "一条值得你看一眼的变化，例如阻塞、转向或阶段成果。",
  },
  aiAgent: {
    label: "AI Agent",
    description: "你正在使用的 Cursor、OpenAI Codex 或 Claude Code。",
  },
  observationMap: {
    label: "观察地图",
    description: "把当前工作中的关注事项和它们的关系放在一起看的页面。",
  },
  observationEvents: {
    label: "观察事件",
    description: "集中查看和处理重要变化提醒的页面。",
  },
  connectionState: {
    label: "连接状态",
    description: "说明某项连接目前是接通、正在连接还是已经断开。",
  },
  pauseScope: {
    label: "暂停范围",
    description: "说明暂停影响的是后台工作、当前画面刷新，还是某项关注内容。",
  },
  possibleComplete: {
    label: "可能完成",
    description: "智能助手判断某项工作也许已经结束，但还需要你决定。",
  },
  completed: {
    label: "已完成",
    description: "你已经确认某项工作可以结束。",
  },
  laterReminder: {
    label: "稍后再提醒",
    description: "先保留这条变化，等你方便时再处理；目前不会定时弹出通知。",
  },
  nestJournal: {
    label: "巢记",
    description: "按整项工作保存的重要处理结果、完成记录和日期。",
  },
  telescope: {
    label: "望远镜",
    description: "用安静画面显示某项工作是否出现值得你查看的变化。",
  },
} as const;

export type ConceptKey = keyof typeof conceptGlossary;

export function ConceptTerm({
  concept,
  children,
  className = "",
  focusable = true,
}: {
  concept: ConceptKey;
  children?: ReactNode;
  className?: string;
  focusable?: boolean;
}) {
  const tooltipId = useId();
  const entry = conceptGlossary[concept];

  return (
    <span
      className={`concept-term ${className}`.trim()}
      tabIndex={focusable ? 0 : undefined}
      aria-describedby={tooltipId}
    >
      <span className="concept-term-label">{children ?? entry.label}</span>
      <span className="concept-tooltip" id={tooltipId} role="tooltip">
        {entry.description}
      </span>
    </span>
  );
}
