# Design: sign-in with any standard provider (SPEC 3)

Status: **draft, waiting for approval**. Nothing described here is built.
It changes SPEC 2 section 13 (Authentication, Authorisation, Studio to engine) and answers SPEC 1 question Q7.

Marks: **[you]** = chosen by the product owner. **[proposed]** = my choice, please check it.

## Delivery rule

**Never merge to `main`.** **[you]** This covers this spec, its plan and its code. All work stays on branches:
task branches may be merged into the feature branch of this spec (`spec3/sign-in-design`, or one made from it),
never into `main`, and nothing is pushed. Only the product owner merges to `main`. The implementation plan must
repeat this rule in its global constraints, and every task instruction to an agent must include it. It replaces
the merge-after-each-task practice used for SPEC 2.

## 1. Intent

Rule Studio and the engine must work with Entra ID or another standard identity provider, with JWT tokens, and
without code for each provider. **[you]** Accounts and passwords stay with the provider. **[you]**

## 2. Goals and non-goals

Goals:
- A provider is chosen by configuration only, if it follows the standards in section 5.
- Applications can call the engine with a JWT access token.
- Audit and two-person publishing identify a person reliably with any provider.
- Moving from today's Entra setup keeps its security checks.

Non-goals:
- Local accounts, passwords, password reset, user management screens.
- More than one provider per host (no list of trusted issuers). **[proposed]**
- JWT access to the Studio API for scripts. Studio stays browser sign-in only. **[proposed]**
- SAML, opaque (non-JWT) tokens at the engine, mTLS, API keys.
- Permissions per rule set.

Anti-goals (a failure even if it works): any setting that silently turns authentication off; trusting a token
without checking issuer, audience, signature and expiry; the browser holding a token.

## 3. Approaches

| Approach | Good | Trade-off |
|---|---|---|
| **1. Standard OpenID Connect + JWT bearer, set by configuration (chosen [you])** | One code path, no extra service | We own the security checks; unusual providers may need code |
| 2. One adapter per provider | Provider-specific features | Code and tests per provider |
| 3. A broker (for example Keycloak) in front | The apps support one provider | Another critical service to run |

## 4. Today

- Studio: Entra (Microsoft.Identity.Web) with a cookie session, or DevAuth in Development. Otherwise it does not start.
- Engine: only the two Studio-only operations check the caller. Decisions and lists are anonymous.
- Engine refuses any token with an `scp` or `scope` claim, to keep out tokens of signed-in users. Many providers
  also put `scope` in application tokens, so this rule is not portable.
- Studio gets its engine token with Microsoft's token acquisition.
- The user is identified by name (`preferred_username`). Four-eyes compares names, ignoring case.

## 5. What a provider must support

- OpenID Connect discovery with published signing keys (JWKS).
- Authorization code flow with PKCE (people).
- Client credentials grant (Studio to engine, and applications).
- Access tokens for the engine as signed JWTs with an audience for the engine.
- A claim that lists a person's roles in the ID token or UserInfo, and an application's permissions in its access token.

## 6. Configuration

Section `Authentication` in each host replaces `AzureAd`. Names are **[proposed]**.

Studio:

```json
"Authentication": {
  "Authority": "https://login.example.test/realms/main",
  "ClientId": "rule-studio",
  "ClientSecretFile": "/run/secrets/studio-client",
  "Scopes": ["openid", "profile"],
  "Claims": { "DisplayName": "preferred_username", "Roles": "roles" },
  "RoleMapping": {
    "Viewer": ["RuleStudio.Viewer"],
    "Editor": ["RuleStudio.Editor"],
    "Publisher": ["RuleStudio.Publisher"]
  }
}
```

Engine:

```json
"Authentication": {
  "Authority": "https://login.example.test/realms/main",
  "Audience": "rules-engine",
  "Claims": { "Permissions": "roles" },
  "PermissionMapping": {
    "Evaluate": ["RulesEngine.Evaluate"],
    "Studio": ["RulesEngine.Studio"]
  },
  "RequiredClaims": {},
  "DecisionAccess": "Authenticated"
}
```

- A claim setting is a claim name, or a path into a JSON claim (`realm_access.roles`). A claim whose name itself
  contains dots or slashes (`https://example.test/roles`) is matched by its full name first.
- The claim value may be one string or a list. Matching is exact and case-sensitive.
- `RequiredClaims`: claim values every engine token must have. Entra setups use it to accept application
  tokens only (`"idtyp": "app"`, an optional claim to enable in the app registration).
- Secrets come from a file, environment variable or secret store, never from committed settings or logs.

## 7. People signing in to Studio

- Kept from today: the server holds the session (the browser gets no token), cookie `HttpOnly`, `Secure`,
  `SameSite=Strict`, 8 hours without sliding renewal, antiforgery, the CSP, 401/403 for API calls (never a
  redirect), safe `returnUrl`, and the cross-site logout protection.
- Code flow with PKCE, state and nonce.
- The client authenticates with a secret or a signed assertion (private key, or a token file from workload
  identity). **[proposed]**
- Roles are read at sign-in from the ID token, plus UserInfo when the setting `GetClaimsFromUserInfo` is true (default false). Studio does not
  read the access token. Some providers (Keycloak) need a mapper to put roles there.
