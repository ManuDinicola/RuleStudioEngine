import { BaseEdge, EdgeLabelRenderer, getBezierPath, type EdgeProps } from '@xyflow/react';
import { strings } from '@/strings';
import type { CanvasEdge } from './flow';

/** A line with the run order of the input it leads to. */
export function RankEdge({ data, markerEnd, style, ...ends }: EdgeProps<CanvasEdge>) {
    const [path, x, y] = getBezierPath(ends);
    return (
        <>
            <BaseEdge id={ends.id} path={path} markerEnd={markerEnd} style={style} />
            {data?.rank !== undefined && (
                <EdgeLabelRenderer>
                    <span
                        title={strings.canvas.rank(data.rank)}
                        className="absolute flex size-5 items-center justify-center rounded-full border border-slate-400 bg-white text-[11px] font-semibold text-slate-700"
                        style={{ transform: `translate(-50%, -50%) translate(${x}px, ${y}px)` }}
                    >
                        {data.rank}
                    </span>
                </EdgeLabelRenderer>
            )}
        </>
    );
}
