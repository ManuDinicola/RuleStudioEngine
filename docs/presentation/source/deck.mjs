// The slides and what the voice says. Every fact here comes from the code, the README, the user guide or the specs;
// the engine answers are real ones from the sample rule set. `say` has one text per build step.
import { box, card, chip, code, color, image, line, text, tint } from './kit.mjs';

const subtitle = (value, step = 0) => text(0.6, 1.25, 12.1, 0.4, value, { color: color.slate, size: 17, step });

const bullets = (x, y, w, rows, { step = 0, gap = 0.82, dark = false, accent = color.emerald } = {}) =>
    rows.flatMap(([head, body], index) => [
        box(x, y + index * gap + 0.09, 0.18, 0.18, { fill: accent, ellipse: true, step }),
        text(x + 0.35, y + index * gap, w - 0.35, 0.34, head, {
            color: dark ? color.white : color.ink, size: 16, bold: true, step,
        }),
        text(x + 0.35, y + index * gap + 0.34, w - 0.35, gap - 0.36, body, {
            color: dark ? color.line : color.slate, size: 14, step,
        }),
    ]);

// A screenshot in a thin frame.
const shot = (x, y, w, h, name, step = 0) => [
    box(x - 0.06, y - 0.06, w + 0.12, h + 0.12, { fill: color.white, line: color.line, r: 0.08, step, shadow: true }),
    image(x, y, w, h, name, { step }),
];

/** Parts of the pictures of the user guide (1440 x 900): [file, x, y, width, height]. */
export const crops = {
    editor: ['editor.png', 104, 150, 1232, 700],
    condition: ['condition.png', 337, 17, 766, 690],
    testRun: ['test-run.png', 104, 0, 1232, 856],
    testCases: ['test-cases.png', 104, 466, 1232, 390],
    compare: ['compare.png', 385, 307, 670, 286],
    history: ['history.png', 90, 85, 1260, 260],
    publish: ['publish.png', 0, 0, 1440, 900],
    audit: ['audit.png', 0, 0, 1440, 900],
};

