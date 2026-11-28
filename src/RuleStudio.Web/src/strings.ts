/**
 * Every text the UI shows. English is the only language of v2; for French or Dutch, add an object of the type
 * `Strings` and choose between them here. Texts with values are functions, so that each language orders its words.
 */
const dates = new Intl.DateTimeFormat('en-GB', { dateStyle: 'medium', timeStyle: 'short' });

const en = {
    app: {
        title: 'Rule Studio',
        documentTitle: (page: string) => `${page} · Rule Studio`,
        loading: 'Loading…',
    },
    common: {
        close: 'Close',
        cancel: 'Cancel',
        retry: 'Try again',
        working: 'Working…',
        none: '—',
    },
    format: {
        dateTime: (iso: string) => dates.format(new Date(iso)),
    },
    session: {
        signedOut: 'You are not signed in.',
        signIn: 'Sign in',
        signOut: 'Sign out',
        failed: 'Your account could not be read.',
    },
    roles: {
        viewer: 'Viewer',
        editor: 'Editor',
        publisher: 'Publisher',
    },
    nav: {
        label: 'Main',
        skip: 'Skip to content',
        ruleSets: 'Rule sets',
        conditions: 'Conditions',
        codeRules: 'C# rules',
        audit: 'Audit log',
    },
    problem: {
        title: 'Something went wrong',
        network: 'Rule Studio does not answer. Check your connection.',
    },
    pages: {
        editor: 'Rule set editor',
        history: 'Version history',
        version: 'Rule set version',
        notFound: 'Page not found',
        notBuilt: 'This page is not built yet.',
        notFoundText: 'There is no page at this address.',
        ruleSet: (id: string) => `Rule set ${id}`,
        ruleSetVersion: (id: string, version: string) => `Rule set ${id}, version ${version}`,
        backToRuleSets: 'Back to the rule sets',
    },
    ruleSets: {
        title: 'Rule sets',
        subtitle: 'The decisions your applications ask the rules engine for.',
        search: 'Search by name or id',
        searchPlaceholder: 'Search by name or id…',
        schemaFilter: 'Filter by context schema',
        allSchemas: 'All context schemas',
        count: (total: number) => (total === 1 ? '1 rule set' : `${total} rule sets`),
        countFiltered: (shown: number, total: number) => `${shown} of ${total} rule sets`,
        empty: 'There are no rule sets yet.',
        noMatch: 'No rule set matches these filters.',
        clearFilters: 'Clear filters',
        loadFailed: 'The rule sets could not be read.',
        columns: {
            name: 'Name',
            contextSchema: 'Context schema',
            activeVersion: 'Active version',
            draft: 'Draft',
            lastPublished: 'Last published',
            actions: 'Actions',
        },
        version: (version: number) => `v${version}`,
        notPublished: 'Not published',
        noActiveVersion: 'None active',
        noDraft: 'No draft',
        editedBy: (user: string) => `Edited by ${user}`,
        create: 'New rule set',
        newTitle: 'New rule set',
        newDescription: 'It starts as an empty canvas with only the decision.',
        fields: {
            id: 'Id',
            name: 'Name',
            description: 'Description (optional)',
            contextSchema: 'Context schema',
        },
        idHint: 'Lowercase letters and digits, joined by . or -. It cannot be changed later.',
        chooseSchema: 'Choose a context schema',
        schemasFailed: 'The context schemas could not be read.',
        submit: 'Create',
        createFailed: 'The rule set could not be created.',
        errors: {
            required: 'This field is required.',
            slug: 'Use lowercase letters and digits, joined by single dots or hyphens.',
        },
        delete: 'Delete',
        deleteLabel: (name: string) => `Delete ${name}`,
        deleteTitle: 'Delete rule set?',
        deleteDescription: (name: string) =>
            `“${name}” was never published. It is deleted with its draft and test cases. This cannot be undone.`,
        deleteFailed: 'The rule set could not be deleted.',
    },
};

export type Strings = typeof en;

export const strings: Strings = en;
