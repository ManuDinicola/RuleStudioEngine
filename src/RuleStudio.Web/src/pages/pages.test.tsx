import { screen, within } from '@testing-library/react';
import { beforeEach, describe, expect, it } from 'vitest';
import { renderApp } from '@/test/app';
import { stubCanvas } from '@/test/canvas';
import { adult, codeRules, example } from '@/test/graph';
import { json } from '@/test/server';
import { ruleSet, serveStudio } from '@/test/studio';

const detail = {
    ...ruleSet('loan', { name: 'Loan eligibility', activeVersion: 2 }),
    versions: [
        {
            version: 2,
            status: 'Published',
            publishedBy: 'pat',
            publishedAt: '2026-11-20T10:00:00Z',
            comment: 'Adds the guarantor',
            broken: true,
        },
        {
            version: 1,
            status: 'Retired',
            publishedBy: 'quinn',
            publishedAt: '2026-11-01T10:00:00Z',
            comment: 'First version',
            broken: false,
        },
    ],
};

const draft = {
    graph: example,
    basedOnVersion: 2,
    updatedAt: '2026-11-21T10:00:00Z',
    updatedBy: 'eve',
    exists: true,
};

function serve(over: { draft?: object } = {}) {
    return serveStudio({
        handle: (_, path) => {
            switch (path) {
                case '/api/v1/catalog/code-rules':
                    return json(200, codeRules);
                case '/api/v1/rule-sets/loan':
                    return json(200, detail);
                case '/api/v1/rule-sets/loan/draft':
                    return json(200, over.draft ?? draft);
                case '/api/v1/conditions/applicant.is-adult':
                    return json(200, { id: adult.id, name: adult.name, versions: [adult] });
                default:
                    return undefined;
            }
        },
    });
}

beforeEach(stubCanvas);

describe('C# rules page', () => {
    it('lists the rules with a lock, parameters, usage and deprecation', async () => {
        serve();
        renderApp('/code-rules');
        const row = async (name: string) =>
            (await screen.findByRole('rowheader', { name: new RegExp(name) })).parentElement ??
            document.body;

        const country = within(await row('Country in list'));
        expect(country.getByRole('img', { name: /locked/i })).toBeInTheDocument();
        expect(country.getByText('applicant.country-in')).toBeInTheDocument();
        expect(country.getByText('countries')).toBeInTheDocument();
        expect(country.getByText(/list of string, required/)).toBeInTheDocument();
        expect(country.getByText('2 rule sets')).toBeInTheDocument();
        expect(country.queryByText('Deprecated')).not.toBeInTheDocument();

        const guarantor = within(await row('Has guarantor'));
        expect(guarantor.getByText('Deprecated')).toBeInTheDocument();
        expect(guarantor.getByText('No parameters')).toBeInTheDocument();
    });
});

describe('rule set page', () => {
    it('shows the draft as a graph with its formula', async () => {
        serve();
        renderApp('/rule-sets/loan');
        expect(
            await screen.findByRole('heading', { name: 'Loan eligibility' }),
        ).toBeInTheDocument();
        expect(await screen.findByText('applicant.age >= 18')).toBeInTheDocument();
        expect(screen.getByText(/Draft, based on v2/)).toBeInTheDocument();
        expect(
            screen.getByText(
                'applicant.is-adult AND (country-in(BE, LU, NL) OR has-guarantor) AND NOT is-blacklisted',
            ),
        ).toBeInTheDocument();
        expect(screen.getByRole('link', { name: 'Version history' })).toHaveAttribute(
            'href',
            '/rule-sets/loan/history',
        );
    });

    it('says when the graph is the active version', async () => {
        serve({ draft: { ...draft, exists: false, updatedAt: null, updatedBy: null } });
        renderApp('/rule-sets/loan');
        expect(await screen.findByText('Active version v2, no draft')).toBeInTheDocument();
    });
});

describe('history page', () => {
    it('lists the versions with status, publisher, comment and broken', async () => {
        serve();
        renderApp('/rule-sets/loan/history');
        const table = await screen.findByRole('table', { name: 'Version history' });
        const [, second, first] = within(table).getAllByRole('row');
        expect(second).toHaveTextContent(/v2.*Published.*Broken.*pat.*Adds the guarantor/);
        expect(first).toHaveTextContent(/v1.*Retired.*quinn.*First version/);
        expect(first).not.toHaveTextContent('Broken');
    });
});
