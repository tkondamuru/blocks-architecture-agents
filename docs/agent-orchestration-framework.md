---
title: "Agent orchestration framework"
tags: [architecture, blocks, agents]
---

# Agent orchestration framework

> How Blocks runs agents: an Orchestrator routes each chat turn to Router, Architect, Advisor or Explainer on Azure AI Foundry, and code validates every change.

**Import:** in Blocks, open 📁 Projects → ⤒ Import and pick this file. You get a new project with 3 revisions
(r1 core loop, r2 add-ons, r3 flows), 5 flows, 5 constraints and 4 deep-dive tabs. No model calls.

```
                         ┌──────────── core loop ──────────────────────────────┐
Blazor UI ─SendAsync─► Orchestrator ─classify─► Router (mini)                   │
   ▲                     │  ├─propose─► Architect (gpt-5) ◄─errors─┐            │
   │                     │  ├─compare─► Advisor  (gpt-5)           │            │
   │                     │  ├─annotate► Explainer (mini)           │            │
   │                     │  ├─apply──► Patch Applier ─► Validator ─┘            │
   │                     │  ├─add revision──► Project Store (JSON files)        │
   └─────────────────────┴─focus diagram──► Mermaid Renderer                    │
                         └──────────────────────────────────────────────────────┘
 every agent ─chat call─► LLM Client (per role, metered) ─HTTPS─► Azure AI Foundry
 add-ons:  Orchestrator ─► Flow Agent (mini)      Blazor UI ─► Deep Dive (gpt-5)
```

## Revisions

1. **r1 Core loop:** Router, Architect, Advisor, Explainer; Patch Applier and Validator in code.
2. **r2 Add-ons:** Flow Agent and Deep Dive, with the core loop unchanged.
3. **r3 Flows:** Change request, Question, Advise then apply, Build a flow, Deep dive and Apply.

## Flows

- **Change request** (13 steps)
- **Question** (7 steps)
- **Advise, then apply** (8 steps)
- **Build a flow** (8 steps)
- **Deep dive and Apply** (7 steps)

## What each agent sees

| Agent | Model | Gets | Returns | Can change the diagram? |
|---|---|---|---|---|
| Router | mini | The last ~3 messages and the new one. No model JSON. | One word: question, advise, flow or change | No. Skipped while the diagram has no links (intent is change). |
| Architect | gpt-5 | Shared context + the request + the last attempt's errors | Intent, patches, trade-offs, suggested constraints | **Yes, by patches only.** Code strips any flow patches. |
| Explainer | mini | Shared context + the question, or the change's diff and trade-offs | Up to 5 bullets, focus ids, a flow id, optional detail | No |
| Advisor | gpt-5 | Shared context + the question | 2-3 options (pros, cons, fit, change request), a recommendation | No. "Use this" goes back as a change. |
| Flow (add-on) | mini | Shared context + the explanation; on retry, the errors and the expected JSON shape | A name and steps (from, to, note, label) | Indirectly: code maps steps to links and saves them with setFlow. |
| Deep Dive (add-on) | gpt-5 | Its tab's latest model and active constraints, the reply it branched from, the whole dive history | Q&A cards, "Deeper" text | No. Apply drafts a change request (mini) for the main chat. |

**Shared context** (`Context.Build` in Agents.cs): the full model JSON, active constraints, the last ~8 chat messages, and the selected component, if any.

## Design principles

- **Code is the referee.** Agents propose, and plain C# applies and validates. A bad answer becomes a list of errors fed back to the agent, never a broken diagram.
- **Patches, not redraws.** The Architect edits by patch operations with stable ids, so diffs, undo, flows and locked components survive every change.
- **One client per role.** `Llm.For("Architect")` reads `Foundry:Deployments:Architect`, so changing a role's model is config, not code. Judgement (Architect, Advisor, Deep Dive) uses gpt-5; cheap, frequent work (Router, Explainer, Flow) uses mini.
- **Metering rides along.** `MeteredChatClient` wraps every client, and an AsyncLocal (`Meter.Calls`) points at the reply being built, so each reply knows its own cost.
- **Every change is a revision.** Revisions form a tree (fork tabs branch it), so anything can be viewed or undone.
- **Small-model lesson:** mini sometimes sends back the JSON schema instead of filling it. Fixes: the Router answers in plain text, the Explainer retries once, the Flow agent detects the echo, salvages what it can and retries with the expected shape.
- **Lifetimes:** Project Store and LLM Client are singletons; the agents and Orchestrator are scoped (one per Blazor circuit).

