import { autoLayout, needsLayout } from '@/canvas/layout';
import type { ConditionInfo, Graph, GraphEdge, GraphNode } from '@/canvas/types';
import { strings } from '@/strings';
import { newEdgeId, newNodeId } from './ids';

const text = strings.json.errors;

// The limits of the host (GraphShapeCheck).
const maxItems = 1000;
const maxIdLength = 64;
const operators = ['and', 'or', 'xor', 'not'];
const modes = ['ShortCircuit', 'Full'];

/** A condition that a definition carries inline. The graph only keeps its id and version. */
export type InlineCondition = Pick<ConditionInfo, 'id' | 'version' | 'match' | 'clauses'>;

export interface Imported {
    graph: Graph;
    conditions: InlineCondition[];
}

type Members = Partial<Record<string, unknown>>;

function fail(message: string): never {
    throw new Error(message);
}

function object(value: unknown, where: string): Members {
    return typeof value === 'object' && value !== null && !Array.isArray(value)
        ? value
        : fail(text.object(where));
}

function list(value: unknown, where: string): unknown[] {
    if (!Array.isArray(value)) {
        return fail(text.list(where));
    }
    return value.length > maxItems ? fail(text.tooMany(where, maxItems)) : value;
}

function word(value: unknown, where: string): string {
    return typeof value === 'string' && value.trim() !== '' ? value : fail(text.text(where));
}

function id(value: unknown, where: string): string {
    const read = word(value, where);
    return read.length > maxIdLength ? fail(text.idTooLong(where, maxIdLength)) : read;
}

function whole(value: unknown, where: string): number {
    return typeof value === 'number' && Number.isInteger(value) && Math.abs(value) < 2 ** 31
        ? value
        : fail(text.whole(where));
}

function oneOf(value: unknown, allowed: readonly string[], where: string): string {
    return typeof value === 'string' && allowed.includes(value)
        ? value
        : fail(text.oneOf(where, allowed.join(', ')));
}

function unique(ids: readonly string[]) {
    const seen = new Set<string>();
    for (const one of ids) {
        if (seen.has(one)) {
            fail(text.duplicate(one));
        }
        seen.add(one);
    }
}

function schema(value: unknown, expected: string): string {
    const read = word(value, 'contextSchema');
    return read === expected ? read : fail(text.otherSchema(read, expected));
}

function parameters(value: unknown, where: string): { parameters?: GraphNode['parameters'] } {
    return value === undefined || value === null ? {} : { parameters: object(value, where) };
}

function readNode(value: unknown, where: string): GraphNode {
    const node = object(value, where);
    const { x, y } = object(node.position, `${where}.position`);
    if (typeof x !== 'number' || typeof y !== 'number' || !Number.isFinite(x + y)) {
        return fail(text.position(`${where}.position`));
    }
    const base = { id: id(node.id, `${where}.id`), position: { x, y } };
    const type = oneOf(node.type, ['decision', 'gate', 'condition', 'codeRule'], `${where}.type`);
    switch (type) {
        case 'gate':
            return {
                ...base,
                type,
                operator: oneOf(node.operator, operators, `${where}.operator`),
            };
        case 'condition': {
            const reference = object(node.condition, `${where}.condition`);
            const version = whole(reference.version, `${where}.condition.version`);
            return {
                ...base,
                type,
                condition: { id: word(reference.id, `${where}.condition.id`), version },
            };
        }
        case 'codeRule':
            return {
                ...base,
                type,
                rule: word(node.rule, `${where}.rule`),
                ...parameters(node.parameters, `${where}.parameters`),
            };
        default:
            return { ...base, type };
    }
}

/** A graph as the editor exports it. Only what the format knows is taken over. */
function readGraph(source: Members, contextSchema: string): Graph {
    if (source.schemaVersion !== 1) {
        fail(text.schemaVersion);
    }
    const nodes = list(source.nodes, 'nodes').map((node, index) =>
        readNode(node, `nodes[${String(index)}]`),
    );
    unique(nodes.map((node) => node.id));
    const decisions = nodes.filter((node) => node.type === 'decision');
    if (decisions.length !== 1 || decisions[0]?.id !== 'decision') {
        fail(text.decision);
    }
    const known = new Set(nodes.map((node) => node.id));
    const edges = list(source.edges, 'edges').map((value, index): GraphEdge => {
        const where = `edges[${String(index)}]`;
        const edge = object(value, where);
        const end = (member: 'source' | 'target') => {
            const node = word(edge[member], `${where}.${member}`);
            return known.has(node) ? node : fail(text.missingNode(`${where}.${member}`, node));
        };
        return {
            id: id(edge.id, `${where}.id`),
            source: end('source'),
            target: end('target'),
            ...(edge.order === undefined || edge.order === null
                ? {}
                : { order: whole(edge.order, `${where}.order`) }),
        };
    });
    unique(edges.map((edge) => edge.id));
    return {
        schemaVersion: 1,
        contextSchema: schema(source.contextSchema, contextSchema),
        evaluationMode: oneOf(source.evaluationMode, modes, 'evaluationMode'),
        nodes,
        edges,
    };
}

