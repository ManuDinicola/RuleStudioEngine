import { render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it } from 'vitest';
import { stubCanvas } from '@/test/canvas';
import { catalog, example } from '@/test/graph';
import { GraphView } from './GraphView';

describe('GraphView', () => {
    beforeEach(stubCanvas);

    it('draws every node with its badge and summary', () => {
        render(<GraphView graph={example} catalog={catalog} title="Loan eligibility" readOnly />);
        expect(screen.getByText('Loan eligibility')).toBeInTheDocument();
        expect(screen.getByText('IF')).toBeInTheDocument();
        expect(screen.getByText('applicant.age >= 18')).toBeInTheDocument();
        expect(screen.getAllByText('C#')).toHaveLength(3);
        expect(screen.getAllByRole('img', { name: /locked/i, hidden: true })).toHaveLength(3);
        expect(screen.getByText('countries: BE, LU, NL')).toBeInTheDocument();
        expect(screen.getByText('Deprecated')).toBeInTheDocument();
        for (const operator of ['AND', 'OR', 'NOT']) {
            expect(screen.getByText(operator)).toBeInTheDocument();
        }
    });

    it('shows a test overlay with the decision and the reasons', () => {
        render(
            <GraphView
                graph={example}
                catalog={catalog}
                title="Loan"
                readOnly
                overlay={{
                    decision: { nodeId: 'decision', result: 'NotSatisfied' },
                    'n-adult': { nodeId: 'n-adult', result: 'Skipped', reason: 'not run' },
                }}
            />,
        );
        expect(screen.getByText('FALSE')).toBeInTheDocument();
        const reason = screen.getByRole('tooltip', { hidden: true });
        expect(reason).toHaveTextContent('not run');
        expect(reason.closest('[data-result]')).toHaveAttribute('data-result', 'Skipped');
        expect(screen.getByText('Skipped')).toBeInTheDocument();
    });
});
