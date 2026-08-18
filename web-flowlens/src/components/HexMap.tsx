import { Minus, Plus, RotateCcw } from "lucide-react";
import { useMemo, useRef, useState } from "react";
import { AgentBadge } from "./AgentBadge";
import { ConceptTerm } from "./ConceptTerm";
import { StatusBadge } from "./StatusBadge";
import type { ObservationPoint, WorkspaceState } from "../types";

type Axial = { q: number; r: number };
type Position = { x: number; y: number };

const directions: Axial[] = [
  { q: 1, r: 0 },
  { q: 0, r: 1 },
  { q: -1, r: 1 },
  { q: -1, r: 0 },
  { q: 0, r: -1 },
  { q: 1, r: -1 },
];

const axialKey = ({ q, r }: Axial) => `${q},${r}`;
const addAxial = (a: Axial, b: Axial, factor = 1): Axial => ({
  q: a.q + b.q * factor,
  r: a.r + b.r * factor,
});

function findFreeCell(center: Axial, occupied: Set<string>): Axial {
  for (let radius = 1; radius < 32; radius += 1) {
    let current = addAxial(center, directions[4], radius);
    for (let side = 0; side < 6; side += 1) {
      for (let step = 0; step < radius; step += 1) {
        if (!occupied.has(axialKey(current))) return current;
        current = addAxial(current, directions[side]);
      }
    }
  }
  return { q: occupied.size, r: 0 };
}

function layoutNodes(workspace: WorkspaceState): Map<string, Position> {
  const positions = new Map<string, Position>();
  const axial = new Map<string, Axial>();
  const occupied = new Set<string>(["0,0"]);
  const byId = new Map(workspace.nodes.map((node) => [node.nodeId, node]));
  axial.set(workspace.rootNodeId, { q: 0, r: 0 });
  const queue = [workspace.rootNodeId];
  while (queue.length) {
    const nodeId = queue.shift()!;
    const node = byId.get(nodeId);
    const center = axial.get(nodeId);
    if (!node || !center) continue;
    for (const childId of node.childrenIds) {
      const cell = findFreeCell(center, occupied);
      occupied.add(axialKey(cell));
      axial.set(childId, cell);
      queue.push(childId);
    }
  }
  for (const [nodeId, cell] of axial) {
    positions.set(nodeId, {
      x: 188 * (cell.q + cell.r * 0.5),
      y: -158 * cell.r,
    });
  }
  return positions;
}

function shortTitle(title: string) {
  return title.length > 13 ? `${title.slice(0, 12)}…` : title;
}

function HexPoint({
  node,
  position,
  selected,
  onSelect,
}: {
  node: ObservationPoint;
  position: Position;
  selected: boolean;
  onSelect: (nodeId: string) => void;
}) {
  return (
    <button
      type="button"
      className={`hex-node hex-${node.status} ${node.isSuggested ? "hex-suggested" : ""} ${
        selected ? "hex-selected" : ""
      }`}
      style={{ left: `calc(50% + ${position.x}px)`, top: `calc(50% + ${position.y}px)` }}
      onClick={() => onSelect(node.nodeId)}
      aria-label={`${node.title}，${node.status}`}
    >
      <span className="hex-node-inner">
        <span className="hex-node-topline">
          {node.isSuggested ? (
            <span className="bird-shadow" aria-label="系统建议">
              ◒
            </span>
          ) : node.assigneeType !== "unassigned" ? (
            <AgentBadge name={node.toolName} compact />
          ) : (
            <span className="hex-dot" />
          )}
        </span>
        <strong>{shortTitle(node.title)}</strong>
        <StatusBadge status={node.status} />
      </span>
    </button>
  );
}

export function HexMap({
  workspace,
  selectedNodeId,
  onSelect,
}: {
  workspace: WorkspaceState;
  selectedNodeId?: string;
  onSelect: (nodeId: string) => void;
}) {
  const positions = useMemo(() => layoutNodes(workspace), [workspace]);
  const [scale, setScale] = useState(0.92);
  const [pan, setPan] = useState({ x: 0, y: 0 });
  const drag = useRef<{ x: number; y: number; panX: number; panY: number }>();

  const reset = () => {
    setScale(0.92);
    setPan({ x: 0, y: 0 });
  };

  return (
    <section className="map-card" aria-label="观察地图">
      <div
        className="map-viewport"
        onWheel={(event) => {
          event.preventDefault();
          setScale((value) =>
            Math.min(1.34, Math.max(0.62, value - event.deltaY * 0.001)),
          );
        }}
        onPointerDown={(event) => {
          if ((event.target as HTMLElement).closest(".hex-node")) return;
          drag.current = {
            x: event.clientX,
            y: event.clientY,
            panX: pan.x,
            panY: pan.y,
          };
          event.currentTarget.setPointerCapture(event.pointerId);
        }}
        onPointerMove={(event) => {
          if (!drag.current) return;
          setPan({
            x: drag.current.panX + event.clientX - drag.current.x,
            y: drag.current.panY + event.clientY - drag.current.y,
          });
        }}
        onPointerUp={() => {
          drag.current = undefined;
        }}
      >
        <div className="map-grid" aria-hidden="true" />
        <div
          className="map-graph"
          style={{
            transform: `translate(${pan.x}px, ${pan.y}px) scale(${scale})`,
          }}
        >
          {workspace.nodes.flatMap((node) =>
            node.childrenIds.map((childId) => {
              const start = positions.get(node.nodeId);
              const end = positions.get(childId);
              if (!start || !end) return null;
              const dx = end.x - start.x;
              const dy = end.y - start.y;
              const length = Math.sqrt(dx * dx + dy * dy);
              const angle = Math.atan2(dy, dx) * (180 / Math.PI);
              return (
                <span
                  className="map-edge"
                  key={`${node.nodeId}-${childId}`}
                  style={{
                    left: `calc(50% + ${start.x}px)`,
                    top: `calc(50% + ${start.y}px)`,
                    width: length,
                    transform: `rotate(${angle}deg)`,
                  }}
                />
              );
            }),
          )}
          {workspace.nodes.map((node) => {
            const position = positions.get(node.nodeId);
            if (!position) return null;
            return (
              <HexPoint
                key={node.nodeId}
                node={node}
                position={position}
                selected={selectedNodeId === node.nodeId}
                onSelect={onSelect}
              />
            );
          })}
        </div>
        <div className="map-controls">
          <button
            type="button"
            className="icon-button"
            aria-label="缩小"
            onClick={() => setScale((value) => Math.max(0.62, value - 0.12))}
          >
            <Minus size={18} />
          </button>
          <span>{Math.round(scale * 100)}%</span>
          <button
            type="button"
            className="icon-button"
            aria-label="放大"
            onClick={() => setScale((value) => Math.min(1.34, value + 0.12))}
          >
            <Plus size={18} />
          </button>
          <button
            type="button"
            className="icon-button"
            aria-label="重置视图"
            onClick={reset}
          >
            <RotateCcw size={17} />
          </button>
        </div>
        <p className="map-hint">
          拖动画面 · 滚轮缩放 · 点击<ConceptTerm concept="observationPoint">观察点</ConceptTerm>查看详情
        </p>
      </div>
    </section>
  );
}
