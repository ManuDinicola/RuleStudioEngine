import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { json, me, serve } from '@/test/server';
import { App } from './App';
import { strings } from './strings';

describe('App', () => {
    it('says who is signed in', async () => {
        serve(() => json(200, me));

        render(<App />);

        expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(strings.app.title);
        expect(await screen.findByText(strings.session.signedInAs('ann'))).toBeInTheDocument();
    });

    it('offers to sign in when nobody is signed in', async () => {
        serve(() => json(401, { type: 'unauthorized', title: 'Unauthorized' }));

        render(<App />);

        expect(await screen.findByRole('link', { name: strings.session.signIn })).toHaveAttribute(
            'href',
            '/auth/login?returnUrl=%2F',
        );
    });

    it('says why the user could not be read', async () => {
        serve(() =>
            json(403, { type: 'forbidden', title: 'Forbidden', detail: 'No Studio role.' }),
        );

        render(<App />);

        expect(await screen.findByRole('alert')).toHaveTextContent('No Studio role.');
    });
});