const membersOf = (kind: string) => {
    const own: Partial<Record<string, string[]>> = {
        rule: ['rule', 'parameters'],
        condition: ['condition'],
    };
    return ['kind', 'id', 'order', ...(own[kind] ?? ['children'])];
};

/** A SPEC 1 rule-set definition, read like the host's import (ExpressionImporter). */
function readDefinition(source: Members, contextSchema: string): Imported {
    const nodes: GraphNode[] = [{ id: 'decision', type: 'decision', position: { x: 0, y: 0 } }];
    const edges: GraphEdge[] = [];
    const conditions: InlineCondition[] = [];
    // A stack instead of recursion: the text may nest deeper than the browser's stack.
    const pending: { value: unknown; where: string; parent: string; order?: number }[] = [
        { value: source.expression, where: 'expression', parent: 'decision' },
    ];
    for (let item = pending.pop(); item; item = pending.pop()) {
        const { where, parent, order } = item;
        const expression = object(item.value, where);
        const kind = oneOf(expression.kind, ['rule', 'condition', ...operators], `${where}.kind`);
        const allowed = membersOf(kind);
        const unknown = Object.keys(expression).find((member) => !allowed.includes(member));
        if (unknown !== undefined) {
            fail(text.unknown(`${where}.${unknown}`));
        }
        const nodeId = expression.id === undefined ? newNodeId() : id(expression.id, `${where}.id`);
        const base = { id: nodeId, position: { x: 0, y: 0 } };
        edges.push({
            id: newEdgeId(),
            source: nodeId,
            target: parent,
            ...(order === undefined ? {} : { order }),
        });

        if (kind === 'rule') {
            nodes.push({
                ...base,
                type: 'codeRule',
                rule: word(expression.rule, `${where}.rule`),
                ...parameters(expression.parameters, `${where}.parameters`),
            });
        } else if (kind === 'condition') {
            const inline = object(expression.condition, `${where}.condition`);
            const reference = {
                id: word(inline.id, `${where}.condition.id`),
                version: whole(inline.version, `${where}.condition.version`),
            };
            conditions.push({
                ...reference,
                match: word(inline.match, `${where}.condition.match`),
                clauses: list(inline.clauses, `${where}.condition.clauses`),
            });
            nodes.push({ ...base, type: 'condition', condition: reference });
        } else {
            nodes.push({ ...base, type: 'gate', operator: kind });
            const children = list(expression.children, `${where}.children`);
            if (nodes.length + pending.length + children.length > maxItems) {
                fail(text.tooMany('expression', maxItems - 1));
            }
            const sorted = children.map((value, index) => {
                const place = `${where}.children[${String(index)}]`;
                const key = whole(object(value, place).order, `${place}.order`);
                return { value, where: place, key };
            });
            sorted.sort((a, b) => a.key - b.key);
            if (sorted.some((child, index) => child.key === sorted[index + 1]?.key)) {
                fail(text.sameOrder(`${where}.children`));
            }
            // Pushed last first, so that the nodes are listed in run order.
            pending.push(
                ...sorted
                    .map((child, index) => ({
                        value: child.value,
                        where: child.where,
                        parent: nodeId,
                        order: (index + 1) * 10,
                    }))
                    .reverse(),
            );
        }
    }
    unique(nodes.map((node) => node.id));
    return {
        graph: {
            schemaVersion: 1,
            contextSchema: schema(source.contextSchema, contextSchema),
            evaluationMode: oneOf(source.evaluationMode ?? 'ShortCircuit', modes, 'evaluationMode'),
            nodes,
            edges,
        },
        conditions,
    };
}

/**
 * Reads a graph, or a SPEC 1 definition, for a rule set of `contextSchema`. A graph without positions is laid out.
 * Throws an `Error` that says what is wrong. What the host's validation reports, such as a cycle or an unknown rule,
 * is taken over.
 */
export function readImport(json: string, contextSchema: string): Imported {
    let parsed: unknown;
    try {
        parsed = JSON.parse(json);
    } catch {
        return fail(text.notJson);
    }
    const source = object(parsed, 'JSON');
    let imported: Imported;
    if ('nodes' in source && 'edges' in source) {
        imported = { graph: readGraph(source, contextSchema), conditions: [] };
    } else if ('expression' in source) {
        imported = readDefinition(source, contextSchema);
    } else {
        return fail(text.format);
    }
    const { graph } = imported;
    return needsLayout(graph) ? { ...imported, graph: autoLayout(graph) } : imported;
}
