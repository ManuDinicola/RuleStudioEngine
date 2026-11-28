import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { strings } from '@/strings';
import { renderApp } from '@/test/app';
import { json } from '@/test/server';
import { serveStudio } from '@/test/studio';

const text = strings.audit;

const events = [
    {
        id: 3,
        occurredAt: '2026-11-27T09:30:00Z',
        actor: 'pat',
        action: 'Published',
        entityType: 'RuleSet',
        entityId: 'loan',
        entityVersion: 2,
        details: { comment: 'Adds the guarantor' },
    },
    {
        id: 2,
        occurredAt: '2026-11-26T08:00:00Z',
        actor: 'quinn',
        action: 'ConditionCreated',
        entityType: 'Condition',
        entityId: 'applicant.is-adult',
        entityVersion: null,
        details: null,
    },
];

function auditPage(items: typeof events, total = items.length, page = 1) {
    return { items, total, page, pageSize: 50 };
}

/** Answers the audit query with the given page and returns the recorded requests. */
function serveAudit(answer = auditPage(events)) {
    return serveStudio({
        handle: (_request, path) => (path === '/api/v1/audit' ? json(200, answer) : undefined),
    });
}

/** The query of the last audit request. */
function lastAuditQuery(requests: Request[]) {
    const audit = requests.filter((request) => new URL(request.url).pathname === '/api/v1/audit');
    return new URL(audit.at(-1)?.url ?? '').searchParams;
}

describe('AuditPage', () => {
    it('lists the events in the order the host sends them', async () => {
        serveAudit();

        renderApp('/audit');

        const table = await screen.findByRole('table', { name: strings.nav.audit });
        const rows = within(table).getAllByRole('row');
        expect(rows).toHaveLength(3);
        expect(rows[1]).toHaveTextContent('pat');
        expect(rows[1]).toHaveTextContent('Published');
        expect(rows[1]).toHaveTextContent('Rule set');
        expect(rows[1]).toHaveTextContent('loan');
        expect(rows[1]).toHaveTextContent('v2');
        expect(rows[1]).toHaveTextContent('Adds the guarantor');
        expect(rows[2]).toHaveTextContent('quinn');
        expect(rows[2]).toHaveTextContent('applicant.is-adult');
    });

    it('sends the filters as query parameters', async () => {
        const user = userEvent.setup();
        const requests = serveAudit();
        renderApp('/audit');
        await screen.findByRole('table', { name: strings.nav.audit });

        await user.selectOptions(screen.getByLabelText(text.filters.entityType), 'RuleSet');
        await user.type(screen.getByLabelText(text.filters.entityId), 'loan');
        await user.type(screen.getByLabelText(text.filters.actor), 'pat');
        await user.type(screen.getByLabelText(text.filters.from), '2026-11-01');
        await user.type(screen.getByLabelText(text.filters.to), '2026-11-30');
        await user.click(screen.getByRole('button', { name: text.apply }));

        const query = lastAuditQuery(requests);
        expect(query.get('entityType')).toBe('RuleSet');
        expect(query.get('entityId')).toBe('loan');
        expect(query.get('actor')).toBe('pat');
        expect(query.get('from')).toBe('2026-11-01T00:00:00Z');
        expect(query.get('to')).toBe('2026-11-30T23:59:59.999Z');
        expect(query.get('page')).toBe('1');
        expect(query.get('pageSize')).toBe('50');
    });

    it('reads the filters and the page from the address', async () => {
        const requests = serveAudit(auditPage(events, 120, 2));

        renderApp('/audit?entityType=Condition&actor=quinn&page=2');

        await screen.findByRole('table', { name: strings.nav.audit });
        const query = lastAuditQuery(requests);
        expect(query.get('entityType')).toBe('Condition');
        expect(query.get('actor')).toBe('quinn');
        expect(query.get('page')).toBe('2');
        expect(query.has('entityId')).toBe(false);
    });

    it('pages through the events', async () => {
        const user = userEvent.setup();
        const requests = serveAudit(auditPage(events, 120));
        renderApp('/audit');
        await screen.findByRole('table', { name: strings.nav.audit });

        expect(screen.getByText(text.pageOf(1, 3))).toBeInTheDocument();
        expect(screen.getByRole('button', { name: text.previous })).toBeDisabled();

        await user.click(screen.getByRole('button', { name: text.next }));

        expect(lastAuditQuery(requests).get('page')).toBe('2');
        expect(await screen.findByText(text.pageOf(2, 3))).toBeInTheDocument();
    });

    it('says when no event matches', async () => {
        serveAudit(auditPage([]));

        renderApp('/audit');

        expect(await screen.findByText(text.empty)).toBeInTheDocument();
    });

    it('says when the events cannot be read', async () => {
        serveStudio({
            handle: (_request, path) =>
                path === '/api/v1/audit'
                    ? json(500, { type: 'internal', title: 'Internal Server Error' })
                    : undefined,
        });

        renderApp('/audit');

        expect(await screen.findByText(text.loadFailed)).toBeInTheDocument();
    });
});