export const slides = [
    {
        section: 'Introduction',
        dark: true,
        say: [
            'Welcome to Rule Studio, and to the rules engine behind it. In the next few minutes you will see what is inside, how we define the data, the rules and the pipeline, and what you can do with them.',
        ],
        elements: [
            box(9.2, -1.4, 5.6, 5.6, { fill: color.panel, ellipse: true }),
            box(10.9, 3.9, 3.8, 3.8, { fill: color.emerald, ellipse: true }),
            ...chip(0.9, 1.35, 3.1, 0.45, 'RULES ENGINE  +  STUDIO', { fill: color.panel, ink: color.mint, size: 12 }),
            text(0.9, 2.05, 9, 1.2, 'Rule Studio', { color: color.white, size: 66, bold: true }),
            text(0.9, 3.35, 8.8, 1.1, 'Business decisions you can see, test, publish and roll back', {
                color: color.line, size: 24,
            }),
            text(0.9, 5.7, 9, 0.4, 'What is inside  ·  Context  ·  Rules  ·  Pipelines  ·  What you can do', {
                color: color.soft, size: 15,
            }),
            text(0.9, 6.45, 9, 0.35, 'All data shown is fictitious', { color: color.soft, size: 12 }),
        ],
    },
    {
        section: 'Introduction',
        title: 'Why a rules engine',
        say: [
            'Business decisions, like who can get a loan, often hide inside application code. Changing one means a developer, a release, and some hope.',
            'With a rules engine, the decision lives in one place. Rule Studio shows it as a diagram, tests it before it goes live, and keeps every published version, so you can always go back.',
        ],
        elements: [
            subtitle('A decision should be easy to read, safe to change and quick to undo'),
            box(0.6, 2.0, 5.5, 4.6, { fill: tint.red, r: 0.16 }),
            text(1.0, 2.3, 4.8, 0.5, 'Decisions buried in code', { color: color.red, size: 22, bold: true }),
            ...bullets(1.0, 3.15, 4.8, [
                ['Hard to read', 'Only developers can say what the policy is'],
                ['Slow to change', 'Each change waits for a release'],
                ['Hard to explain', 'Why was this request refused?'],
                ['Risky to undo', 'Going back means another deployment'],
            ], { accent: color.red }),
            box(7.23, 2.0, 5.5, 4.6, { fill: tint.emerald, r: 0.16, step: 1 }),
            text(7.63, 2.3, 4.8, 0.5, 'Decisions in Rule Studio', { color: color.emerald, size: 22, bold: true, step: 1 }),
            ...bullets(7.63, 3.15, 4.8, [
                ['A diagram and a formula', 'Everyone sees the same logic'],
                ['Published without a restart', 'The engine picks up new versions'],
                ['A reason for each result', 'The trace shows what every step answered'],
                ['A quick way back', 'Retire a version; the previous one serves again'],
            ], { step: 1 }),
            ...chip(6.28, 4.05, 0.76, 0.76, '→', { fill: color.ink, size: 24, r: 0.38, step: 1 }),
        ],
    },
    {
        section: 'What is inside',
        title: 'What is inside',
        say: [
            'There are two services. The first is the rules engine: a stateless dot net ten service. Your applications send it data, and it answers with a decision.',
            'The second is Rule Studio: a web application, written in React and dot net, where people build, test and publish rule sets.',
            'They share a Postgres database. Studio writes the published versions. The engine only reads them, and is notified of each change.',
            'And one principle matters: only the engine evaluates rules. When you run a test in Studio, Studio asks the engine. So what you test is what production runs.',
        ],
        elements: [
            subtitle('Two services and one database'),
            ...card(9.1, 2.0, 3.6, 2.75, {
                mark: '1', title: 'Rules engine', accent: color.emerald, fill: tint.emerald,
                body: 'Stateless .NET 10 service\nJSON context in, decision and trace out\nThe only component that evaluates',
            }),
            ...chip(9.1, 5.65, 3.6, 0.8, 'Your applications', { fill: color.ink, size: 16 }),
            line(10.9, 5.65, 10.9, 4.8, { arrow: true, color: color.ink }),
            text(11.05, 5.03, 1.9, 0.35, 'evaluate', { color: color.slate, size: 12 }),
            ...card(0.6, 2.0, 3.6, 2.75, {
                mark: '2', title: 'Rule Studio', accent: color.violet, fill: tint.violet, step: 1,
                body: 'React web app and .NET API\nBuild, test, publish, roll back\nRoles and audit log',
            }),
            ...chip(0.6, 5.65, 3.6, 0.8, 'People, in the browser', { fill: color.ink, size: 16, step: 1 }),
            line(2.4, 5.65, 2.4, 4.8, { arrow: true, color: color.ink, step: 1 }),
            ...chip(5.15, 5.2, 3.0, 1.25, 'PostgreSQL 18\nrule sets and versions', { fill: color.sky, size: 15, step: 2 }),
            line(4.2, 4.4, 5.15, 5.5, { arrow: true, color: color.sky, step: 2 }),
            text(3.75, 5.0, 1.0, 0.3, 'publish', { color: color.sky, size: 12, bold: true, step: 2 }),
            line(8.15, 5.5, 9.1, 4.4, { arrow: true, color: color.sky, step: 2 }),
            text(8.75, 5.0, 1.7, 0.3, 'read-only + notify', { color: color.sky, size: 12, bold: true, step: 2 }),
            line(4.2, 2.9, 9.1, 2.9, { arrow: true, color: color.violet, width: 3, step: 3 }),
            text(4.4, 2.35, 4.5, 0.45, 'catalog · validate · test run', {
                color: color.violet, size: 14, bold: true, align: 'center', step: 3,
            }),
            ...chip(4.65, 3.2, 4.0, 0.9, 'One evaluator:\nwhat you test is what runs', {
                fill: color.white, ink: color.violet, line: color.violet, size: 14, step: 3,
            }),
        ],
    },
    {
        section: 'What is inside',
        title: 'Inside the solution',
        say: [
            'In the code, both services follow clean layers. The domain holds the expression tree and the evaluator, and depends on nothing. Business rules live in their own project, which sees only the domain.',
            'Architecture tests enforce these boundaries, and also check that rules never use the network or a database. The same inputs and the same version always give the same decision.',
        ],
        elements: [
            subtitle('Clean layers, checked by architecture tests'),
            text(0.6, 1.95, 6, 0.4, 'Rules engine', { color: color.emerald, size: 20, bold: true }),
            text(6.9, 1.95, 6, 0.4, 'Rule Studio', { color: color.violet, size: 20, bold: true }),
            ...[
                ['Domain', 'Expression tree, evaluator, rule contract'],
                ['Rules', 'Your business rules and their records'],
                ['Application', 'Use case and expression validation'],
                ['Infrastructure', 'JSON, schemas, rule-set loading and reload'],
                ['Api', 'Endpoints, errors, health, telemetry'],
            ].flatMap(([name, role], index) => [
                box(0.6, 2.5 + index * 0.68, 5.8, 0.58, { fill: tint.emerald, r: 0.08 }),
                text(0.8, 2.5 + index * 0.68, 1.7, 0.58, name, { color: color.emerald, size: 15, bold: true, valign: 'middle' }),
                text(2.5, 2.5 + index * 0.68, 3.8, 0.58, role, { color: color.ink, size: 13, valign: 'middle' }),
            ]),
            ...[
                ['Domain', 'Rule sets, canvas graphs, conditions, tests'],
                ['Application', 'Validation, test runs, publishing'],
                ['Infrastructure', 'PostgreSQL (EF Core) and the engine client'],
                ['Api', 'Endpoints, sign-in, security'],
                ['Web', 'React and TypeScript single-page app'],
            ].flatMap(([name, role], index) => [
                box(6.9, 2.5 + index * 0.68, 5.83, 0.58, { fill: tint.violet, r: 0.08 }),
                text(7.1, 2.5 + index * 0.68, 1.7, 0.58, name, { color: color.violet, size: 15, bold: true, valign: 'middle' }),
                text(8.8, 2.5 + index * 0.68, 3.85, 0.58, role, { color: color.ink, size: 13, valign: 'middle' }),
            ]),
            ...chip(0.6, 6.1, 12.13, 0.75, 'Pure rules: the same context + the same rule-set version = the same decision', {
                fill: color.ink, size: 17, step: 1,
            }),
        ],
    },
    {
        section: 'How we define things',
        dark: true,
        say: [
            'So how do we define things? There are four building blocks.',
            'First, the context: the shape of the data. Second, the rules and conditions: questions we can ask about that data, each answered yes or no.',
            'Third, the pipeline: how those answers combine into one decision. And fourth, the version: the pipeline, tested and published.',
        ],
        elements: [
            text(0.6, 0.6, 12, 0.8, 'Four building blocks', { color: color.white, size: 40, bold: true }),
            text(0.6, 1.5, 12, 0.4, 'From raw data to a published decision', { color: color.soft, size: 18 }),
            ...card(0.6, 2.55, 2.75, 3.4, {
                mark: '1', title: 'Context', accent: color.sky, fill: color.panel, dark: true, step: 1,
                body: 'The shape of the data a decision reads\n\nExample: a loan application',
            }),
            ...card(3.73, 2.55, 2.75, 3.4, {
                mark: '2', title: 'Rules', accent: color.violet, fill: color.panel, dark: true, step: 1,
                body: 'Yes or no questions about that data\n\nIn C#, or as no-code conditions',
            }),
            ...card(6.86, 2.55, 2.75, 3.4, {
                mark: '3', title: 'Pipeline', accent: color.amber, fill: color.panel, dark: true, step: 2,
                body: 'Gates combine the answers into one decision\n\nAND · OR · XOR · NOT',
            }),
            ...card(9.99, 2.55, 2.75, 3.4, {
                mark: '4', title: 'Version', accent: color.emerald, fill: color.panel, dark: true, step: 2,
                body: 'A published copy of the pipeline that never changes\n\nThe engine serves it',
            }),
        ],
    },
    {
        section: 'How we define things',
        title: '1. Define the context',
        say: [
            'The context is defined once, by a developer, as plain C sharp records. This is a loan application, with an applicant, an amount, and whether there is a guarantor.',
            'One attribute, context schema, gives it an id and a name. That is all it takes to register it.',
            'The engine turns the record into a JSON schema and publishes it. Rule Studio reads it from there, so it knows every field and its type.',
        ],
        elements: [
            subtitle('A C# record with one attribute: the shape of the data a decision reads'),
            ...code(0.6, 1.95, 6.9, 4.95, `[ContextSchema("loan-application", "Loan application")]
public sealed record LoanApplication
{
    public required Applicant Applicant { get; init; }
    public required decimal Amount { get; init; }
    public bool HasGuarantor { get; init; }
}

public sealed record Applicant
{
    public required int Age { get; init; }
    public required string CountryCode { get; init; }
    public bool IsBlacklisted { get; init; }
}`, { size: 14, title: 'RulesEngine.Rules' }),
            box(0.75, 2.43, 6.55, 0.28, { line: color.mint, r: 0.05, step: 1 }),
            text(7.95, 1.95, 4.8, 0.4, 'Fields Rule Studio can offer', { color: color.ink, size: 18, bold: true, step: 2 }),
            ...[
                ['applicant.age', 'integer'],
                ['applicant.countryCode', 'string'],
                ['applicant.isBlacklisted', 'boolean'],
                ['amount', 'number'],
                ['hasGuarantor', 'boolean'],
            ].flatMap(([field, type], index) => [
                box(7.95, 2.55 + index * 0.66, 4.78, 0.54, { fill: tint.sky, r: 0.08, step: 2 }),
                text(8.15, 2.55 + index * 0.66, 3.2, 0.54, field, { color: color.ink, size: 14, mono: true, valign: 'middle', step: 2 }),
                text(11.3, 2.55 + index * 0.66, 1.25, 0.54, type, { color: color.sky, size: 13, bold: true, align: 'right', valign: 'middle', step: 2 }),
            ]),
            text(7.95, 6.1, 4.78, 0.75, 'GET /api/v1/context-schemas returns id, name and JSON schema', {
                color: color.slate, size: 14, step: 2,
            }),
        ],
    },
    {
        section: 'How we define things',
        title: 'The context is a contract',
        say: [
            'A caller sends the context as ordinary JSON, like this one.',
            'Before any rule runs, the engine checks it against the whole schema. A missing required field is refused, with a clear error, even if no rule reads it. You never get a partial decision.',
        ],
        elements: [
            subtitle('Callers send JSON. The engine checks all of it before the first rule runs'),
            ...code(0.6, 1.95, 5.9, 4.1, `{
  "applicant": {
    "age": 34,
    "countryCode": "FR",
    "isBlacklisted": false
  },
  "amount": 25000,
  "hasGuarantor": true
}`, { size: 17, title: 'A context' }),
            ...bullets(7.2, 2.2, 5.5, [
                ['Bound to the whole schema', 'Every required field must be there'],
                ['Refused early', 'The error is context-invalid, before any rule runs'],
                ['No partial answers', 'An error response never holds a decision'],
                ['Typed', 'Numbers, text, booleans, dates, enums, lists, objects'],
                ['Private by default', 'At default log level, the context is never logged'],
            ], { step: 1, gap: 0.86 }),
            text(0.6, 6.35, 12.1, 0.4, 'Several schemas can exist side by side. Each rule set names exactly one.', {
                color: color.slate, size: 14, italic: true, step: 1,
            }),
        ],
    },
    {
        section: 'How we define things',
        title: '2. Define a rule in C#',
        say: [
            'When a question needs real logic, a developer writes it as a rule: one small class, with an id and a description. This one checks that the applicant lives in an accepted country.',
            'The list of countries is not in the code. It is a parameter, and the parameter is validated.',
            'In Rule Studio, the logic of a C sharp rule is locked. Business users can read what it does and set its parameters, but they cannot change the code. Adding a new rule means one class, its tests, and a rule set that uses it. The engine itself does not change.',
        ],
        elements: [
            subtitle('For real logic: one class, one id, typed parameters'),
            ...code(0.6, 1.95, 8.3, 3.2, `[Rule("applicant.country-in",
    "Applicant lives in one of the configured countries")]
public sealed class CountryInRule
    : IRule<LoanApplication, CountryInParameters>
{
    // satisfied when the applicant's country is in the list,
    // otherwise not satisfied, with the reason:
    // "FR is not in [BE, LU, NL]"
}`, { size: 14, title: 'The rule (body shortened)' }),
            ...code(0.6, 5.35, 8.3, 1.55, `public sealed record CountryInParameters
{
    [Required] [MinLength(1)] [CountryCodes]
    public required IReadOnlyList<string> Countries { get; init; }
}`, { size: 13, step: 1 }),
            ...card(9.35, 1.95, 3.38, 4.95, {
                mark: 'C#', title: 'Locked in Studio', accent: color.violet, fill: tint.violet, step: 2,
                body: 'Business users read the description and set the parameters\n\nThe logic changes only in code\n\nNew rule = class + tests + a rule set that uses it\n\nNo network, no database: checked by tests',
            }),
        ],
    },
    {
        section: 'How we define things',
        title: '3. Or define a condition, without code',
        say: [
            'Many questions are simple, such as: is the applicant at least eighteen? For these, no developer is needed. In Rule Studio you build a condition. Pick a field, pick an operator, type a value.',
            'The form only offers operators that fit the type of the field. Numbers can be compared or placed in a range, dates can be before or after, and text can start with or contain something. A condition can have up to twenty clauses, where all must be true, or any one of them.',
            'Every save creates a new version, and a rule set keeps the version it uses until you choose to update it.',
        ],
        elements: [
            subtitle('A field, an operator and a value, chosen in a form'),
            ...shot(0.66, 1.95, 5.5, 4.955, 'condition'),
            ...[
                ['Number', '=  ≠  <  ≤  >  ≥  between  in  not in'],
                ['Text', '=  ≠  starts with  ends with  contains  in  not in'],
                ['Date', 'before  after  on or before  on or after  between'],
                ['Yes / no', 'is true  is false'],
                ['Optional', 'is null  is not null'],
            ].flatMap(([type, operators], index) => [
                box(6.7, 1.95 + index * 0.62, 6.03, 0.52, { fill: tint.sky, r: 0.08, step: 1 }),
                text(6.9, 1.95 + index * 0.62, 1.2, 0.52, type, { color: color.sky, size: 14, bold: true, valign: 'middle', step: 1 }),
                text(8.15, 1.95 + index * 0.62, 4.5, 0.52, operators, { color: color.ink, size: 13, valign: 'middle', step: 1 }),
            ]),
            ...bullets(6.7, 5.25, 6, [
                ['1 to 20 clauses, match all or any', 'A sentence under the form shows how it reads'],
                ['Versioned', 'Rule sets keep their version until someone updates them'],
            ], { step: 2 }),
        ],
    },
    {
        section: 'Pipelines',
        title: '4. Define the pipeline',
        say: [
            'Now the heart of it: the pipeline. It combines rules and conditions into exactly one decision. Here is loan eligibility.',
            'First, the applicant must be an adult.',
            'Second, an OR gate: the applicant lives in an accepted country, or has a guarantor. One of the two is enough.',
            'Third, a NOT gate: the applicant must not be blacklisted.',
            'An AND gate joins the three branches, and its result is the decision. There are four gates: AND, OR, NOT, and X or, which means exactly one input is true. Gates can be nested inside each other.',
        ],
        elements: [
            subtitle('Rules and conditions, joined by gates, ending in one decision'),
            ...chip(0.9, 2.05, 3.3, 0.8, 'Applicant is an adult\napplicant.age ≥ 18', { fill: tint.sky, ink: color.sky, line: color.sky, step: 1 }),
            ...chip(0.9, 3.25, 3.3, 0.8, 'Country in list\nBE, LU, NL', { fill: tint.violet, ink: color.violet, line: color.violet, step: 2 }),
            ...chip(0.9, 4.25, 3.3, 0.8, 'Has guarantor', { fill: tint.violet, ink: color.violet, line: color.violet, step: 2 }),
            ...chip(0.9, 5.45, 3.3, 0.8, 'Is blacklisted', { fill: tint.violet, ink: color.violet, line: color.violet, step: 3 }),
            line(4.2, 3.65, 5.55, 4.15, { color: color.slate, step: 2 }),
            line(4.2, 4.65, 5.55, 4.15, { color: color.slate, step: 2 }),
            ...chip(5.55, 3.82, 1.3, 0.66, 'OR', { fill: color.ink, size: 18, r: 0.33, step: 2 }),
            line(4.2, 5.85, 5.55, 5.85, { color: color.slate, step: 3 }),
            ...chip(5.55, 5.52, 1.3, 0.66, 'NOT', { fill: color.ink, size: 18, r: 0.33, step: 3 }),
            line(4.2, 2.45, 8.3, 4.15, { color: color.slate, step: 4 }),
            line(6.85, 4.15, 8.3, 4.15, { color: color.slate, step: 4 }),
            line(6.85, 5.85, 8.3, 4.15, { color: color.slate, step: 4 }),
            ...chip(8.3, 3.82, 1.4, 0.66, 'AND', { fill: color.ink, size: 18, r: 0.33, step: 4 }),
            line(9.7, 4.15, 10.4, 4.15, { color: color.emerald, arrow: true, width: 3, step: 4 }),
            ...chip(10.4, 3.5, 2.33, 1.3, 'DECISION\ntrue / false', { fill: color.emerald, size: 17, step: 4 }),
            // Run order of the inputs.
            ...[[5.95, 2.8, '1', 4], [7.35, 3.98, '2', 4], [7.35, 5.1, '3', 4]].flatMap(([x, y, n, step]) =>
                chip(x, y, 0.34, 0.34, n, { fill: color.white, ink: color.ink, line: color.slate, size: 11, r: 0.17, step })),
            ...chip(0.9, 6.55, 11.83, 0.55, 'applicant.is-adult  AND  (country-in(BE, LU, NL)  OR  has-guarantor)  AND NOT  is-blacklisted', {
                fill: color.mist, ink: color.ink, size: 14, mono: true, step: 4,
            }),
        ],
    },
    {
        section: 'Pipelines',
        title: 'How the pipeline runs',
        say: [
            'The inputs of every gate have an order, and the engine follows it. Take a French applicant, aged thirty four, with a guarantor. The country rule says no, and gives the reason. But the guarantor says yes, so the decision is true.',
            'By default, the engine uses short circuit mode. Once a gate cannot change its result, the rest is skipped. For a sixteen year old, the first check fails, and nothing else needs to run. Full mode evaluates every step instead.',
            'Either way, the engine can return a trace, so you can always answer the question: why?',
        ],
        elements: [
            subtitle('Ordered, explainable, and it stops when the answer is known'),
            ...[
                {
                    x: 0.6, step: 0, title: 'Age 34 · France · has a guarantor', result: 'DECISION: TRUE', tone: color.emerald,
                    rows: [
                        ['/10', 'applicant.minimum-age', 'Satisfied'],
                        ['/20', 'or', 'Satisfied'],
                        ['/20/10', 'applicant.country-in', 'NotSatisfied'],
                        ['/20/20', 'loan.has-guarantor', 'Satisfied'],
                        ['/30', 'not', 'Satisfied'],
                        ['/30/10', 'applicant.is-blacklisted', 'NotSatisfied'],
                    ],
                    note: 'Reason: "FR is not in [BE, LU, NL]"',
                },
                {
                    x: 6.82, step: 1, title: 'Age 16 · Belgium · short circuit', result: 'DECISION: FALSE', tone: color.red,
                    rows: [
                        ['/10', 'applicant.minimum-age', 'NotSatisfied'],
                        ['/20', 'or', 'Skipped'],
                        ['/20/10', 'applicant.country-in', 'Skipped'],
                        ['/20/20', 'loan.has-guarantor', 'Skipped'],
                        ['/30', 'not', 'Skipped'],
                        ['/30/10', 'applicant.is-blacklisted', 'Skipped'],
                    ],
                    note: 'Reason: "Age 16 is below 18"',
                },
            ].flatMap(({ x, step, title, result, tone, rows, note }) => [
                box(x, 1.95, 5.91, 4.75, { fill: color.mist, r: 0.14, step }),
                text(x + 0.25, 2.1, 5.4, 0.4, title, { color: color.ink, size: 18, bold: true, step }),
                ...rows.flatMap(([path, node, outcome], index) => {
                    const y = 2.68 + index * 0.44;
                    const tones = { Satisfied: color.emerald, NotSatisfied: color.red, Skipped: color.soft };
                    return [
                        text(x + 0.25, y, 0.9, 0.38, path, { color: color.slate, size: 12, mono: true, valign: 'middle', step }),
                        text(x + 1.15, y, 3.0, 0.38, node, { color: color.ink, size: 12, mono: true, valign: 'middle', step }),
                        ...chip(x + 4.2, y + 0.03, 1.45, 0.32, outcome, { fill: tones[outcome], ink: outcome === 'Skipped' ? color.ink : color.white, size: 11, step }),
                    ];
                }),
                text(x + 0.25, 5.5, 5.4, 0.5, note, { color: color.slate, size: 13, italic: true, step }),
                ...chip(x + 1.2, 5.98, 3.5, 0.56, result, { fill: tone, size: 17, step }),
            ]),
            text(0.6, 6.8, 12.1, 0.4, 'The sample rule set loan-eligibility, version 3. A rule that fails with an error gives an error, never a half decision.', {
                color: color.slate, size: 13, align: 'center', step: 2,
            }),
        ],
    },
    {
        section: 'Pipelines',
        title: 'The pipeline as data',
        say: [
            'Behind the diagram, a pipeline is just data: a rule set, in JSON. It has an id, a version, the context schema it reads, and one expression tree.',
            'You can keep these as files next to the engine, or publish them from Rule Studio into Postgres. In both cases, changes are picked up without a restart.',
        ],
        elements: [
            subtitle('A rule set: id, version, context schema and one expression tree'),
            ...code(0.6, 1.95, 7.6, 5.0, `{ "id": "loan-eligibility", "version": 3,
  "evaluationMode": "ShortCircuit",
  "contextSchema": "loan-application",
  "expression": { "kind": "and", "children": [
    { "kind": "rule", "order": 10,
      "rule": "applicant.minimum-age",
      "parameters": { "minimumAge": 18 } },
    { "kind": "or", "order": 20, "children": [
      { "kind": "rule", "order": 10, "rule": "applicant.country-in",
        "parameters": { "countries": ["BE", "LU", "NL"] } },
      { "kind": "rule", "order": 20, "rule": "loan.has-guarantor" } ] },
    { "kind": "not", "order": 30, "children": [
      { "kind": "rule", "order": 10,
        "rule": "applicant.is-blacklisted" } ] } ] } }`, { size: 13, title: 'loan-eligibility.v3.json' }),
            ...card(8.65, 1.95, 4.08, 2.35, {
                mark: 'A', title: 'From files', accent: color.sky, fill: tint.sky, step: 1,
                body: 'One JSON file per version\nInvalid files never replace a good set',
            }),
            ...card(8.65, 4.6, 4.08, 2.35, {
                mark: 'B', title: 'From PostgreSQL', accent: color.emerald, fill: tint.emerald, step: 1,
                body: 'Published by Rule Studio\nThe engine reloads when notified',
            }),
        ],
    },
    {
        section: 'Using Rule Studio',
        title: 'Build it visually',
        say: [
            'In Rule Studio, you do not write that JSON. You drag gates, conditions and rules onto a canvas, and connect them. Studio refuses connections that make no sense, such as a loop.',
            'A formula line reads the whole diagram back to you, and a problems list shows what still needs fixing before you can publish. You also get undo, auto layout, import, export and keyboard support.',
        ],
        elements: [
            subtitle('Drag, connect, and read the result as a formula'),
            ...shot(0.66, 1.9, 8.8, 5.0, 'editor'),
            ...bullets(9.85, 2.1, 2.95, [
                ['Palette', 'Gates, conditions, C# rules'],
                ['Canvas', 'Loops and wrong lines are refused'],
                ['Run order', 'A number on each line'],
                ['Formula', 'The diagram in one line'],
                ['Problems', 'Errors stop a publish'],
            ], { step: 1, gap: 0.95 }),
        ],
    },
    {
        section: 'Using Rule Studio',
        title: 'Test before you publish',
        say: [
            'Before anything goes live, you test it. Paste an example, press run, and every block turns green or red, with the reason. It works even on changes you have not saved yet.',
            'A run can be saved as a test case, with the decision you expect. All test cases must pass before a version can be published, and by default there must be at least one.',
        ],
        elements: [
            subtitle('See each step answer, then keep the example as a test case'),
            ...shot(0.66, 1.9, 7.2, 5.0, 'testRun'),
            ...shot(8.3, 1.9, 4.43, 1.403, 'testCases', 1),
            ...bullets(8.3, 3.75, 4.4, [
                ['Test run', 'Every node shows its result, with reasons'],
                ['Test cases', 'A context plus the expected decision'],
                ['A gate to publish', 'Every case must pass; at least one by default'],
                ['Use made-up data', 'Test cases are stored in the database'],
            ], { step: 1, gap: 0.78 }),
        ],
    },
    {
        section: 'Using Rule Studio',
        title: 'Publish with confidence',
        say: [
            'Publishing follows a strict path. You work on a draft.',
            'When you publish, Studio checks that the draft is still the one you see, validates the whole pipeline, and runs every test case. With four eyes turned on, the person who last edited the draft cannot publish it. A second person has to.',
            'The result is a new, numbered version that never changes. In our test setup, the engine served it well within five seconds, without a restart.',
        ],
        elements: [
            subtitle('Every publish passes the same gates, and needs a comment'),
            ...chip(0.6, 2.2, 1.9, 1.1, 'Draft\none per rule set', { fill: color.amber, size: 15 }),
            ...[
                ['1', 'Same draft\nas on screen'],
                ['2', 'No errors in\nthe pipeline'],
                ['3', 'All test cases\npass'],
                ['4', 'Four eyes\n(if turned on)'],
            ].flatMap(([n, label], index) => {
                const x = 2.95 + index * 1.97;
                return [
                    line(x - 0.45, 2.75, x, 2.75, { arrow: true, color: color.slate, step: 1 }),
                    box(x, 2.2, 1.52, 1.1, { fill: color.mist, line: color.line, r: 0.12, step: 1 }),
                    text(x, 2.25, 1.52, 0.35, n, { color: color.emerald, size: 14, bold: true, align: 'center', step: 1 }),
                    text(x, 2.6, 1.52, 0.65, label, { color: color.ink, size: 13, align: 'center', step: 1 }),
                ];
            }),
            line(10.38, 2.75, 10.83, 2.75, { arrow: true, color: color.emerald, width: 3, step: 2 }),
            ...chip(10.83, 2.2, 1.9, 1.1, 'Version N\nnever changes', { fill: color.emerald, size: 15, step: 2 }),
            ...card(0.6, 3.85, 3.85, 2.9, {
                mark: '↻', title: 'Live without restart', accent: color.emerald, fill: tint.emerald, step: 2,
                body: 'The database notifies the engine. With the compose stack, a new version was served well within 5 seconds.',
            }),
            ...card(4.74, 3.85, 3.85, 2.9, {
                mark: '✓', title: 'Four-eyes', accent: color.violet, fill: tint.violet, step: 1,
                body: 'On by default in production. The last editor of a draft cannot publish it.',
            }),
            ...card(8.88, 3.85, 3.85, 2.9, {
                mark: '!', title: 'No silent fallback', accent: color.red, fill: tint.red, step: 2,
                body: 'If the newest version is broken, the engine answers 503. It never quietly serves an older one.',
            }),
        ],
    },
    {
        section: 'Using Rule Studio',
        title: 'Compare and roll back',
        say: [
            'Every version stays in the history, with its author and comment. You can compare two versions, and see the difference word by word. Here, one country was removed.',
            'If a change was a mistake, retire the version. The highest remaining published version becomes active again. That is your rollback. You can also restore any old version as a new draft.',
        ],
        elements: [
            subtitle('Full history, readable differences, quick way back'),
            ...shot(0.66, 1.95, 7.5, 1.548, 'history'),
            ...shot(1.4, 3.9, 6.0, 2.561, 'compare'),
            ...bullets(8.75, 2.1, 4, [
                ['View', 'Any version, as a read-only diagram'],
                ['Compare', 'Formulas, word by word'],
                ['Retire', 'The previous version serves again'],
                ['Restore', 'Any version becomes a new draft'],
                ['Export and import', 'Move rule sets as JSON'],
            ], { step: 1, gap: 0.92 }),
        ],
    },
    {
        section: 'Using it for real',
        title: 'Call it from your application',
        say: [
            'For your applications, using a decision is one HTTP call. Name the rule set, and send the context.',
            'The answer holds the decision, the version that made it, an evaluation id, and, if you ask for it, the full trace. You can also name an older published version.',
        ],
        elements: [
            subtitle('One POST: a rule set and a context in, a decision out'),
            ...code(0.6, 1.95, 5.75, 4.45, `// POST /api/v1/evaluations
{
  "ruleSetId": "loan-eligibility",
  "context": {
    "applicant": { "age": 34,
                   "countryCode": "FR",
                   "isBlacklisted": false },
    "amount": 25000,
    "hasGuarantor": true
  },
  "options": { "includeTrace": true }
}`, { size: 14, title: 'Request' }),
            ...code(6.65, 1.95, 6.08, 4.45, `{
  "decision": true,
  "ruleSetId": "loan-eligibility",
  "ruleSetVersion": 3,
  "evaluationId": "01a229a0-9608-…",
  "trace": [
    { "path": "/20/10",
      "node": "applicant.country-in",
      "result": "NotSatisfied",
      "reason": "FR is not in [BE, LU, NL]" },
    …
  ]
}`, { size: 14, title: 'Response (shortened)', step: 1 }),
            text(0.6, 6.65, 12.1, 0.4, 'In-process, a loaded rule set of 50 trivial rules: 95th percentile 0.017 ms. HTTP time is not included.', {
                color: color.slate, size: 13, align: 'center', step: 1,
            }),
        ],
    },
    {
        section: 'Using it for real',
        title: 'Control and trust',
        say: [
            'For teams, there are three roles. Viewers read and test. Editors build. Publishers publish, retire and archive.',
            'An audit log records who changed what, and when. For operations, there are health checks, structured logs and Open Telemetry. And by default, logs never contain the data you evaluate.',
        ],
        elements: [
            subtitle('Who can do what, and what is recorded'),
            ...card(0.6, 1.95, 3.85, 2.35, {
                mark: 'V', title: 'Viewer', accent: color.sky, fill: tint.sky,
                body: 'Read everything, export a version, run tests',
            }),
            ...card(4.74, 1.95, 3.85, 2.35, {
                mark: 'E', title: 'Editor', accent: color.violet, fill: tint.violet,
                body: 'Also edit rule sets, drafts, test cases and conditions',
            }),
            ...card(8.88, 1.95, 3.85, 2.35, {
                mark: 'P', title: 'Publisher', accent: color.emerald, fill: tint.emerald,
                body: 'Also publish, retire and archive',
            }),
            box(0.6, 4.65, 12.13, 2.3, { fill: color.mist, r: 0.14, step: 1 }),
            ...bullets(0.95, 4.9, 5.7, [
                ['Audit log', 'Who changed what and when; never test data'],
                ['Privacy', 'No context, trace or reasons in default logs'],
            ], { step: 1, gap: 0.92 }),
            ...bullets(6.95, 4.9, 5.6, [
                ['Operations', 'Health probes, JSON logs, OpenTelemetry on request'],
                ['Least privilege', 'The engine’s database role only reads two tables'],
            ], { step: 1, gap: 0.92 }),
        ],
    },
    {
        section: 'Using it for real',
        title: 'What you can do with it',
        say: [
            'What can you do with it? The sample is loan eligibility, but the same building blocks fit many yes or no decisions: for example discounts, claim checks, access rules, or onboarding.',
            'Each new kind of data needs its context schema from a developer. After that, people can build conditions and pipelines in Studio themselves, and add C sharp rules when the logic gets harder.',
        ],
        elements: [
            subtitle('Any yes or no decision over structured data. Only the loan sample is built today'),
            ...[
                ['€', 'Lending', 'Can this applicant get a loan?\n(the sample in the project)', color.emerald, tint.emerald],
                ['%', 'Pricing', 'Does this order qualify for a discount?', color.violet, tint.violet],
                ['+', 'Claims', 'Can this claim be handled automatically?', color.sky, tint.sky],
                ['ID', 'Onboarding', 'Is this customer file complete enough to continue?', color.amber, tint.amber],
            ].flatMap(([mark, title, body, accent, fill], index) =>
                card(0.6 + index * 3.07, 2.0, 2.92, 2.75, { mark, title, body, accent, fill })),
            text(0.6, 5.05, 6, 0.4, 'Who does what for a new decision', { color: color.ink, size: 18, bold: true, step: 1 }),
            ...chip(0.6, 5.65, 3.55, 1.05, 'Developer, once\ncontext schema in C#', { fill: color.sky, size: 15, step: 1 }),
            line(4.15, 6.17, 4.89, 6.17, { arrow: true, color: color.slate, step: 1 }),
            ...chip(4.89, 5.65, 3.55, 1.05, 'Business, any time\nconditions and pipelines', { fill: color.emerald, size: 15, step: 1 }),
            line(8.44, 6.17, 9.18, 6.17, { arrow: true, color: color.slate, step: 1 }),
            ...chip(9.18, 5.65, 3.55, 1.05, 'Developer, when needed\nC# rules for hard logic', { fill: color.violet, size: 15, step: 1 }),
        ],
    },
    {
        section: 'Next',
        title: 'What is next, and what is not tested',
        say: [
            'Two things are designed, but not built yet. The first is sign in with any standard identity provider. The second is context schemas created on the web, without a developer.',
            'And to be clear about the limits: sign in against a real Entra tenant, a T L S proxy, a managed Postgres service, and browsers other than Chromium and Edge have not been tested yet.',
        ],
        elements: [
            subtitle('Drafts waiting for approval, and honest limits'),
            text(0.6, 1.95, 6, 0.4, 'Designed, not built', { color: color.violet, size: 20, bold: true }),
            ...card(0.6, 2.5, 5.8, 2.05, {
                mark: '→', title: 'Sign in with any standard provider', accent: color.violet, fill: tint.violet,
                body: 'Entra ID or another provider, by configuration only',
            }),
            ...card(0.6, 4.8, 5.8, 2.05, {
                mark: '→', title: 'Context schemas on the web', accent: color.violet, fill: tint.violet,
                body: 'Define the data in Studio, for conditions and gates',
            }),
            text(6.95, 1.95, 5.8, 0.4, 'Not tested yet', { color: color.amber, size: 20, bold: true, step: 1 }),
            box(6.95, 2.5, 5.78, 4.35, { fill: tint.amber, r: 0.14, step: 1 }),
            ...bullets(7.3, 2.85, 5.2, [
                ['Real Entra ID tenant', 'Sign-in and roles tested with local data only'],
                ['TLS proxy', 'Trusted proxies tested with a faked address'],
                ['Managed PostgreSQL', 'Only the local compose database was run'],
                ['Other browsers and narrow screens', 'Automated tests use Chromium and Edge on Windows'],
                ['Kubernetes ConfigMap reload', 'Not tried on a cluster'],
            ], { step: 1, gap: 0.78, accent: color.amber }),
        ],
    },
    {
        section: 'Next',
        dark: true,
        say: [
            'To try it, run docker compose up, and open the page on your own machine. This setup is for development only. Rule Studio: see your decisions, test them, publish them, and roll back safely. Thank you for watching.',
        ],
        elements: [
            box(-1.6, 4.4, 5.0, 5.0, { fill: color.panel, ellipse: true }),
            box(10.6, -1.6, 4.4, 4.4, { fill: color.emerald, ellipse: true }),
            text(1.2, 1.35, 10.93, 0.9, 'See it. Test it. Publish it. Roll it back.', {
                color: color.white, size: 40, bold: true, align: 'center',
            }),
            ...code(3.17, 2.9, 7.0, 1.5, `docker compose up --build
# then open http://127.0.0.1:5000`, { size: 18, title: 'Try it (development only)' }),
            text(1.2, 4.95, 10.93, 0.4, 'User guide: docs/rule-studio.md   ·   Product demo video: docs/demo/', {
                color: color.line, size: 16, align: 'center',
            }),
            text(1.2, 5.8, 10.93, 0.6, 'Thank you', { color: color.mint, size: 30, bold: true, align: 'center' }),
        ],
    },
];