## Deep dives (open as tabs after import)

- **What each agent sees**: the context table and principles above, as a note.
- **Why patches, not redraws?**: Starting question: what do stable ids and patches buy us (diffs, undo, flows, locked components), what goes wrong when a model redraws the whole JSON, and when would a full redraw be the better choice?
- **The retry loop**: Starting question: which errors go back to the Architect, why at most 2 retries, what the user sees when all 3 attempts fail, and whether the Validator should send warnings back too.
- **Context budget and cost**: Starting question: the full model JSON and ~8 messages go to most agents. At what diagram size does that matter, and what to trim first (history, model JSON, or the Router's input)?

---
_Made for Blocks import._

<!-- blocks:import
{
 "title": "Agent orchestration framework",
 "description": "How Blocks runs agents: an Orchestrator routes each chat turn to Router, Architect, Advisor or Explainer on Azure AI Foundry, with code validating every change.",
 "constraints": [
  {
   "id": "k1",
   "kind": "existing",
   "text": "Azure AI Foundry with gpt-5 and gpt-5.4-mini deployments",
   "componentId": "foundry"
  },
  {
   "id": "k2",
   "kind": "must-use",
   "text": "Blazor Server (C#)",
   "matchTech": "Blazor"
  },
  {
   "id": "k3",
   "kind": "must-not",
   "text": "No Node.js",
   "matchTech": "Node"
  },
  {
   "id": "k4",
   "kind": "nfr",
   "text": "Every model call is metered for tokens and cost"
  },
  {
   "id": "k5",
   "kind": "nfr",
   "text": "The diagram changes only through validated patches"
  }
 ],
 "revisions": [
  {
   "trigger": "Core loop: Router, Architect, Advisor, Explainer; code applies and validates",
   "model": {
    "name": "Agent Orchestration",
    "complexity": "balanced",
    "components": [
     {
      "id": "user",
      "name": "User",
      "type": "client",
      "tech": "Browser"
     },
     {
      "id": "ui",
      "name": "Blazor UI",
      "type": "frontend",
      "tech": "Blazor Server",
      "boundary": "app",
      "notes": "Home.razor + panels; one SignalR circuit per user"
     },
     {
      "id": "orch",
      "name": "Orchestrator",
      "type": "service",
      "tech": "C# class",
      "boundary": "app",
      "notes": "Orchestrator.cs: runs one chat turn"
     },
     {
      "id": "router",
      "name": "Router",
      "type": "function",
      "tech": "gpt-5.4-mini",
      "boundary": "agents",
      "notes": "Agents.cs RouterAgent: one word back"
     },
     {
      "id": "architect",
      "name": "Architect",
      "type": "service",
      "tech": "gpt-5",
      "boundary": "agents",
      "notes": "Agents.cs ArchitectAgent: patch operations"
     },
     {
      "id": "advisor",
      "name": "Advisor",
      "type": "service",
      "tech": "gpt-5",
      "boundary": "agents",
      "notes": "Agents.cs AdvisorAgent: options, no changes"
     },
     {
      "id": "explainer",
      "name": "Explainer",
      "type": "service",
      "tech": "gpt-5.4-mini",
      "boundary": "agents",
      "notes": "Agents.cs ExplainerAgent: bullets + focus ids"
     },
     {
      "id": "patcher",
      "name": "Patch Applier",
      "type": "service",
      "tech": "C# class",
      "boundary": "code",
      "notes": "PatchApplier.cs: applies patches to a copy"
     },
     {
      "id": "validator",
      "name": "Validator",
      "type": "service",
      "tech": "C# class",
      "boundary": "code",
      "notes": "Validator.cs: integrity + constraints"
     },
     {
      "id": "renderer",
      "name": "Mermaid Renderer",
      "type": "service",
      "tech": "C# + Mermaid",
      "boundary": "code",
      "notes": "MermaidRenderer.cs: model to Mermaid text"
     },
     {
      "id": "store",
      "name": "Project Store",
      "type": "storage",
      "tech": "JSON files",
      "boundary": "app",
      "notes": "ProjectStore: App_Data/projects/{id}.json"
     },
     {
      "id": "llm",
      "name": "LLM Client",
      "type": "gateway",
      "tech": "MS.Extensions.AI",
      "boundary": "app",
      "notes": "Llm.For(role) + MeteredChatClient"
     },
     {
      "id": "foundry",
      "name": "Azure AI Foundry",
      "type": "external",
      "tech": "Foundry models",
      "boundary": "azure"
     }
    ],
    "connections": [
     {
      "id": "c1",
      "from": "user",
      "to": "ui",
      "kind": "sync",
      "label": "Message",
      "protocol": "SignalR"
     },
     {
      "id": "c2",
      "from": "ui",
      "to": "orch",
      "kind": "sync",
      "label": "SendAsync"
     },
     {
      "id": "c3",
      "from": "orch",
      "to": "router",
      "kind": "sync",
      "label": "Classify"
     },
     {
      "id": "c4",
      "from": "orch",
      "to": "architect",
      "kind": "sync",
      "label": "Propose"
     },
     {
      "id": "c5",
      "from": "orch",
      "to": "advisor",
      "kind": "sync",
      "label": "Compare"
     },
     {
      "id": "c6",
      "from": "orch",
      "to": "explainer",
      "kind": "sync",
      "label": "Annotate"
     },
     {
      "id": "c7",
      "from": "orch",
      "to": "patcher",
      "kind": "sync",
      "label": "Apply patches"
     },
     {
      "id": "c8",
      "from": "orch",
      "to": "validator",
      "kind": "sync",
      "label": "Validate"
     },
     {
      "id": "c9",
      "from": "orch",
      "to": "store",
      "kind": "sync",
      "label": "Add revision"
     },
     {
      "id": "c10",
      "from": "orch",
      "to": "renderer",
      "kind": "sync",
      "label": "Focus diagram"
     },
     {
      "id": "c11",
      "from": "ui",
      "to": "store",
      "kind": "sync",
      "label": "Read project"
     },
     {
      "id": "c12",
      "from": "router",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c13",
      "from": "architect",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c14",
      "from": "advisor",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c15",
      "from": "explainer",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c16",
      "from": "llm",
      "to": "foundry",
      "kind": "sync",
      "label": "Chat API",
      "protocol": "HTTPS"
     },
     {
      "id": "c17",
      "from": "ui",
      "to": "renderer",
      "kind": "sync",
      "label": "Draw canvas"
     }
    ],
    "boundaries": [
     {
      "id": "app",
      "name": "Blocks app",
      "kind": "container"
     },
     {
      "id": "agents",
      "name": "Agents",
      "kind": "container",
      "parent": "app"
     },
     {
      "id": "code",
      "name": "Deterministic code",
      "kind": "container",
      "parent": "app"
     },
     {
      "id": "azure",
      "name": "Azure",
      "kind": "network"
     }
    ],
    "flows": []
   },
   "tradeoffs": [
    "Code validates every change: safer, one extra step per turn",
    "Two model sizes: gpt-5 for judgement, mini for cheap steps"
   ]
  },
  {
   "trigger": "Add-ons: Flow Agent and Deep Dive, core loop unchanged",
   "model": {
    "name": "Agent Orchestration",
    "complexity": "balanced",
    "components": [
     {
      "id": "user",
      "name": "User",
      "type": "client",
      "tech": "Browser"
     },
     {
      "id": "ui",
      "name": "Blazor UI",
      "type": "frontend",
      "tech": "Blazor Server",
      "boundary": "app",
      "notes": "Home.razor + panels; one SignalR circuit per user"
     },
     {
      "id": "orch",
      "name": "Orchestrator",
      "type": "service",
      "tech": "C# class",
      "boundary": "app",
      "notes": "Orchestrator.cs: runs one chat turn"
     },
     {
      "id": "router",
      "name": "Router",
      "type": "function",
      "tech": "gpt-5.4-mini",
      "boundary": "agents",
      "notes": "Agents.cs RouterAgent: one word back"
     },
     {
      "id": "architect",
      "name": "Architect",
      "type": "service",
      "tech": "gpt-5",
      "boundary": "agents",
      "notes": "Agents.cs ArchitectAgent: patch operations"
     },
     {
      "id": "advisor",
      "name": "Advisor",
      "type": "service",
      "tech": "gpt-5",
      "boundary": "agents",
      "notes": "Agents.cs AdvisorAgent: options, no changes"
     },
     {
      "id": "explainer",
      "name": "Explainer",
      "type": "service",
      "tech": "gpt-5.4-mini",
      "boundary": "agents",
      "notes": "Agents.cs ExplainerAgent: bullets + focus ids"
     },
     {
      "id": "patcher",
      "name": "Patch Applier",
      "type": "service",
      "tech": "C# class",
      "boundary": "code",
      "notes": "PatchApplier.cs: applies patches to a copy"
     },
     {
      "id": "validator",
      "name": "Validator",
      "type": "service",
      "tech": "C# class",
      "boundary": "code",
      "notes": "Validator.cs: integrity + constraints"
     },
     {
      "id": "renderer",
      "name": "Mermaid Renderer",
      "type": "service",
      "tech": "C# + Mermaid",
      "boundary": "code",
      "notes": "MermaidRenderer.cs: model to Mermaid text"
     },
     {
      "id": "store",
      "name": "Project Store",
      "type": "storage",
      "tech": "JSON files",
      "boundary": "app",
      "notes": "ProjectStore: App_Data/projects/{id}.json"
     },
     {
      "id": "llm",
      "name": "LLM Client",
      "type": "gateway",
      "tech": "MS.Extensions.AI",
      "boundary": "app",
      "notes": "Llm.For(role) + MeteredChatClient"
     },
     {
      "id": "foundry",
      "name": "Azure AI Foundry",
      "type": "external",
      "tech": "Foundry models",
      "boundary": "azure"
     },
     {
      "id": "flow-agent",
      "name": "Flow Agent",
      "type": "service",
      "tech": "gpt-5.4-mini",
      "boundary": "agents",
      "notes": "Agents.cs FlowAgent: steps between components"
     },
     {
      "id": "deep-dive",
      "name": "Deep Dive",
      "type": "service",
      "tech": "gpt-5",
      "boundary": "agents",
      "notes": "DeepDive.cs: read-only Q&A thread"
     }
    ],
    "connections": [
     {
      "id": "c1",
      "from": "user",
      "to": "ui",
      "kind": "sync",
      "label": "Message",
      "protocol": "SignalR"
     },
     {
      "id": "c2",
      "from": "ui",
      "to": "orch",
      "kind": "sync",
      "label": "SendAsync"
     },
     {
      "id": "c3",
      "from": "orch",
      "to": "router",
      "kind": "sync",
      "label": "Classify"
     },
     {
      "id": "c4",
      "from": "orch",
      "to": "architect",
      "kind": "sync",
      "label": "Propose"
     },
     {
      "id": "c5",
      "from": "orch",
      "to": "advisor",
      "kind": "sync",
      "label": "Compare"
     },
     {
      "id": "c6",
      "from": "orch",
      "to": "explainer",
      "kind": "sync",
      "label": "Annotate"
     },
     {
      "id": "c7",
      "from": "orch",
      "to": "patcher",
      "kind": "sync",
      "label": "Apply patches"
     },
     {
      "id": "c8",
      "from": "orch",
      "to": "validator",
      "kind": "sync",
      "label": "Validate"
     },
     {
      "id": "c9",
      "from": "orch",
      "to": "store",
      "kind": "sync",
      "label": "Add revision"
     },
     {
      "id": "c10",
      "from": "orch",
      "to": "renderer",
      "kind": "sync",
      "label": "Focus diagram"
     },
     {
      "id": "c11",
      "from": "ui",
      "to": "store",
      "kind": "sync",
      "label": "Read project"
     },
     {
      "id": "c12",
      "from": "router",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c13",
      "from": "architect",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c14",
      "from": "advisor",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c15",
      "from": "explainer",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c16",
      "from": "llm",
      "to": "foundry",
      "kind": "sync",
      "label": "Chat API",
      "protocol": "HTTPS"
     },
     {
      "id": "c17",
      "from": "ui",
      "to": "renderer",
      "kind": "sync",
      "label": "Draw canvas"
     },
     {
      "id": "c18",
      "from": "orch",
      "to": "flow-agent",
      "kind": "sync",
      "label": "Draft flow"
     },
     {
      "id": "c19",
      "from": "flow-agent",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c20",
      "from": "ui",
      "to": "deep-dive",
      "kind": "sync",
      "label": "Ask"
     },
     {
      "id": "c21",
      "from": "deep-dive",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c22",
      "from": "deep-dive",
      "to": "store",
      "kind": "sync",
      "label": "Model + Q&A"
     }
    ],
    "boundaries": [
     {
      "id": "app",
      "name": "Blocks app",
      "kind": "container"
     },
     {
      "id": "agents",
      "name": "Agents",
      "kind": "container",
      "parent": "app"
     },
     {
      "id": "code",
      "name": "Deterministic code",
      "kind": "container",
      "parent": "app"
     },
     {
      "id": "azure",
      "name": "Azure",
      "kind": "network"
     }
    ],
    "flows": []
   },
   "tradeoffs": [
    "Deep Dive is read-only: changes still go through the Architect"
   ]
  },
  {
   "trigger": "Flows: how a turn runs",
   "model": {
    "name": "Agent Orchestration",
    "complexity": "balanced",
    "components": [
     {
      "id": "user",
      "name": "User",
      "type": "client",
      "tech": "Browser"
     },
     {
      "id": "ui",
      "name": "Blazor UI",
      "type": "frontend",
      "tech": "Blazor Server",
      "boundary": "app",
      "notes": "Home.razor + panels; one SignalR circuit per user"
     },
     {
      "id": "orch",
      "name": "Orchestrator",
      "type": "service",
      "tech": "C# class",
      "boundary": "app",
      "notes": "Orchestrator.cs: runs one chat turn"
     },
     {
      "id": "router",
      "name": "Router",
      "type": "function",
      "tech": "gpt-5.4-mini",
      "boundary": "agents",
      "notes": "Agents.cs RouterAgent: one word back"
     },
     {
      "id": "architect",
      "name": "Architect",
      "type": "service",
      "tech": "gpt-5",
      "boundary": "agents",
      "notes": "Agents.cs ArchitectAgent: patch operations"
     },
     {
      "id": "advisor",
      "name": "Advisor",
      "type": "service",
      "tech": "gpt-5",
      "boundary": "agents",
      "notes": "Agents.cs AdvisorAgent: options, no changes"
     },
     {
      "id": "explainer",
      "name": "Explainer",
      "type": "service",
      "tech": "gpt-5.4-mini",
      "boundary": "agents",
      "notes": "Agents.cs ExplainerAgent: bullets + focus ids"
     },
     {
      "id": "patcher",
      "name": "Patch Applier",
      "type": "service",
      "tech": "C# class",
      "boundary": "code",
      "notes": "PatchApplier.cs: applies patches to a copy"
     },
     {
      "id": "validator",
      "name": "Validator",
      "type": "service",
      "tech": "C# class",
      "boundary": "code",
      "notes": "Validator.cs: integrity + constraints"
     },
     {
      "id": "renderer",
      "name": "Mermaid Renderer",
      "type": "service",
      "tech": "C# + Mermaid",
      "boundary": "code",
      "notes": "MermaidRenderer.cs: model to Mermaid text"
     },
     {
      "id": "store",
      "name": "Project Store",
      "type": "storage",
      "tech": "JSON files",
      "boundary": "app",
      "notes": "ProjectStore: App_Data/projects/{id}.json"
     },
     {
      "id": "llm",
      "name": "LLM Client",
      "type": "gateway",
      "tech": "MS.Extensions.AI",
      "boundary": "app",
      "notes": "Llm.For(role) + MeteredChatClient"
     },
     {
      "id": "foundry",
      "name": "Azure AI Foundry",
      "type": "external",
      "tech": "Foundry models",
      "boundary": "azure"
     },
     {
      "id": "flow-agent",
      "name": "Flow Agent",
      "type": "service",
      "tech": "gpt-5.4-mini",
      "boundary": "agents",
      "notes": "Agents.cs FlowAgent: steps between components"
     },
     {
      "id": "deep-dive",
      "name": "Deep Dive",
      "type": "service",
      "tech": "gpt-5",
      "boundary": "agents",
      "notes": "DeepDive.cs: read-only Q&A thread"
     }
    ],
    "connections": [
     {
      "id": "c1",
      "from": "user",
      "to": "ui",
      "kind": "sync",
      "label": "Message",
      "protocol": "SignalR"
     },
     {
      "id": "c2",
      "from": "ui",
      "to": "orch",
      "kind": "sync",
      "label": "SendAsync"
     },
     {
      "id": "c3",
      "from": "orch",
      "to": "router",
      "kind": "sync",
      "label": "Classify"
     },
     {
      "id": "c4",
      "from": "orch",
      "to": "architect",
      "kind": "sync",
      "label": "Propose"
     },
     {
      "id": "c5",
      "from": "orch",
      "to": "advisor",
      "kind": "sync",
      "label": "Compare"
     },
     {
      "id": "c6",
      "from": "orch",
      "to": "explainer",
      "kind": "sync",
      "label": "Annotate"
     },
     {
      "id": "c7",
      "from": "orch",
      "to": "patcher",
      "kind": "sync",
      "label": "Apply patches"
     },
     {
      "id": "c8",
      "from": "orch",
      "to": "validator",
      "kind": "sync",
      "label": "Validate"
     },
     {
      "id": "c9",
      "from": "orch",
      "to": "store",
      "kind": "sync",
      "label": "Add revision"
     },
     {
      "id": "c10",
      "from": "orch",
      "to": "renderer",
      "kind": "sync",
      "label": "Focus diagram"
     },
     {
      "id": "c11",
      "from": "ui",
      "to": "store",
      "kind": "sync",
      "label": "Read project"
     },
     {
      "id": "c12",
      "from": "router",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c13",
      "from": "architect",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c14",
      "from": "advisor",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c15",
      "from": "explainer",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c16",
      "from": "llm",
      "to": "foundry",
      "kind": "sync",
      "label": "Chat API",
      "protocol": "HTTPS"
     },
     {
      "id": "c17",
      "from": "ui",
      "to": "renderer",
      "kind": "sync",
      "label": "Draw canvas"
     },
     {
      "id": "c18",
      "from": "orch",
      "to": "flow-agent",
      "kind": "sync",
      "label": "Draft flow"
     },
     {
      "id": "c19",
      "from": "flow-agent",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c20",
      "from": "ui",
      "to": "deep-dive",
      "kind": "sync",
      "label": "Ask"
     },
     {
      "id": "c21",
      "from": "deep-dive",
      "to": "llm",
      "kind": "sync",
      "label": "Chat call"
     },
     {
      "id": "c22",
      "from": "deep-dive",
      "to": "store",
      "kind": "sync",
      "label": "Model + Q&A"
     }
    ],
    "boundaries": [
     {
      "id": "app",
      "name": "Blocks app",
      "kind": "container"
     },
     {
      "id": "agents",
      "name": "Agents",
      "kind": "container",
      "parent": "app"
     },
     {
      "id": "code",
      "name": "Deterministic code",
      "kind": "container",
      "parent": "app"
     },
     {
      "id": "azure",
      "name": "Azure",
      "kind": "network"
     }
    ],
    "flows": [
     {
      "id": "change-request",
      "name": "Change request",
      "steps": [
       {
        "conn": "c1",
        "note": "Types a change, e.g. 'add a Redis cache'"
       },
       {
        "conn": "c2",
        "note": "Text + selected component, if any"
       },
       {
        "conn": "c3",
        "note": "Last ~3 messages + the new one; replies 'change'"
       },
       {
        "conn": "c4",
        "note": "Shared context + request: asks for patches"
       },
       {
        "conn": "c13",
        "note": "Structured-output call to gpt-5"
       },
       {
        "conn": "c16",
        "note": "HTTPS to Foundry; tokens and cost recorded on the reply"
       },
       {
        "conn": "c4",
        "note": "Patches, trade-offs, suggested constraints",
        "reverse": true
       },
       {
        "conn": "c7",
        "note": "Applies the patches to a copy of the model"
       },
       {
        "conn": "c8",
        "note": "Integrity + constraints; errors go back to the Architect, max 2 retries"
       },
       {
        "conn": "c9",
        "note": "Valid: saved as a new revision"
       },
       {
        "conn": "c6",
        "note": "Diff + trade-offs; returns bullets and focus ids"
       },
       {
        "conn": "c10",
        "note": "Draws only the focused components for the reply"
       },
       {
        "conn": "c2",
        "note": "Reply shown; the canvas redraws the new revision",
        "reverse": true
       }
      ]
     },
     {
      "id": "question",
      "name": "Question",
      "steps": [
       {
        "conn": "c1",
        "note": "Asks, e.g. 'how is a change validated?'"
       },
       {
        "conn": "c2",
        "note": "Text + selected component, if any"
       },
       {
        "conn": "c3",
        "note": "Replies 'question': the Architect is skipped"
       },
       {
        "conn": "c6",
        "note": "Shared context + question"
       },
       {
        "conn": "c15",
        "note": "gpt-5.4-mini call: up to 5 bullets + focus ids"
       },
       {
        "conn": "c10",
        "note": "Focus ids become a small diagram"
       },
       {
        "conn": "c2",
        "note": "Bullets + diagram; no revision saved",
        "reverse": true
       }
      ]
     },
     {
      "id": "advise-then-apply",
      "name": "Advise, then apply",
      "steps": [
       {
        "conn": "c1",
        "note": "Asks which option is better"
       },
       {
        "conn": "c2",
        "note": "Text + selected component, if any"
       },
       {
        "conn": "c3",
        "note": "Replies 'advise'"
       },
       {
        "conn": "c5",
        "note": "Shared context + question"
       },
       {
        "conn": "c14",
        "note": "gpt-5: 2-3 options, pros, cons, one change request each"
       },
       {
        "conn": "c2",
        "note": "Options shown, each with 'Use this'",
        "reverse": true
       },
       {
        "conn": "c2",
        "note": "'Use this' sends that request as a change; skips the Router"
       },
       {
        "conn": "c4",
        "note": "From here it's the change-request path"
       }
      ]
     },
     {
      "id": "build-a-flow",
      "name": "Build a flow",
      "steps": [
       {
        "conn": "c2",
        "note": "'build flow' on an answer, or the Router said 'flow'"
       },
       {
        "conn": "c18",
        "note": "Shared context + the explanation to map"
       },
       {
        "conn": "c19",
        "note": "gpt-5.4-mini: JSON steps with from/to component ids"
       },
       {
        "conn": "c18",
        "note": "Flow name + steps; salvaged if the JSON is odd",
        "reverse": true
       },
       {
        "node": "orch",
        "note": "Maps each step to a link or its reverse; adds a link only if none"
       },
       {
        "conn": "c7",
        "note": "setFlow patch on a copy of the model"
       },
       {
        "conn": "c8",
        "note": "Errors go back to the Flow Agent with the expected JSON shape"
       },
       {
        "conn": "c9",
        "note": "Saved as a revision, so it can be undone"
       }
      ]
     },
     {
      "id": "deep-dive-and-apply",
      "name": "Deep dive and Apply",
      "steps": [
       {
        "conn": "c20",
        "note": "Opened from a reply: its question + answer is the origin"
       },
       {
        "conn": "c22",
        "note": "Reads its tab's latest model and constraints",
        "reverse": true
       },
       {
        "conn": "c21",
        "note": "gpt-5 with the whole dive history; answers as Q&A cards"
       },
       {
        "conn": "c20",
        "note": "Answer card: Deeper, notes, follow-ups",
        "reverse": true
       },
       {
        "conn": "c22",
        "note": "Saves the Q&A, notes and their cost"
       },
       {
        "conn": "c21",
        "note": "Apply: the mini model drafts one change request"
       },
       {
        "conn": "c2",
        "note": "The draft goes in as a normal change"
       }
      ]
     }
    ]
   }
  }
 ],
 "deepDives": [
  {
   "title": "What each agent sees",
   "origin": "Reference notes: the context each agent receives, what it returns, and the design principles of the framework.",
   "messages": [
    {
     "role": "note",
     "text": "## Context per agent\n\n| Agent | Model | Gets | Returns | Can change the diagram? |\n|---|---|---|---|---|\n| Router | mini | The last ~3 messages and the new one. No model JSON. | One word: question, advise, flow or change | No. Skipped while the diagram has no links (intent is change). |\n| Architect | gpt-5 | Shared context + the request + the last attempt's errors | Intent, patches, trade-offs, suggested constraints | **Yes, by patches only.** Code strips any flow patches. |\n| Explainer | mini | Shared context + the question, or the change's diff and trade-offs | Up to 5 bullets, focus ids, a flow id, optional detail | No |\n| Advisor | gpt-5 | Shared context + the question | 2-3 options (pros, cons, fit, change request), a recommendation | No. \"Use this\" goes back as a change. |\n| Flow (add-on) | mini | Shared context + the explanation; on retry, the errors and the expected JSON shape | A name and steps (from, to, note, label) | Indirectly: code maps steps to links and saves them with setFlow. |\n| Deep Dive (add-on) | gpt-5 | Its tab's latest model and active constraints, the reply it branched from, the whole dive history | Q&A cards, \"Deeper\" text | No. Apply drafts a change request (mini) for the main chat. |\n\n**Shared context** (`Context.Build` in Agents.cs): the full model JSON, active constraints, the last ~8 chat messages, and the selected component, if any.\n\n## Design principles\n\n- **Code is the referee.** Agents propose, and plain C# applies and validates. A bad answer becomes a list of errors fed back to the agent, never a broken diagram.\n- **Patches, not redraws.** The Architect edits by patch operations with stable ids, so diffs, undo, flows and locked components survive every change.\n- **One client per role.** `Llm.For(\"Architect\")` reads `Foundry:Deployments:Architect`, so changing a role's model is config, not code. Judgement (Architect, Advisor, Deep Dive) uses gpt-5; cheap, frequent work (Router, Explainer, Flow) uses mini.\n- **Metering rides along.** `MeteredChatClient` wraps every client, and an AsyncLocal (`Meter.Calls`) points at the reply being built, so each reply knows its own cost.\n- **Every change is a revision.** Revisions form a tree (fork tabs branch it), so anything can be viewed or undone.\n- **Small-model lesson:** mini sometimes sends back the JSON schema instead of filling it. Fixes: the Router answers in plain text, the Explainer retries once, the Flow agent detects the echo, salvages what it can and retries with the expected shape.\n- **Lifetimes:** Project Store and LLM Client are singletons; the agents and Orchestrator are scoped (one per Blazor circuit)."
    }
   ]
  },
  {
   "title": "Why patches, not redraws?",
   "origin": "Question: Why does the Architect return patch operations instead of the whole model?",
   "messages": [
    {
     "role": "note",
     "text": "Starting question: what do stable ids and patches buy us (diffs, undo, flows, locked components), what goes wrong when a model redraws the whole JSON, and when would a full redraw be the better choice?"
    }
   ]
  },
  {
   "title": "The retry loop",
   "origin": "Question: How does the Orchestrator retry when the Architect's patches are invalid?",
   "messages": [
    {
     "role": "note",
     "text": "Starting question: which errors go back to the Architect, why at most 2 retries, what the user sees when all 3 attempts fail, and whether the Validator should send warnings back too."
    }
   ]
  },
  {
   "title": "Context budget and cost",
   "origin": "Question: What does each agent's input cost per turn, and what should be trimmed first?",
   "messages": [
    {
     "role": "note",
     "text": "Starting question: the full model JSON and ~8 messages go to most agents. At what diagram size does that matter, and what to trim first (history, model JSON, or the Router's input)?"
    }
   ]
  }
 ]
}
-->