- Roles include each other as today. A signed-in user with no mapped role gets 403 and a clear page.
- A role change takes effect at the next sign-in, at most 8 hours later.
- Logout calls the provider's end-session address if it publishes one; otherwise it ends the Studio session only,
  and the page says the provider session may still be open.
- An unreachable provider stops new sign-ins only, not existing sessions.

## 8. Callers of the engine

| Operation | Permission |
|---|---|
| Evaluate a published rule set | Evaluate |
| List rules, context schemas and rule sets; read one rule set | Evaluate or Studio **[proposed]** |
| Studio-only, as today: evaluate an inline expression, and validate a rule set | Studio |
| Health, OpenAPI document | none (as today) |

The implementation plan must list every engine route against this table. A new route without a rule is denied
(a fallback policy), and a test enumerates all routes.

`DecisionAccess` governs only the first two rows:
- `Authenticated` (default): the permission is required.
- `Anonymous`: those rows are open, for installations protected by a gateway (SPEC 1 Q7 default).
  It must be written explicitly, and the engine logs a warning at startup. **[proposed]**
  It never opens the Studio-only operations.

Outside Development, an engine with no `Authority` starts only with `DecisionAccess: Anonymous`; the Studio-only
operations then answer 401.

The `scp`/`scope` refusal is removed. What replaces it: the `Studio` and `Evaluate` permissions must be granted in
the provider to applications only, plus `RequiredClaims` where the provider can mark application tokens.
**This is weaker for a provider that can't mark them and where an administrator gives these permissions to a person.**
The user guide must say so.

## 9. Token checks (both hosts)

- Exact issuer from discovery; the audience must match; signature from the published keys; `exp` required.
- Allowed algorithms: RS256, PS256, ES256 **[proposed]**. `none` and shared-secret algorithms are refused.
- Clock tolerance 1 minute **[proposed]**. HTTPS for discovery and keys outside Development.
- Signing key rotation works without a restart.
- Startup fails for shared Entra authorities (`common`, `organizations`, `consumers`).
- Other providers with one shared issuer for many customers are the installer's risk: limit them with
  `RequiredClaims`. For Studio sign-in, `RequiredClaims` applies to the ID token.
- A caller who can't be checked is refused. Tokens, claims and exception messages are never logged.

## 10. Studio to engine

- Standard client credentials: token address from discovery, with `Engine:Scope` and, if the provider needs it,
  an `audience` parameter (Auth0) as a setting. Tokens are cached until shortly before expiry.
- Client authentication as in section 7.
- **Lost: direct Azure managed identity.** It is not part of the standard. Azure workload identity federation
  (the token file) stays possible. If your Azure hosting needs managed identity itself (for example plain App
  Service), tell me: it needs one Azure-specific token source.
- A token failure answers `engine-unavailable`, as today.

## 11. Who a person is

- Stable identity = issuer + subject (`sub`). The display name is only for the screen.
- Drafts, published versions and audit entries store the stable identity next to the name (database migration).
- Four-eyes compares stable identities.
- Old rows have only a name: four-eyes then compares names, ignoring case, as today. Audit history is not rewritten.
- **Changing provider (or Entra tenant) changes every identity.** So four-eyes also compares names when the draft
  was last edited under another issuer; a match of either one blocks publishing. This stops the switch from letting
  someone publish their own draft. With the same issuer, only the stable identity counts. **[proposed]**
- A token or sign-in without `sub`, or without the display name claim, is refused.

## 12. Moving from today

- Breaking: `AzureAd:*` settings are replaced. A host that still finds them fails at startup with a message naming
  the new settings. No silent translation. **[proposed]**
- Breaking: with `DecisionAccess: Authenticated`, applications calling without a token stop working. Roll out:
  deploy with `Anonymous`, update the applications to send tokens, then switch.
- Sessions end at deployment; people sign in again.
- DevAuth stays as today, Development only, with its existing tests. It uses the same role and permission policies.
- Microsoft.Identity.Web is removed in favour of the ASP.NET Core OpenID Connect and JWT bearer handlers.
- The user guide gets setup steps for Keycloak and Entra.

## 13. Tests and acceptance

1. With a local Keycloak in a test container: a person signs in, gets the mapped role, and publishes; four-eyes
   refuses the last editor.
2. With the same Keycloak: Studio calls the engine with client credentials, and another application evaluates.
3. The engine refuses: no token, wrong issuer, wrong audience, expired, wrong key, `alg: none`, HS256,
   missing permission, missing required claim.
4. Every Studio and engine route is enumerated and has the expected rule.
5. `DecisionAccess: Anonymous` opens exactly the rows it should, and nothing else.
6. Role claims work as a string, a list, a nested path and a URL-named claim.
7. Two users with the same display name are different people for four-eyes. Old rows still work.
8. Key rotation and a provider outage behave as described.
9. Old `AzureAd` settings and unsafe settings stop startup with a clear message.
10. No token or claim value appears in logs or traces.
11. The existing browser tests still pass.

Entra is checked with fake tokens shaped like Entra's. **A real Entra tenant remains untested** until one is available;
the same is true for Auth0 and Okta.

Testing needs the official Keycloak container image (a download). Approving this design includes it.

## 14. Left to the builder

Class names, how claim paths are read, token cache details, migration details, the exact startup messages, and the
task breakdown.
