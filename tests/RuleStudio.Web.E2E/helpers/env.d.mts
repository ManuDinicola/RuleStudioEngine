export declare const project: string;
export declare const ports: { studio: string; fourEyes: string; engine: string };
export declare const urls: { studio: string; fourEyes: string; engine: string };
export declare const repositoryRoot: string;
export declare function composeArgs(...args: string[]): string[];
export declare function composeEnv(): NodeJS.ProcessEnv;
export declare function waitUntilReady(url: string, seconds?: number): Promise<void>;
