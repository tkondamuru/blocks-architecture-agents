# Blocks: chat-driven architecture diagrams

Describe a system and what already exists. Two agents sketch the architecture as a diagram, then you refine it
(simpler, more scalable, cheaper) one revision at a time.

```
┌ Chat ──────────────┐┌ Canvas ─────────────────────────┐┌ Refine ───────────┐
│ your message       ││ hand-drawn Mermaid diagram       ││ Simplify / Scale  │
│ ┌ reply ─────────┐ ││ green = added, amber = changed,  ││ Cheaper / Risks   │
│ │ mini diagram   │ ││ gray 🔒 = locked                 ││ simple│bal│scale  │
│ │ • ≤5 bullets   │ ││ click a box → "about X" in chat  ││ Constraints + Add │
│ │ ⚖ trade-offs   │ ││ step note stays until cleared    ││ Flows ▶ 🗑 steps  │
│ └────────────────┘ │└──────────────────────────────────┘└───────────────────┘
```

Stack: .NET 10 Blazor Server · Microsoft.Extensions.AI · Azure AI Foundry (OpenAI v1 endpoint) · Mermaid.js. No Node.

## Core idea

**The LLM never draws.** It edits a JSON **architecture model**. C# code turns that model into diagrams, diffs and checks.

```
            LLM decides WHAT                     code decides HOW it looks / if it's valid
  ┌──────────────────────────────┐        ┌────────────────────────────────────────────┐
  │ Architect → patch operations │ ─────► │ PatchApplier → Validator → Revision → Mermaid │
  │ Explainer → focus ids+bullets│ ─────► │ MermaidRenderer (mini diagram, highlights)    │
  └──────────────────────────────┘        └────────────────────────────────────────────┘
```

## Orchestration (one chat turn)

```
 user message (+ selected component)
        │
        ▼
 ┌──────────────────────────┐
 │ Router (gpt-5.4-mini) ~1s│── question ────────────┐
 └──┬──────┬────────────────┘                        │
    │      ├── advise ─► Advisor (gpt-5) ─► options[2-3] + ★ recommendation
    │      │             (no patches; "Use this" goes straight to the Architect)
    │      └── flow ───► Flow agent (mini) ─► steps from→to ─► C# maps to links ─► revision
    │                    (also the 🎞 build flow button on any Explainer answer)
           │ change                                  │
           ▼                                         │
 ┌──────────────────────┐   model JSON, constraints, last 8 messages
 │ Architect  (gpt-5)   │◄──────────────────────────────────────────┐
 └─────────┬────────────┘                        │                  │
           │ { intent, patches[], tradeoffs[], suggestedConstraints[] }
           ▼                                     │                  │
   no patches? ─────────yes──────────────────────┤                  │
           │ patches                             │                  │
           ▼                                     │                  │
 ┌──────────────────────┐                        │                  │
 │ PatchApplier (C#)    │ apply to a COPY        │                  │
 └─────────┬────────────┘                        │                  │
           ▼                                     │                  │
 ┌──────────────────────┐   errors? ─────────────┼── retry (≤2) ────┘
 │ Validator (C#)       │   send errors back     │
 └─────────┬────────────┘                        │
           │ ok                                  │
           ▼                                     │
 ┌──────────────────────┐                        │
 │ New Revision rN      │ diff computed in C#    │
 └─────────┬────────────┘                        │
           ▼                                     ▼
 ┌─────────────────────────────────────────────────────┐
 │ Explainer (gpt-5.4-mini)                            │
 │ → { focus[], bullets[≤5], flowId?, detail? }        │
 └─────────┬───────────────────────────────────────────┘
           ▼
 MermaidRenderer: mini diagram of focus/flow → chat reply
 Canvas: change → diff colors · question → focus highlight
```

