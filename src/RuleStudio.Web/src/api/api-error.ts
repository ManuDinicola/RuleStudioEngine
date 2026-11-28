import type { components } from './schema';

/** A problem in a canvas graph or a condition (SPEC 2 section 6.8). */
export type Problem = components['schemas']['Problem'];

/** A call that did not succeed: what the host's problem details say, as far as the answer has any. */
export class ApiError extends Error {
    override readonly name = 'ApiError';

    private constructor(
        /** The HTTP status; 0 when there was no answer. */
        readonly status: number,
        /** The problem's stable code, such as `draft-conflict`; else `http-error` or `network-error`. */
        readonly type: string,
        readonly title: string,
        /** The problems of a graph or a condition, when the answer lists them. */
        readonly problems: Problem[] | undefined,
        /** The whole body, for members such as `errors`: parsed when it is JSON, else the text. */
        readonly body: unknown,
        message: string,
    ) {
        super(message);
    }

    static async fromResponse(response: Response): Promise<ApiError> {
        const body = parse(await response.text());
        const members: Partial<Record<string, unknown>> =
            typeof body === 'object' && body !== null ? { ...body } : {};
        const title = text(members.title) ?? `HTTP ${response.status}`;
        return new ApiError(
            response.status,
            text(members.type) ?? 'http-error',
            title,
            Array.isArray(members.problems) ? (members.problems as Problem[]) : undefined,
            body,
            text(members.detail) ?? title,
        );
    }

    static network(cause: unknown): ApiError {
        const message = cause instanceof Error ? cause.message : String(cause);
        return new ApiError(0, 'network-error', message, undefined, undefined, message);
    }
}

function parse(body: string): unknown {
    try {
        return JSON.parse(body) as unknown;
    } catch {
        return body;
    }
}

function text(value: unknown): string | undefined {
    return typeof value === 'string' && value !== '' ? value : undefined;
}
