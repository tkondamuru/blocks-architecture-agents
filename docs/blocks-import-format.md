# Blocks import format

How to write a file that Blocks can import (📁 Projects → ⤒ Import). Give this page to any agent or person describing a system.
**No code is needed:** the file is Markdown with one block of plain JSON. Import makes a new project and calls no model.

```
my-system.md
├── readable Markdown (optional)   ← for people: headings, tables, notes
└── <!-- blocks:import             ← on its own line
    { …JSON… }                     ← what Blocks reads
    -->                            ← on its own line
```

A `.json` file with only the JSON also works, and so does a bare model (the `model` object below).

## 1. The block

- The first line is exactly `<!-- blocks:import` and the last line is exactly `-->`, each on a line of its own.
- **The JSON must not contain `-->`.** In strings, write `>` as `\u003e` (or avoid arrows like `-->`; use `→`).
- Standard JSON. Comments and trailing commas are tolerated, but avoid them.
- Field names are camelCase as shown. Unknown fields are ignored.

## 2. Top level

```json
{
  "title": "Order platform",
  "description": "One or two sentences: what the system does and its main technologies.",
  "constraints": [ … ],
  "revisions": [ { "trigger": "…", "model": { … }, "tradeoffs": [ … ] } ],
  "deepDives": [ … ]
}
```

| Field | Required | Meaning |
|---|---|---|
| `title` | yes | Project name in the Projects list (the file name is used if missing) |
| `description` | no | 1–2 sentences, at most ~25 words |
| `localOnly` | no | `true`: the project never sends anything to Foundry (it's explained by your own agents). Blocks' chat and deep-dive questions are off for it. |
| `constraints` | no | Facts the design must respect (section 5) |
| `revisions` | **yes, at least 1** | **Each one is a complete model, not a diff.** They're replayed in order as r1, r2, …, so they can tell how the design grew (core first, then add-ons, then flows). The last one is shown. |
| `deepDives` | no | Tabs with notes or Q&A (section 6) |

`trigger` is one line describing what that revision added, shown in the revision list. `tradeoffs` (optional) lists up to 3 strings of at most 15 words each.

## 3. The model

```json
{
  "name": "Order platform",
  "complexity": "balanced",
  "boundaries":  [ { "id": "azure", "name": "Azure", "kind": "network" },
                   { "id": "be", "name": "Backend", "kind": "container", "parent": "azure" } ],
  "components":  [ { "id": "web", "name": "Web App", "type": "frontend", "tech": "Blazor", "boundary": "be", "notes": "optional" } ],
  "connections": [ { "id": "c1", "from": "user", "to": "web", "kind": "sync", "protocol": "HTTPS", "label": "Browse" } ],
  "flows":       [ … ]
}
```

**Allowed values** (anything else is rejected):

| Field | Values |
|---|---|
| `complexity` | `simple` · `balanced` · `scalable` |
| `component.type` | `client` · `frontend` · `service` · `gateway` · `function` · `database` · `cache` · `storage` · `queue` · `external` |
| `connection.kind` | `sync` (request/response) · `async` (events, queues) · `stream` (WebSocket, streaming) |
| `boundary.kind` | `container` · `network` · `region` · `trust-zone` · `team` |

**Rules**

- **Ids:** short, stable kebab-case (`order-svc`), unique within their list. Connection ids by convention are `c1`, `c2`, … **Keep the same id for the same thing in every revision.**
- **References:** `connection.from` and `connection.to` must be component ids. `component.boundary` must be a boundary id (or left out). `boundary.parent` must be a boundary id (or left out).
- **Arrow direction:** a connection points the way the call or data is *started* (the client calls the API, so `client → api`). A reply travels back over the same connection in a flow (`reverse`).
- **Keep the diagram readable:**
  - At most ~15 components.
  - `name` at most 3 words.
  - `tech` at most 3 words and concrete (`Azure Service Bus`, not `message broker`).
  - `label` and `protocol` at most 3 words each; no sentences or port numbers.
- **Boundaries:** use them for deployment units, networks (on-prem vs cloud) and trust zones. Nest them with `parent`.

## 4. Flows (inside the model)

A flow is an ordered story over existing connections, played step by step on the canvas.

```json
{ "id": "place-order", "name": "Place order", "steps": [
  { "conn": "c1", "note": "Shopper submits the cart" },
  { "conn": "c4", "note": "Order saved; id returned", "reverse": true },
  { "node": "order", "note": "Validates stock before charging" }
] }
```

- **A step either rides a connection or stays inside one component:**
  - `conn`: a connection id in **the same revision's** model. Add `"reverse": true` when the data moves against the arrow (a reply, or a push back to the caller).
  - `node`: a component id, for work done inside it (validate, transform, cache lookup). Use it only when that work matters to the story.
- `note`: what moves and why, at most 20 words. Include the payload or key when it helps (`POST /orders {cart}`).
- 3–13 steps, in time order. `name` at most 4 words. `id` kebab-case.
- **There is no step between two components without a connection.** Add the connection to the model first.

## 5. Constraints

```json
{ "id": "k1", "kind": "existing", "text": "Oracle 19c stays on-prem", "componentId": "oracle" }
```

| kind | Meaning | Extra field | Checked on import |
|---|---|---|---|
| `existing` | A system that already exists; it's locked 🔒 | `componentId` (optional) | That component must be in **every** revision (r1 included), with the same `tech` throughout |
| `must-use` | Mandated technology | `matchTech`: a word found in a component's tech or name, or a connection's protocol (e.g. REST) | In every revision, at least one component or connection matches |
| `must-not` | Banned technology | `matchTech` | In every revision, no component (name **or** tech, so pick a distinct word) and no connection protocol matches |
| `nfr` | A quality: load, latency, cost, security | none | Not checked; shown to the agents |

Ids `k1`, `k2`, … are fine. All imported constraints are active.

## 6. Deep dives (optional)

Each becomes a tab. Its agent reads the latest diagram, the constraints, `origin` and the messages, so a dive with only a note is a good starting point.

```json
{ "title": "Why a queue for orders?",
  "origin": "Question: why does the Order service publish events instead of calling Billing directly?",
  "messages": [
    { "role": "note", "text": "Markdown notes: tables, lists, ```mermaid blocks are fine." },
    { "role": "assistant", "question": "Does the queue add latency?", "text": "Short Markdown answer.", "deeper": "Optional longer answer." }
  ] }