| Step | Who | Why |
|---|---|---|
| Route | **Router** (`gpt-5.4-mini`, ~1s) | Questions ("why is X here?") skip the Architect, so clarifications answer in seconds instead of ~20–60s. |
| Advise | **Advisor** (`gpt-5`) | "Redis or Cosmos for X?" → 2–3 options with pros, cons, fit with constraints, one recommendation. Changes nothing; each option carries a ready request for the Architect. |
| Propose change | **Architect** (`gpt-5`, reasoning) | Design decisions and trade-offs need the stronger model. Returns *patches*, not a full model, so diagrams stay stable between turns. |
| Apply patches | `PatchApplier` (code) | Deterministic. Works on a copy; the current revision is never mutated. |
| Check | `Validator` (code) | Integrity (ids, links, flows) and constraints (locked components, must-use, must-not). Errors go back to the Architect, at most 2 retries. |
| Save | `ProjectStore` (code) | New revision with parent link + diff → revision history, branching from any revision. |
| Explain | **Explainer** (`gpt-5.4-mini`, fast) | Short annotation only. It picks *which components to show*; code draws them. |
| Flow | **Flow agent** (`gpt-5.4-mini`) | Turns an Explainer answer into ordered from→to steps with notes. Code reuses an existing link (same or reverse direction) and draws a new one only when two components have none. Saved as a revision. |
| Deep dive | **Deep-dive agent** (`gpt-5`) | Q&A cards on one topic in its own tab: your question reframed, a short answer, suggested next questions, "go deeper" on demand. Never patches; "Apply" drafts a change request you edit and send. |

### Why six agents

- **Router**: tiny classifier: question, advise, flow or change. Keeps the slow model off the clarification path.
- **Architect**: slow, careful, writes structure. Never talks prose to the user.
- **Explainer**: fast, brief, visual. Also answers clarifying questions ("why is X here?") without changing anything.
- **Advisor**: same model as the Architect, different job: compare choices honestly. No patch ability, so asking for options can never change the diagram.
- **Flow agent**: the Architect no longer writes flows (they were thin). The Explainer explains well, so the flow is built *from* its answer.
- **Deep-dive agent**: the Explainer stays brief; long, focused discussion happens in its own tab, and only reaches the diagram through a change request you approve.
- If the Router guesses "change" but the Architect returns no patches, the turn falls back to Explainer-only.
- Every reply shows which agent answered (`→ Explainer`, `→ Advisor (you)`…). Wrong one? **re-send as…** sends the same message to another agent, skipping the Router.

Typical timings seen: Router ~1s · Architect 20–70s (first design is the longest) · Explainer ~1s.
The server log prints each step's duration.

## Flows

```
Explainer answer ── 🎞 build flow ──► Flow agent ──► revision "Flow: <name>"
                                                        │
Sidebar  FLOWS                                          ▼
  ▾ Cross-instance message   ⚠ stale   ▶  🗑
     1. Sender → App Service       note…     ← click a step: it stays highlighted
     2. App Service → Cosmos DB    note…        with its note, until Clear highlight
```

- ▶ plays 2.5 s per step; the step list stays open, so you can read it afterwards.
- On the step's link: sender green, receiver orange, blue dashes running the way the data moves, an orange arrowhead
  into the receiver and a blue chevron just out of the sender. A reply that walks a link against its drawn arrow gets the
  same (`wwwroot/js/diagram.js`, `flowArrows`). A step inside one component gets an animated dashed border instead.
- 🗑 deletes as a new revision ("Removed flow: X"); the previous revision still has it.
- ✎ renames as a new revision ("Renamed flow: X → Y"; Enter saves, Esc cancels). The id and its place in the list stay.
- **✎ edit steps** (open a flow) fixes what the Flow agent got slightly wrong, with no model call: each step picks a link and direction ("A → B" or "B → A (reply)") or "inside X" for work done in one component, plus its note. ↑ ↓ reorder, ＋ adds a step below, 🗑 removes one. Save makes one revision ("Edited flow steps: X") and clears ⚠ stale.
- ⚠ stale: a later change removed a link the flow used or pointed it elsewhere. Rebuild it from a new explanation, or delete it.
- The Architect never writes flows (any `setFlow` it sends is dropped).

## Deep dives

The Explainer is brief on purpose. To learn one topic at your own pace, click **🔍 deep dive** under an Explainer or Advisor answer.
A dive is a stack of Q&A cards: ask in your own words, and each question comes back reframed, with a short answer.

