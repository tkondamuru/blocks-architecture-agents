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

- **Agents and context**: how agents are registered and wired (and why DeepDiveAgent sits outside the Orchestrator), how each picks its model, what the `Llm` client factory does, how to add one, what `Project p` holds, how `Context.Build` builds each agent's context, what each agent returns, and which parts of a reply go into the history.
- **LLM**: questions about the model side: client-side context vs server-side conversations, how prompt caching works on stateless calls, and how long a cached prefix lasts.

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
      "name": "Agents.cs (Instructions)",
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
      "name": "Agents.cs (Instructions)",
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
      "name": "Agents.cs (Instructions)",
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
   "title": "Agents and context",
   "origin": "Question: How are the agents registered and wired together, how does each get its Foundry client, what does Project p hold, and how is each agent's context built from it?",
   "messages": [
    {
     "role": "assistant",
     "question": "How are the agents registered?",
     "text": "Plain ASP.NET Core dependency injection: one line per service in `Program.cs`, and primary constructors ask for what they need.\n\n```\nProgram.cs                          Orchestrator.cs                    Home.razor\n─────────────                       ─────────────────                  ──────────\nAddSingleton\u003CProjectStore\u003E  ─┐\nAddSingleton\u003CLlm\u003E           ─┤      class Orchestrator(               @inject Orchestrator\nAddScoped\u003CRouterAgent\u003E      ─┼────►   ProjectStore store,     ◄──────  @inject DeepDiveService\nAddScoped\u003CArchitectAgent\u003E   ─┤        RouterAgent router,                     │\nAddScoped\u003CExplainerAgent\u003E   ─┤        ArchitectAgent architect,               ▼\nAddScoped\u003CAdvisorAgent\u003E     ─┤        ExplainerAgent explainer,     DeepDiveService(store,\nAddScoped\u003CFlowAgent\u003E        ─┤        AdvisorAgent advisor,           DeepDiveAgent agent)\nAddScoped\u003COrchestrator\u003E     ─┤        FlowAgent flowAgent, …)\nAddScoped\u003CDeepDiveAgent\u003E    ─┤\nAddScoped\u003CDeepDiveService\u003E  ─┘      each agent: class XAgent(Llm llm)\n```"
    },
    {
     "role": "assistant",
     "question": "How does the model for each agent get picked?",
     "text": "- **Registration:** one line per agent in `Program.cs`. No reflection, no discovery by name.\n- **Injection:** C# 12 primary constructors.\n  - Each agent asks only for `Llm` (some also take a logger): `class RouterAgent(Llm llm, ILogger\u003CRouterAgent\u003E log)`.\n  - The `Orchestrator` lists the agents it uses in its constructor, and the container passes them in.\n- **Entry points:** the UI never calls an agent directly. `Home.razor` injects only the `Orchestrator` (chat, Refine, flows) and the `DeepDiveService` (deep dives); each owns its agents.\n- **Model per agent:** an agent calls `llm.For(\"Architect\")` (its own role) when it runs. `Llm` reads `Foundry:Deployments:Architect` from `appsettings.json` and wraps the client in `MeteredChatClient`, which records cost and enforces the local-only block.\n- **Lifetimes:** `ProjectStore` and `Llm` are singletons; the agents, `Orchestrator` and `DeepDiveService` are scoped (one set per browser tab / Blazor circuit)."
    },
    {
     "role": "assistant",
     "question": "What does the Llm class do?",
     "text": "`Llm` (`Agents.cs`) is a small **client factory**: an agent asks for a role and gets a ready chat client, created on first use and cached.\n\n```\nArchitectAgent ──► llm.For(\"Architect\")\n                        │  first call for this role? → Create(\"Architect\")\n                        ▼\n   appsettings.json  Foundry:Endpoint, Foundry:Deployments:Architect = \"gpt-5\"\n   env var           Foundry__ApiKey  (→ config key Foundry:ApiKey)\n                        │\n      ApiKey set? ──yes──► ChatClient(deployment, ApiKeyCredential)\n                  └─no───► ChatClient(deployment, DefaultAzureCredential → Entra token)\n                        │\n                        ▼  .AsIChatClient()          (OpenAI SDK → Microsoft.Extensions.AI)\n               MeteredChatClient(role, deployment, Prices:gpt-5, localOnly check)\n                        │  cached in clients[\"Architect\"]\n                        ▼\n          GetResponseAsync\u003CArchitectResponse\u003E(messages) ──► Foundry\n```\n\n**What it does**\n- **Lazy, cached:** one client per role, kept in a locked dictionary (`Llm` is a singleton). The app runs before Foundry is configured; the error shows only when an agent runs.\n- **Role → model by config:** `Foundry:Deployments:{role}`. Roles can share a deployment and still be costed separately.\n- **Auth:** an API key if `Foundry:ApiKey` is set (the `Foundry__ApiKey` env var), otherwise `DefaultAzureCredential` (Entra; managed identity on App Service).\n- **One interface:** `.AsIChatClient()`, so agents call `GetResponseAsync\u003CT\u003E` and get typed JSON back.\n- **Wrapped:** `MeteredChatClient` blocks local-only projects and records tokens, time and cost of every call into `Meter.Calls`."
    },
    {
     "role": "assistant",
     "question": "How do I add a new agent?",
     "text": "Three steps:\n\n1. **Write the class** in `Agents.cs`: `class XAgent(Llm llm)` with a `const string Instructions` system prompt, calling `llm.For(\"X\")`.\n2. **Register it** in `Program.cs`: `builder.Services.AddScoped\u003CXAgent\u003E();`\n3. **Wire it in and pick its model:** add it to the `Orchestrator`'s (or a service's) constructor, and add a `Foundry:Deployments:X` entry.\n\nFoundry settings in `appsettings.json` (the API key is **not** here: it goes in the user environment variable `Foundry__ApiKey`):\n\n```json\n{\n  \"Foundry\": {\n    \"Endpoint\": \"https://\u003Cyour-resource\u003E.openai.azure.com/openai/v1/\",\n    \"Deployments\": {\n      \"Architect\": \"gpt-5\",\n      \"Advisor\": \"gpt-5\",\n      \"Explainer\": \"gpt-5.4-mini\",\n      \"Router\": \"gpt-5.4-mini\",\n      \"Flow\": \"gpt-5.4-mini\",\n      \"DeepDive\": \"gpt-5\",\n      \"X\": \"gpt-5.4-mini\"\n    },\n    \"Prices\": {\n      \"gpt-5\": { \"Input\": 1.25, \"CachedInput\": 0.125, \"Output\": 10.0 },\n      \"gpt-5.4-mini\": { \"Input\": 0.75, \"CachedInput\": 0.075, \"Output\": 4.5 }\n    }\n  }\n}\n```\n\n- **Deployments:** role name → the deployment name in your Foundry resource. Several roles can share one deployment.\n- **Prices:** USD per 1M tokens, per deployment; used only for the cost estimate shown after each reply. A deployment with no price still works, it just shows no cost."
    },
    {
     "role": "assistant",
     "question": "Why is DeepDiveAgent injected into DeepDiveService and not into the Orchestrator? If the source is a dive tab, couldn't the Orchestrator route to it?",
     "text": "Yes, it would work: `SendAsync` could check \"this came from a dive tab\", skip the Router, and call `DeepDiveAgent`. It's kept out because of one rule the code follows:\n\n\u003E **The Orchestrator is the only thing that changes the diagram.** Anything that makes a revision goes through it, and anything that doesn't stays out of it.\n\n```\n                         makes a revision?\n                    ┌──────── yes ────────┐            ┌──── no ────┐\n                    │                     │            │            │\n             Orchestrator.SendAsync                    DeepDiveService\n   Router ─► Architect (patch ─► Validator ─► retry)   DeepDiveAgent: Q&A,\n             Advisor / Explainer (chat reply)          go deeper, notes\n             FlowAgent  ← in here: flows live in the        │\n                         model, so saving one is a revision │ ↪ Apply\n                    ▲                                       │\n                    └──────── change request ───────────────┘\n```\n\n**When I'd change it:** if you wanted one front door, for example an API, an MCP tool, or a single chat box that can also open dives. In that case I'd add a thin dispatcher above both:\n\n```\nDispatcher.HandleAsync(input, source)\n  ├─ source = chat  ─► Orchestrator.SendAsync\n  └─ source = dive  ─► DeepDiveService.AskAsync\n```\n\nThat gives you one entry point without giving the Orchestrator a second job. The rule about who changes the diagram stays intact."
    },
    {
     "role": "assistant",
     "question": "What does Project p hold, and how do the Orchestrator and DeepDiveService get it?",
     "text": "`Project` itself isn't injected. Both classes get the singleton **`ProjectStore`** and read `store.Project`, the one open project, into a local `p` at the start of each call. They pass that `p` to the agents as a plain argument:\n\n```csharp\npublic class Orchestrator(ProjectStore store, RouterAgent router, …)   // ← injected\n    var p = store.Project;                                              // ← read per call\n    await architect.ProposeAsync(p, …);                                 // ← handed to the agent\n```\n\nA `Project` is exactly one file, `App_Data/projects/{id}.json`, loaded into memory (`Model/Architecture.cs`):\n\n```\nProject  (one JSON file)\n├─ Id, CreatedAt, Name, Description, LocalOnly\n├─ Revisions[]                      ← the diagram history (a tree)\n│   └─ Revision: Id, ParentId, Trigger, Variant\n│        ├─ Model: ArchitectureModel   ← the diagram itself\n│        │    ├─ Components[]  (id, name, type, tech, boundary…)\n│        │    ├─ Connections[] (from, to, label, protocol…)\n│        │    ├─ Boundaries[]\n│        │    └─ Flows[]       (steps: conn + reverse, or \"inside node\")\n│        ├─ Patches[]   (what the Architect sent)\n│        ├─ Diff        (added / changed / removed)\n│        └─ Tradeoffs[]\n├─ CurrentRevisionId                ← which revision is on screen\n├─ Messages[]: ChatEntry            ← the main chat: your text, replies, bullets,\n│                                     errors, Advisor options, RevisionId, FlowId, Calls\n├─ Constraints[]                    ← existing / must-use / must-not / nfr\n├─ Variants[]                       ← fork tabs: each has its own Messages,\n│   ActiveVariantId                   Constraints and CurrentRevisionId\n├─ DeepDives[]                      ← dive tabs: Origin, StartRevisionId, Summary\n│   └─ Messages[]: DeepDiveEntry      user / assistant (Question, Text, Deeper, Next)\n│                                     / note / applied, each with its Calls\n├─ OtherCalls[]                     ← cost of calls outside chat (✨ description)\n└─ TabOrder[]                       ← how you dragged the canvas tabs\n```\n\n**Computed properties (not saved, marked `[JsonIgnore]`)**\n- `Current`: the revision on screen. `Model`: `Current.Model`, the diagram every agent sees.\n- `Title`: your name for the project, else the diagram name, else the first message.\n- `Calls` and `Cost`: every `ApiCall` across the chat, the dives and the inactive tabs, summed.\n- `TabRevisions`: the history of the open fork tab, including the revisions before it forked.\n- `LockedIds()`: the component ids locked by active \"existing\" constraints, which the Validator protects.\n\n**Who uses what**\n\n| Reader | Takes from `p` |\n|---|---|\n| Most agents (`Context.Build`) | `Model` as JSON, active `Constraints`, the last ~8 `Messages`, the selected component |\n| Router | only the last few `Messages` and the new one |\n| DeepDiveAgent | `Model`, plus that dive's `Origin`, `Messages` and notes |\n| Validator | `Model`, `Constraints`, `LockedIds()` |\n| ⤓ Markdown / ⤒ Import | the whole thing, minus the chat and the revision history (the import block carries one revision) |\n\n**Forks swap fields in place.** Switching fork tabs swaps `Messages`, `Constraints` and `CurrentRevisionId` with the stored `Variant`, so the agents never need to know which tab they're in: `p` always looks like a single, ordinary project."
    },
    {
     "role": "assistant",
     "question": "What does Context.Build do, and how does it build the context?",
     "text": "`Context.Build(p, about)` in `Agents.cs` builds the context as **one plain-text string**. It has no memory and no conversation object: on every call it rebuilds that string from `Project p`, and the agent sends it as a single user message. The model \"remembers\" only because it's shown the current state again each time.\n\n```\nProject p ──► Context.Build(p, about) ──► string\n                                            │\nmessages = [ System: Instructions,          ← fixed, per agent\n             User:   string + \"REQUEST:\\n\" + what you typed,\n             User:   \"Your previous patches were rejected…\"   ← only on Architect retries ]\n                                            │\n                                            ▼\n                              llm.For(\"Architect\").GetResponseAsync\u003CT\u003E\n```\n\n**What it puts in the string, in order**\n\n| Section | Source | Detail |\n|---|---|---|\n| `CURRENT MODEL (JSON):` | `p.Model` → `Json.Write` | the whole diagram: components, connections, boundaries, flows |\n| `CONSTRAINTS (user-confirmed…)` | `p.Constraints` where `Status == \"active\"` | one line each: `- k1 [existing] Azure AI Foundry… (locked component: foundry)`; pending suggestions are left out |\n| `RECENT CONVERSATION:` | `p.Messages.TakeLast(9).SkipLast(1)` | the 8 messages before the newest one |\n| selected component | the `about` argument | `The user selected component 'orch'…`, only if you clicked one |\n\nWhat the model actually receives:\n\n```\nCURRENT MODEL (JSON):\n{\"name\":\"Agent orchestration framework\",\"components\":[{\"id\":\"router\",…}],…}\n\nCONSTRAINTS (user-confirmed, must be respected):\n- k1 [existing] Azure AI Foundry with gpt-5 … (locked component: foundry)\n- k3 [must-not] No Node.js (match tech: Node)\n\nRECENT CONVERSATION:\nuser: add a cost estimator\nassistant: Added Cost Estimator; Orchestrator calls it after each reply\n…\nThe user selected component 'orch' on the diagram; the request is about it.\n\nREQUEST:\nmake the router cheaper\n```\n\n**Easy to miss**\n- **`SkipLast(1)`:** by the time `Build` runs, your new message is already in `p.Messages`. Skipping it stops it from appearing twice, because the caller appends it after `REQUEST:`.\n- **Assistant turns are only their bullets** (see the next question).\n- **It's a snapshot of the open tab.** Forks swap `Messages` and `Constraints` inside `p`, so a fork tab automatically gets its own history.\n\n**What each agent gets and returns** (\"Shared context\" is this string)\n\n| Agent | Model | Gets | Returns | Can change the diagram? |\n|---|---|---|---|---|\n| Router | mini | The last ~3 messages and the new one. No model JSON. | One word: question, advise, flow or change | No. Skipped while the diagram has no links (intent is change). |\n| Architect | gpt-5 | Shared context + the request + the last attempt's errors | Intent, patches, trade-offs, suggested constraints | **Yes, by patches only.** Code strips any flow patches. |\n| Explainer | mini | Shared context + the question, or the change's diff and trade-offs | Up to 5 bullets, focus ids, a flow id, optional detail | No |\n| Advisor | gpt-5 | Shared context + the question | 2-3 options (pros, cons, fit, change request), a recommendation | No. \"Use this\" goes back as a change. |\n| Flow (add-on) | mini | Shared context + the explanation; on retry, the errors and the expected JSON shape | A name and steps (from, to, note, label) | Indirectly: code maps steps to links and saves them with setFlow. |\n| Deep Dive (add-on) | gpt-5 | Its tab's latest model and active constraints, the reply it branched from, the whole dive history | Q&A cards, \"Deeper\" text | No. Apply drafts a change request (mini) for the main chat. |\n\n**Cost:** the full model JSON is sent on every call, so input tokens grow with the diagram."
    },
    {
     "role": "assistant",
     "question": "Which parts of an assistant reply go into the conversation history?",
     "text": "Only `Bullets`. For an assistant reply `Text` is usually empty: it holds just a header line when something fails (\"I couldn't produce a valid change after 3 tries:\"). The longer content lives in other fields of the same `ChatEntry`:\n\n```\nChatEntry (assistant)                       sent as history?\n├─ Bullets         ≤5 short lines           ✔  \"assistant: b1; b2; b3\"\n├─ Text            failure header only      ✘\n├─ Detail          long answer (Explainer,  ✘\n│                  only when you asked for detail)\n├─ Options +       Advisor's comparison     ✘\n│  Recommendation\n├─ Tradeoffs       Architect's trade-offs   ✘\n├─ Errors          validator / model errors ✘\n└─ Diagram         mini Mermaid snippet     ✘\n```\n\nThis keeps the history short, but an agent can't \"see\" a detail that was only in `Detail`, the options or the trade-offs.\n\n**The gap it causes:** an **Advisor** turn fills only `Options` and `Recommendation`, with no `Bullets` (`Orchestrator.cs`, the `advise` branch). Its history line is an empty `assistant: `. If you then type \"go with option 2\", the Architect sees your words but not what option 2 was.\n\nThe ↪ apply button on an option still works, because it sends that option's text itself. Only a free-typed follow-up loses the options.\n\n**Possible fix** (a few lines in `Context.Build`): for an assistant turn with no bullets, send its option names and recommendation instead, for example `assistant: options: A) …; B) …; C) …; recommended: B`."
    },
    {
     "role": "assistant",
     "question": "Is the first draw also applied as patches? Who assigns ids, and how do they stay the same across revisions so flows can use them?",
     "text": "Yes. There is no separate \"draw\" path: on an empty model the Architect returns a list of patches (components, boundaries, connections) and code applies them, exactly like a later change.\n\n```\nFirst draw: model is empty  →  Architect returns patches:\n  addComponent {id:\"order-api\", name:\"Order API\", …}\n  addComponent {id:\"orders-db\", …}\n  connect      {from:\"order-api\", to:\"orders-db\", label:\"save order\"}\n        │\n        ▼  PatchApplier (code), on a copy of the model\n  component id: Kebab(id ?? name)       \"Order API\" → \"order-api\"\n                duplicate? → error ──► fed back to the Architect (retry)\n  references:   exact id, else Kebab(ref) → \"Order API\" finds \"order-api\"\n  connection id: model's id if new, else next free → \"c1\", \"c2\", …\n        │\n        ▼  Validator → revision r1\nLater turns: updateComponent {id:\"order-api\", …}  ← same id, never renamed\nFlows:       steps reference connections (\"c1\") or components (\"orders-db\")\n```\n\n| | Who picks it | Code's part | Stays stable because |\n|---|---|---|---|\n| **Component id** | the model (prompt: short kebab-case, reuse existing ids, never rename) | `Kebab()` normalizes it (falls back to the name); duplicates are rejected | there is no rename op; updates change name, tech and type, not the id |\n| **Connection id** | the model may send one | kept only if new; otherwise the next free `cN` | never renumbered: removing `c3` leaves a gap |\n| **Boundary / flow id** | the model | `Kebab()`, duplicates rejected | same as components |\n\n**Why ids survive across revisions:** every call sends the current model JSON with its ids (Context.Build), and the model only sends changes that refer to them. Nothing is redrawn, so `order-api` and `c1` mean the same thing in r1 and r20. Diffs, locked components and flows all depend on that.\n\n**References are forgiving:** a patch that names a component by its display name or with different casing (`\"Order API\"`) is matched to its kebab id (`order-api`), so it doesn't fail and cost a retry."
    },
    {
     "role": "assistant",
     "question": "Where does a code-orchestrated agent flow fit, and where is an agent with tool calls the better choice?",
     "text": "```\nCode-orchestrated (like Blocks)              Agent with tools (model-orchestrated)\nUser ─► Router ─► Specialist agent           User ─► Agent ──► picks a tool ──► result\n          (code picks)   │ structured JSON              ▲                     │\n                         ▼                              └──── loops until done┘\n        code applies + validates ─► state\n          └─ errors → retry (≤2)\n```\n\n**Code-orchestrated fits** when you own the state, its rules can be checked in code, and every change must be predictable and auditable. The model proposes; code decides.\n\n| Case | Specialist agents | Code applies and checks |\n|---|---|---|\n| **Database schema designer** (ERD) | design / normalize / explain | table and column patches; keys exist, no orphan foreign keys, naming rules |\n| **API contract designer** (OpenAPI) | design / review / explain | endpoint patches; unique routes, schemas resolve, versioning policy |\n| **CI/CD pipeline designer** | design / speed-up / security | stage patches; no cycles, required gates (tests, approval) present |\n| **Access-control (RBAC) matrix** | grant / audit / explain | role and permission patches; separation of duties, no admin outside policy |\n| **Course or curriculum planner** | plan / sequence / assess | module patches; prerequisites come first, hours within budget |\n| **Game level or quest designer** | layout / balance / story | room and quest patches; every quest reachable, rewards within limits |\n| **Network / firewall rule designer** | design / harden / explain | rule patches; no any-to-any, no overlap or shadowed rules |\n\n**Agent with tools fits** when the model must find things out or act in other systems, and the steps can't be planned in advance.\n\n| Case | Tools the agent calls |\n|---|---|\n| **Travel planning** | search flights and hotels, check the policy, hold a booking (user confirms) |\n| **Employee onboarding** | create accounts, assign licenses, order equipment, schedule training |\n| **Security vulnerability triage** | look up CVEs, query the asset inventory, check patch status, open a ticket |\n| **Finance reconciliation** | query the ledger and bank feed, match transactions, flag exceptions |\n| **Sales account research** | CRM lookup, company news search, draft an outreach email (not sent) |\n| **Procurement / vendor comparison** | catalog search, price quotes, contract lookup, compare in a table |\n\n**Rule of thumb**\n- **Code-orchestrated:** the state is yours and its rules can be checked in code.\n- **Agent with tools:** answering needs exploration, or actions in other systems.\n- **Hybrid:** keep code in charge of the state, and let a specialist call **read-only** tools for real-world facts (prices, standards, docs) before it returns its structured answer."
    }
   ]
  },
  {
   "title": "LLM",
   "origin": "Question: How should conversation state be handled with Azure AI Foundry: client-side context or server-side conversations?",
   "messages": [
    {
     "role": "assistant",
     "question": "Send the context on every request, or let Foundry keep the conversation server-side?",
     "text": "Server-side state saves you from resending the history, but you are **still billed for those tokens**, and it keeps a transcript rather than the current state.\n\n```\nOption A: client-side                        Option B: server-side (Foundry)\n──────────────────────────────               ──────────────────────────────────\neach call:                                   1st call: store = true → resp_1\n  System: instructions                       next call: previous_response_id = resp_1\n  User:   your context + request               (or a conversation id / Agent Service thread)\n          ↑ rebuilt from your own store        + only the new message\n  ──► Foundry (stateless)                    ──► Foundry replays the stored chain itself\n```\n\n| | A: send context each time | B: server keeps the conversation |\n|---|---|---|\n| **What the model sees** | The **current** state, plus the trimmed history you chose | The **whole transcript**, including every outdated state from earlier turns |\n| **Cost** | You pay for what you send | Still billed: earlier turns in the chain count as input tokens on every call |\n| **Payload** | Bigger request | Small request |\n| **Trimming** | Full control (what, how much, in what form) | The server decides (`truncation`), or you start new chains |\n| **Data location** | Only in your own store | Also stored in Azure for its retention period (check against your data rules) |\n| **Portability** | Any `IChatClient` provider | Tied to the Responses, Conversations or Agent Service APIs (Azure's Conversations endpoint has open 404 reports) |\n| **Where B wins** | — | Long, linear chats; server-side tools (file search, code interpreter); reasoning carried between turns |\n\n**The cheaper lever is prompt caching, and it already works with A.** Foundry automatically caches a repeated **prefix** of the prompt (from about 1,024 tokens) and bills it at a much lower cached rate, about 10% of the normal input price. The response's usage reports it as cached input tokens. To get more hits, put stable content first (instructions, then rules, then slowly changing state) and what changes every turn last (history, then the request).\n\nSources: [OpenAI: conversation state](https://developers.openai.com/docs/guides/conversation-state?api-mode=responses) · [Azure Foundry: Responses API](https://learn.microsoft.com/en-us/azure/foundry/openai/how-to/responses) · [Q&A: token counting with previous_response_id](https://learn.microsoft.com/en-us/answers/questions/5791830/azure-openai-response-api-input-token-counting-wit) · [Q&A: conversation storage](https://learn.microsoft.com/en-ie/answers/questions/5587305/azure-openai-responses-api-conversation-storage) · [Q&A: Conversations API 404](https://learn.microsoft.com/en-us/answers/questions/5916654/azure-openai-conversations-api-endpoint-returns-40)"
    },
    {
     "role": "assistant",
     "question": "If every request is stateless, how can Foundry cache anything? It doesn't know the prompt was sent before.",
     "text": "It doesn't need to know. Prompt caching is matched on **content**, not on a session: the server keeps a short-lived cache of work it has already done, keyed by the exact beginning of the prompt.\n\n```\nRequest 1  [ instructions | rules | current state | history | request A ]\n              └──────── same tokens ───────┘\n                            │ server computes the model's internal state\n                            │ for these tokens and keeps it (in GPU memory)\n                            ▼\n                     cache: hash(prefix) → computed state     (lives minutes)\n\nRequest 2  [ instructions | rules | current state | history' | request B ]\n              └──── prefix hash matches ───┘└── computed fresh ──┘\n              billed as cached input (~10%)   billed as normal input\n```\n\n**How it works**\n- **What's stored:** to read a prompt, the model computes internal values for every token (the \"KV cache\"). The cache keeps those values for the **start** of a prompt.\n- **How a match is found:** a new request's opening tokens are hashed and looked up. If the first ~1,024 tokens or more are identical to a recent prompt on the same deployment, that work is reused. Matches then extend in steps of 128 tokens.\n- **Why the request stays stateless:** you still send the whole prompt every time, and the answer is the same with or without a hit. The cache only makes the model faster and cheaper to run; it is not memory of your conversation.\n\n**Rules that decide whether you get hits**\n- **Exact prefix only.** One changed character early in the prompt (a timestamp, a reordered list, a new id) invalidates everything after it. Stable content goes first.\n- **Short-lived:** entries are evicted after a few minutes without use (see the next question).\n- **Scoped:** reused only within the same deployment; Azure doesn't share caches across subscriptions. It is in-memory, temporary, and not used for training.\n- **Visible:** the response's `usage` reports the cached input tokens."
    },
    {
     "role": "assistant",
     "question": "How long does a cached prefix last? Will a 20-minute gap still hit the cache?",
     "text": "A 20-minute gap will **usually miss**.\n\n- **Normal eviction:** a cached prefix is typically dropped after about **5–10 minutes** without use.\n- **Longer only when quiet:** when the service is lightly loaded, a prefix can survive up to about **1 hour**, but that isn't guaranteed.\n\n| Gap between calls with the same prefix | Cache hit? |\n|---|---|\n| under ~5 min | very likely |\n| 5–10 min | likely |\n| 10–60 min | possible, only when the service is quiet; don't count on it |\n| over 1 hour | no |\n\n**Each hit restarts the timer.** If calls with the same prefix keep coming every few minutes, the prefix stays cached for the whole session.\n\n**In practice:** most savings come from calls made close together, such as several agents or retries within one user turn on the same deployment. Between user turns you only get a hit when the next message comes within a few minutes. Compare the cached input tokens of a quick follow-up with one sent after a long pause to see it."
    }
   ]
  }
 ]
}
-->
