import { CodeRuleNode } from './nodes/CodeRuleNode';
import { ConditionNode } from './nodes/ConditionNode';
import { DecisionNode } from './nodes/DecisionNode';
import { GateNode } from './nodes/GateNode';
import { RankEdge } from './RankEdge';

/** The components of the node and edge types of a canvas graph. Constant, as React Flow wants them. */
export const nodeTypes = {
    decision: DecisionNode,
    gate: GateNode,
    condition: ConditionNode,
    codeRule: CodeRuleNode,
};

export const edgeTypes = { rank: RankEdge };