```

- `title`: at most ~40 characters.
- `origin`: the question or context the dive starts from.
- **Roles:**
  - `note`: your own Markdown.
  - `assistant` with `question`: a Q&A card.
  - `user`: a plain question.

## 7. Updating a project (⤒ Update)

The same file format keeps an existing project current. Have the agent rewrite the **whole file** each time, then use 📁 → ⤒ Update on the open project.

| Part of the file | What ⤒ Update does |
|---|---|
| `revisions` | Only the **last** one is used. It becomes one new revision on the open tab (none if the diagram is unchanged). Earlier revisions stay in Blocks' history. |
| `constraints` | If the file has any, they **replace** the tab's constraints. If it has none, the tab's constraints are kept. |
| `description` | Replaces the project's description. |
| `title` | Used only if the project has no name yet. |
| `localOnly: true` | Turns local-only on. It is never turned off by a file. |
| `deepDives` | Matched by `title`. New notes and answers are added to the existing dive, and entries already there are not duplicated; your own notes in Blocks stay. A new title opens a new dive tab. |

**Tips for the agent:**
- **Keep ids stable** between updates (`c3` stays `c3`), so Blocks can show what was added, changed or removed.
- **To add knowledge**, add a new `note` to the matching deep dive rather than editing an old one; an edited note arrives as a new note.

## 8. Checklist before handing the file over

- [ ] The marker lines are on their own lines, and the JSON has no `-->`.
- [ ] Every revision is a complete model; ids are the same across revisions.
- [ ] Every `type`, `kind` and `complexity` is from the allowed lists.
- [ ] Every `from`, `to`, `boundary`, `parent`, `conn` and `node` points at something that exists in that revision.
- [ ] In every revision: each `existing` constraint's component is there with the same `tech`, `must-use` matches something, and `must-not` matches nothing.
- [ ] Names and labels are short; ~15 components at most.

**If something is wrong, import is refused with the reason** (for example `Revision 2 (…) isn't valid: Connection 'c7' points to a missing component (api -> db).`). Fix the file and import again.

## 9. Complete minimal example

````markdown
# Order platform

A shopper places an order; the order service charges the card and stores it.

<!-- blocks:import
{
  "title": "Order platform",
  "description": "Web shop where orders are charged via Stripe and stored in Azure SQL.",
  "constraints": [
    { "id": "k1", "kind": "existing", "text": "Azure SQL already exists", "componentId": "db" },
    { "id": "k2", "kind": "nfr", "text": "500 orders per minute at peak" }
  ],
  "revisions": [
    { "trigger": "First design",
      "model": {
        "name": "Order platform", "complexity": "simple",
        "boundaries": [ { "id": "azure", "name": "Azure", "kind": "network" } ],
        "components": [
          { "id": "shopper", "name": "Shopper", "type": "client", "tech": "Browser" },
          { "id": "api", "name": "Order API", "type": "service", "tech": "ASP.NET Core", "boundary": "azure" },
          { "id": "db", "name": "Orders DB", "type": "database", "tech": "Azure SQL", "boundary": "azure" },
          { "id": "stripe", "name": "Payments", "type": "external", "tech": "Stripe" }
        ],
        "connections": [
          { "id": "c1", "from": "shopper", "to": "api", "kind": "sync", "protocol": "HTTPS", "label": "Place order" },
          { "id": "c2", "from": "api", "to": "stripe", "kind": "sync", "protocol": "REST", "label": "Charge" },
          { "id": "c3", "from": "api", "to": "db", "kind": "sync", "protocol": "SQL", "label": "Save order" }
        ],
        "flows": [
          { "id": "place-order", "name": "Place order", "steps": [
            { "conn": "c1", "note": "POST /orders {cart}" },
            { "conn": "c2", "note": "Charge the card; payment id back" },
            { "conn": "c3", "note": "Insert order with payment id" },
            { "conn": "c1", "note": "201 Created {orderId}", "reverse": true }
          ] }
        ]
      } }
  ],
  "deepDives": [
    { "title": "Retries on payment", "origin": "Question: what if Stripe times out after charging?",
      "messages": [ { "role": "note", "text": "Idempotency key per order; look it up before charging again." } ] }
  ]
}
-->
````

A larger real example: `docs/agent-orchestration-framework.md` (3 revisions, 5 flows, 4 deep dives).
