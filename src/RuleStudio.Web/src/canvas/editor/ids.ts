const alphabet = 'abcdefghijklmnopqrstuvwxyz0123456789';

// getRandomValues, unlike randomUUID, also works on a page served over plain HTTP.
export function randomPart(): string {
    return Array.from(crypto.getRandomValues(new Uint8Array(8)), (byte) =>
        alphabet.charAt(byte % alphabet.length),
    ).join('');
}

/** An id for a new node. It stays for the life of the graph and becomes the expression node id. */
export function newNodeId(): string {
    return `n-${randomPart()}`;
}

export function newEdgeId(): string {
    return `e-${randomPart()}`;
}
