# Rule Studio end-to-end tests

Playwright tests of Rule Studio in a real browser, against the real Studio, engine and PostgreSQL.

- `specs/acceptance.spec.ts`: one test for each acceptance criterion of SPEC 2 section 14, named after it.
- `specs/screens.spec.ts`: screens and dialogs that need a real browser (Monaco, downloads, the canvas, reloads).
- `specs/canvas-performance.spec.ts`: a canvas of 200 nodes pans, zooms and drags.
- `specs/accessibility.spec.ts`: axe over the pages and dialogs, failing on a serious or critical issue. Only the canvas
  surface (`.react-flow__renderer`) is left out; `helpers/axe.ts` has the check.

Every test also fails on a Content Security Policy violation, an uncaught error or a console error. A test that
provokes a refusal names the status and path it expects (`guard.expectStatus`). All data is fictitious.

## Run

Needs Docker, Node 24 or later, and ports 15300, 15301 and 18300 free.

```sh
npm ci
npx playwright install chromium
npm run e2e
npm run e2e -- --project=chromium -g "Viewer"   # arguments go to `playwright test`
npm run typecheck
```

`run.mjs` builds and starts the stack as the compose project `rulestudio-e2e` (`docker-compose.yml` plus
`compose.e2e.yml`, which adds a second Studio with four-eyes on), runs the tests and removes the project with its
volumes and the images it built. It refuses to start when the project exists already, so it never removes other data.
Other compose projects are not touched.

The tests run in Chromium, and also in Microsoft Edge when it is installed. They run one at a time: they share the
stack, and one of them changes a published version in the database and restarts the engine.

| Variable | Default | Meaning |
|---|---|---|
| `E2E_PROJECT` | `rulestudio-e2e` | Name of the compose project |
| `STUDIO_PORT`, `FOUR_EYES_PORT`, `ENGINE_PORT` | `15300`, `15301`, `18300` | Ports on 127.0.0.1 |
| `KEEP=1` | | Leave the stack running |
| `REUSE=1` | | Use a stack that `KEEP=1` left: no build, nothing removed. Needs a new database to run `applicant.is-adult` again |
| `E2E_VIDEO=1` | | Record a video of every test, in `test-results/` |

After a failure, `npx playwright show-report` opens the report with traces and screenshots. To remove a kept stack,
run from the repository root:

```sh
docker compose -p rulestudio-e2e -f docker-compose.yml -f tests/RuleStudio.Web.E2E/compose.e2e.yml down -v
```

## Pictures of the user guide

`npm run screenshots` starts a new stack in the same way, runs `screenshots/user-guide.spec.ts` in Chromium and writes
the pictures of the [user guide](../../docs/rule-studio.md) to `docs/images/rule-studio/`. The variables above apply.
It uses fixed ids, so it needs a new database: it fails a second time on the same stack. `npm run e2e` does not run
it.

## Demo video

`npm run demo` records the walkthrough of the demo video (`demo/`, `demo.config.ts`). The voice and the assembly of the
video are separate steps: see [docs/demo/README.md](../../docs/demo/README.md).

## Helpers

- `helpers/fixtures.ts`: `test` with `guard`, `api`, `unique`, `openAs(user, role, baseURL?)`; `signIn`, `roles`.
- `helpers/api.ts`: `StudioApi.as(user, role, baseURL?)` sets up rule sets, drafts, test cases and conditions.
- `helpers/ui.ts`: nodes, drawing lines, Monaco (`paste`, `copied`), dialogs, publishing, `tabTo` for the keyboard.
- `helpers/graphs.ts`: canvas graphs and contexts. `helpers/stack.ts`: engine calls, SQL, restart, logs.
