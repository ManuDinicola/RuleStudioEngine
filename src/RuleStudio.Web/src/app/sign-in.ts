/** Where to sign in, coming back to the current address afterwards. */
export function signInUrl(): string {
    const returnUrl = window.location.pathname + window.location.search;
    return `/auth/login?returnUrl=${encodeURIComponent(returnUrl)}`;
}
