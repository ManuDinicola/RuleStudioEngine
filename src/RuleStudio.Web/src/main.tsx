import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { createBrowserRouter } from 'react-router';
import { App } from './app/App';
import { createQueryClient } from './app/query-client';
import { routes } from './app/routes';
import './index.css';

const root = document.getElementById('root');
if (!root) {
    throw new Error('index.html has no element with the id root.');
}

const queryClient = createQueryClient();
const router = createBrowserRouter(routes);

createRoot(root).render(
    <StrictMode>
        <App queryClient={queryClient} router={router} />
    </StrictMode>,
);
