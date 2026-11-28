/**
 * Every text the UI shows. English is the only language of v2; for French or Dutch, add an object of the type
 * `Strings` and choose between them here. Texts with values are functions, so that each language orders its words.
 */
const en = {
    app: {
        title: 'Rule Studio',
        loading: 'Loading…',
    },
    common: {
        close: 'Close',
    },
    session: {
        signedInAs: (name: string) => `Signed in as ${name}`,
        signedOut: 'You are not signed in.',
        signIn: 'Sign in',
        failed: 'Your account could not be read.',
    },
};

export type Strings = typeof en;

export const strings: Strings = en;