```
 [ Diagram ] [ 🔍 Cosmos DB for messages ]          tabs above the canvas
 ┌─────────────────────────────────────────────────┐
 │ 🔍 Cosmos DB for messages  ✎       💲 $0.07  🗑  │
 │ Started at r11 ▸ · main diagram now at r12 ▸    │  ▸ shows that revision's diagram inline
 │ Azure-based chat app with … backed by …         │  one-line summary (opening)
 │ ┌ Q1 Why do we store chat messages in Cosmos DB? │  your question, reframed
 │ │  • … 3-6 bullets, ≤1 small diagram or table    │  short answer
 │ │  go deeper ▸                         $0.02     │  long answer to this card only
 │ └ Q2 … you asked: "so cosmos is better bc scale?"│
 │    Next: [What breaks with a hot partition?] […] │  suggested questions: one click asks
 │ ↪ Sent to the main diagram: "…"  view r12        │
 │ [ ask… ]     ↪ Apply to main diagram       Ask   │
 └─────────────────────────────────────────────────┘
```

- **Deep-dive agent** (`gpt-5`, deployment role `DeepDive`), structured output: `question` (reframed), `answer` (short Markdown), `next` (2-3 questions).
  **go deeper ▸** is a separate call for that card's question (250-600 words, headings, tables, diagrams).
- Mermaid teaching diagrams may show things the main diagram doesn't (partitions, RU/s). A diagram that doesn't parse shows its code instead.
- It sees the latest diagram, constraints, the answer it branched from and the dive so far (the last 12 turns in full; older ones as their questions only).
- **It never changes the diagram.** ↪ Apply to main diagram drafts one change request (mini). You edit it, then **Send to Architect**
  runs it through the main chat as a normal change. The dive records the revision it made.
