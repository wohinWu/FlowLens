import { Check, Info, TriangleAlert, X } from "lucide-react";
import { useEffect } from "react";
import { useFlowLensStore } from "../store/useFlowLensStore";
import type { Notice } from "../types";

function ToastItem({
  notice,
  dismiss,
}: {
  notice: Notice;
  dismiss: (id: string) => void;
}) {
  useEffect(() => {
    const timer = window.setTimeout(() => dismiss(notice.id), 5200);
    return () => window.clearTimeout(timer);
  }, [dismiss, notice.id]);

  const Icon =
    notice.tone === "success"
      ? Check
      : notice.tone === "warning"
        ? TriangleAlert
        : Info;
  return (
    <div className={`toast toast-${notice.tone}`}>
      <span className="toast-icon">
        <Icon size={17} />
      </span>
      <div>
        <strong>{notice.title}</strong>
        {notice.message ? <p>{notice.message}</p> : null}
      </div>
      <button
        type="button"
        className="toast-close"
        aria-label="关闭提示"
        onClick={() => dismiss(notice.id)}
      >
        <X size={16} />
      </button>
    </div>
  );
}

export function ToastStack() {
  const notices = useFlowLensStore((state) => state.notices);
  const dismiss = useFlowLensStore((state) => state.dismissNotice);

  return (
    <div className="toast-stack" aria-live="polite">
      {notices.map((notice) => (
        <ToastItem key={notice.id} notice={notice} dismiss={dismiss} />
      ))}
    </div>
  );
}
