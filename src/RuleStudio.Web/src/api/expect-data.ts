/** The body of a call that succeeded. Failures have thrown already; a missing body is the host's mistake. */
export function expectData<T>({ data }: { data?: T }): T {
    if (data === undefined) {
        throw new Error('The answer has no body.');
    }
    return data;
}
