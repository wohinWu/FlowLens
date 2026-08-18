import { X } from "lucide-react";
import type { PropsWithChildren, ReactNode } from "react";
import { createPortal } from "react-dom";

interface ModalProps extends PropsWithChildren {
  open: boolean;
  title: string;
  eyebrow?: string;
  description?: string;
  onClose: () => void;
  footer?: ReactNode;
  size?: "small" | "medium" | "large";
}

export function Modal({
  open,
  title,
  eyebrow,
  description,
  onClose,
  footer,
  size = "medium",
  children,
}: ModalProps) {
  if (!open) return null;
  return createPortal(
    <div className="modal-backdrop" role="presentation">
      <section
        className={`modal-card modal-${size}`}
        role="dialog"
        aria-modal="true"
        aria-labelledby="modal-title"
      >
        <header className="modal-header">
          <div>
            {eyebrow ? <p className="eyebrow">{eyebrow}</p> : null}
            <h2 id="modal-title">{title}</h2>
            {description ? <p>{description}</p> : null}
          </div>
          <button
            className="icon-button"
            type="button"
            aria-label="关闭"
            onClick={onClose}
          >
            <X size={19} />
          </button>
        </header>
        <div className="modal-body">{children}</div>
        {footer ? <footer className="modal-footer">{footer}</footer> : null}
      </section>
    </div>,
    document.body,
  );
}