- The tab keeps where it started (rN) and shows where the design is now, so it reads as "initial design → what it became".
- ✎ rename, 🗑 delete (with confirmation; it can't be restored). Its cost counts in the project total.
- In the Markdown export each dive is a section of numbered Q/A pairs (with your own words and any "deeper" text).
- 📝 **Notes** between questions: your own Markdown (live preview), sent to the agent as settled context; 🗑 deletes one question.

## Design tabs (forks)

To try a bigger design without losing the one you have, click **⑂ Fork** above the canvas.

```
Revisions are a tree (ParentId):

r1 ─ … ─ r10                 ◫ Original                  (head r10)
           └─ r11 ─ r12      ◫ Event Hub + Cosmos        (head r12, forked at r10)
```

- A fork copies the diagram on screen (its flows come with it) and the constraints; it starts with an **empty chat**.
- **Each tab has its own chat, constraints, head and revision list** (its own revisions plus the ones before "⑂ forked here").
  The open tab's chat/constraints live in `Project.Messages/Constraints`; closed tabs keep theirs in `Project.Variants`,
  so the Router, Architect and panels work unchanged. Tabs are locked while an agent is working.
- **Deep dives are shared** across tabs; each remembers the tab it began in, reads that tab's diagram, and its Apply goes there.
- ✎ rename, 🗑 delete a tab (with confirmation; its cost stays in the project total). Export writes the open tab.
- Tabs (diagram tabs and deep dives) sit in the order they were created; **drag a tab** onto another to move it there (saved in `TabOrder`).

## Markdown export (study notes)

📁 → **⤓ Markdown** downloads `<project title>.md`, a note that reads in Obsidian, on GitHub, or in any Markdown editor:

```
---  properties (title, description, revision, complexity, cost)  ---
# Title  > description
## Diagram            Mermaid (plain look, so every viewer renders it)
## Components         table, 🔒 = existing
## Connections        table
## Constraints        active ones
## Flows              per flow: mini diagram + numbered steps (⚠ stale marked)
## Decisions          revision chain up to the one on screen, with ⚖ trade-offs
## Questions and answers   Explainer answers + Advisor option tables with ★
## Deep dives          each dive: start revision, Q&A, answers, what was applied
```

Drop it into an Obsidian vault folder as is. No plugin; Blocks never talks to Obsidian.

## Constraints

| Kind | Example | Enforced by |
|---|---|---|
| `existing` | "Oracle 19c stays on-prem" → 🔒 component | Code: a locked component can't be removed, merged or have its tech changed |
| `must-use` / `must-not` | "No Kubernetes" (match tech: `Kubernetes`) | Code: substring match on component tech/name |
| `nfr` | "≤ 500 orders/min" | Architect prompt only |
| *pending* | Suggested by the Architect from your words | Not enforced until you click ✓ |

An `existing` constraint without a component: the Architect adds one and binds it with `constraintId`. Only that
binding locks a component; the LLM can't lock things on its own.

## Model (source of truth)

```
ArchitectureModel
├─ components[]  id (kebab-case), name, type, tech, boundary
├─ connections[] id, from, to, kind (sync|async|stream), protocol, label
├─ boundaries[]  id, name, kind (container|network|region|trust-zone|team), parent
├─ flows[]       id, name, stale, steps[{conn, note, reverse}]   ← Flows panel
└─ complexity    simple | balanced | scalable
Project.deepDives[]  id, title, startRevisionId, origin, summary, messages[{role: user|assistant|applied, question, text, deeper, next, revisionId, calls}]
```

Patch ops: `addComponent`, `updateComponent`, `removeComponent`, `mergeComponents`, `connect`, `disconnect`,
`updateConnection`, `addBoundary`, `removeBoundary`, `moveToBoundary`, `setFlow`, `removeFlow`, `setComplexity`.

## Code map

| File | What |
|---|---|
| `Model/Architecture.cs` | Schema types, agent contracts, revisions |
| `Model/PatchApplier.cs` | Patch ops + diff |
| `Model/Validator.cs` | Integrity + constraint checks |
| `Model/MermaidRenderer.cs` | Model → Mermaid (canvas, mini diagrams, flow steps, highlights) |
| `Model/MarkdownExport.cs` | Project → Markdown study note (📁 → ⤓ Markdown, `/projects/{id}/notes.md`) |
| `Agents/Agents.cs` | Foundry clients per role, shared context, Router, Architect, Advisor, Flow and Explainer prompts |
| `Agents/DeepDive.cs` | Deep-dive agent (gpt-5 tutor, Markdown + Mermaid) + service that runs a dive and drafts "apply" requests |
| `Components/MarkdownView.razor` | Agent Markdown → HTML (Markdig, raw HTML off) with ```mermaid blocks drawn as diagrams |
| `Agents/Orchestrator.cs` | The turn loop above + `ProjectStore` (one JSON file per project) |
| `Components/Pages/Home.razor` | Layout, sending, canvas highlight + flow playback |
| `Components/Panels/*.razor` | ChatMessage (incl. "→ agent" route + re-send), DeepDiveView, FlowsPanel, ConstraintsPanel, ProjectsDrawer, BlocksDrawer |
| `Components/Ui.cs` | Small display helpers (names, $, step titles, route → agent label) |
| `wwwroot/js/diagram.js` | The only JS: render Mermaid, report node clicks |

## Setup

`appsettings.json`:

```json
"Foundry": {
  "Endpoint": "https://<resource>.openai.azure.com/openai/v1/",
  "Deployments": { "Architect": "gpt-5", "Advisor": "gpt-5", "Explainer": "gpt-5.4-mini", "Router": "gpt-5.4-mini", "Flow": "gpt-5.4-mini", "DeepDive": "gpt-5" }
}
```

API key as an environment variable. Without one, the app uses your Azure login (`az login`) and needs the
*Cognitive Services OpenAI User* role.

```powershell
[Environment]::SetEnvironmentVariable("Foundry__ApiKey", "<key>", "User")
dotnet run --launch-profile http
```

Open http://localhost:5029. Use **📁 → ⤒ Import** with `docs/agent-orchestration-framework.md` to try the canvas without calling a model.

## Import

**📁 → ⤒ Import** makes a new project from a file, with no model calls:

- **A Blocks Markdown note** (⤓ Markdown). Every export ends with a hidden `<!-- blocks:import … -->` block that holds
  the diagram on screen, flows, active constraints and deep dives, so an export imports back.
  Obsidian and GitHub don't show the block.
- **A JSON file:** the same import shape (`title`, `description`, `constraints`, `revisions[{trigger, model}]`, `deepDives`),
  or a bare model from ⤓ JSON.

**⤓ Format** downloads [`docs/blocks-import-format.md`](docs/blocks-import-format.md): the rules and a worked example.
Give it to any agent (or person) describing another system, and it can write an importable file. No code is needed, just
Markdown with one JSON block. [`docs/agent-orchestration-framework.md`](docs/agent-orchestration-framework.md) is a larger example.

Revisions are replayed in order, so a hand-made file can tell how a design grew (r1 core, r2 add-ons, …).
Each one goes through the Validator, and an invalid file is refused with the reason.
Deep dives come in as notes and Q&A; ask in them to continue.

**⤒ Update** applies a newer file to the open project (and its open tab):
- The file's last revision becomes one new revision (none if the diagram is unchanged).
- Its constraints and description replace the current ones.
- Deep dives match by title: new notes and answers are added, and your own stay.

This lets an outside agent keep a diagram current while you keep asking it questions.

## Local-only projects

**📁 → ✎ → 🔒 Local only** (or `"localOnly": true` in an import file) means the project never sends anything to Foundry.
It's for systems drawn and explained by your own agents, where Foundry has no context and would only guess.
- The chat box, Refine buttons, re-send, build flow, deep-dive questions, Apply and ✨ are off.
- Manual edits still work: flow steps, renames, constraints and deep-dive notes.
- The gate sits in `MeteredChatClient`, which every model call passes through, so a missed button still can't reach Foundry.

## Existing blocks (catalog)

**🧱 Existing** (top of the sidebar) opens a side drawer: a table of common building blocks grouped by
Edge & gateway, Identity & security, Data, Messaging, Compute, External; **+ Add** or **Lock** per row. It's defined in `Model/Catalog.cs`.

```
click row  ─► already on the diagram? (same id, or name/tech mentions it: "App Gateway (WAF)" = WAF)
                 yes ─► lock that component
                 no  ─► add it in code (revision "Existing: X", no model call) and lock it
```

Lock blocks **before** describing the system: the Architect then designs around them and connects them instead of
inventing its own. Anything not in the catalog: add an *existing* constraint and leave the component on
**(agent adds it)**. The Architect adds it on the next change and binds the lock.

## Storage

Each project is one readable JSON file: `App_Data/projects/{yyyyMMdd-HHmmss}.json`, holding the chat, every revision
(model + patches + diff + trade-offs) and the constraints. It is saved after every turn. Nothing is deleted:
**📁** (top of the sidebar) opens the Projects drawer: each row shows the name and a short description.
**Open ↗** switches (the drawer stays open), **✎** edits name and description (**✨ AI rewrite** asks the mini model, ~$0.001),
**ⓘ** shows id, calls, tokens and cost, **🗑** moves the file to `App_Data/projects/deleted/` (not erased; move it back to restore).
The description is written automatically after the first design. **+ New** starts another file. **⤓ JSON** downloads the current
diagram model only (`/projects/{id}/model.json`).

## Cost

```
agent ──► MeteredChatClient ──► Foundry
                │ response.Usage (tokens)
                ▼
          ApiCall {agent, in, cached, out, reasoning, s, $}
                │ Meter.Calls → the reply being built
                ▼
          ChatEntry.Calls  ──saved──►  App_Data/projects/{id}.json
```

- Every Foundry call (Router, each Architect attempt, Explainer and its retry) is recorded on the reply it belongs to.
- **💲** under a reply opens a per-call table. The sidebar shows the project total, summed from the saved replies.
- Cost = (uncached input × Input + cached input × CachedInput + output × Output) / 1M. Output includes gpt-5's reasoning tokens.
- Prices (USD per 1M tokens) are in `appsettings.json` → `Foundry:Prices:{deployment}`. They are list-price **estimates**;
  check your Azure pricing page or invoice for your region and deployment type. A deployment with no price shows $0.
- The server log prints `Turn cost $… ; project total $…` after each turn.
