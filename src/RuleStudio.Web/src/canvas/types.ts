import type { components } from '@/api/schema';

type Schemas = components['schemas'];

export type Graph = Schemas['CanvasGraph'];
export type GraphNode = Schemas['GraphNode'];
export type GraphEdge = Schemas['GraphEdge'];
export type CodeRule = Schemas['CodeRuleResponse'];

/** One version of a condition, with the id and the name of the condition it belongs to. */
export type ConditionInfo = Pick<Schemas['ConditionDetailResponse'], 'id' | 'name'> &
    Pick<Schemas['ConditionVersionItem'], 'version' | 'match' | 'clauses'>;

/** What is known about the rules a graph refers to. A rule that is missing here is shown by its id. */
export interface Catalog {
    codeRules: CodeRule[];
    conditions: ConditionInfo[];
}

/** What a test run did, by canvas node id. */
export type Overlay = Record<string, Schemas['TestRunNode']>;
