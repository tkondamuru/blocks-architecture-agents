---
title: "Multi-turn, multi-agent orchestration"
description: "How Blocks runs agents: an Orchestrator routes each chat turn to Router, Architect, Advisor or Explainer on Azure AI Foundry, with code validating every change."
revision: r6
complexity: balanced
created: 2026-12-22
exported: 2026-12-23 17:29
cost-usd: 0.000
tags: [architecture, blocks]
---

# Multi-turn, multi-agent orchestration

> How Blocks runs agents: an Orchestrator routes each chat turn to Router, Architect, Advisor or Explainer on Azure AI Foundry, with code validating every change.

## Diagram

```mermaid
flowchart LR
  subgraph b_app["Blocks app"]
    subgraph b_agents["Agents.cs (Instructions)"]
      n_router["Router<br/><small>gpt-5.4-mini</small>"]
      n_architect["Architect<br/><small>gpt-5</small>"]
      n_advisor["Advisor<br/><small>gpt-5</small>"]
      n_explainer["Explainer<br/><small>gpt-5.4-mini</small>"]
      n_flow_agent["Flow Agent<br/><small>gpt-5.4-mini</small>"]
      n_deep_dive["Deep Dive<br/><small>gpt-5</small>"]
    end
    subgraph b_code["Deterministic code"]
      n_patcher["Patch Applier<br/><small>C# class</small>"]
      n_validator["Validator<br/><small>C# class</small>"]
      n_renderer["Mermaid Renderer<br/><small>C# + Mermaid</small>"]
    end
    n_ui["Blazor UI<br/><small>Blazor Server</small>"]
    n_orch["Orchestrator<br/><small>C# class</small>"]
    n_store[("Project Store<br/><small>JSON files</small>")]
    n_llm["LLM Client<br/><small>MS.Extensions.AI</small>"]
  end
  subgraph b_azure["Azure"]
    n_foundry[["🔒 Azure AI Foundry<br/><small>Foundry models</small>"]]
  end
  n_user(["User<br/><small>Browser</small>"])
  n_user -->|"Message SignalR"| n_ui
  n_ui -->|"SendAsync"| n_orch
  n_orch -->|"Classify"| n_router
  n_orch -->|"Propose"| n_architect
  n_orch -->|"Compare"| n_advisor
  n_orch -->|"Annotate"| n_explainer
  n_orch -->|"Apply patches"| n_patcher
  n_orch -->|"Validate"| n_validator
  n_orch -->|"Add revision"| n_store
  n_orch -->|"Focus diagram"| n_renderer
  n_ui -->|"Read project"| n_store
  n_router -->|"Chat call"| n_llm
  n_architect -->|"Chat call"| n_llm
  n_advisor -->|"Chat call"| n_llm
  n_explainer -->|"Chat call"| n_llm
  n_llm -->|"Chat API HTTPS"| n_foundry
  n_ui -->|"Draw canvas"| n_renderer
  n_orch -->|"Draft flow"| n_flow_agent
  n_flow_agent -->|"Chat call"| n_llm
  n_ui -->|"Ask"| n_deep_dive
  n_deep_dive -->|"Chat call"| n_llm
  n_deep_dive -->|"Model + Q&A"| n_store

  classDef locked fill:#e6e6e6,stroke:#777,color:#444
  classDef added fill:#dcf5dc,stroke:#2e8b57
  classDef changed fill:#fff1cc,stroke:#d39e00
  classDef focus fill:#ddeaff,stroke:#1f6feb,stroke-width:3px
  classDef dim opacity:0.35
  classDef selected stroke:#c2185b,stroke-width:3px
  classDef src fill:#dcf5dc,stroke:#2e8b57,stroke-width:3px
  classDef dst fill:#ffe5d0,stroke:#e8590c,stroke-width:3px
  classDef solo fill:#ddeaff,stroke:#1f6feb,stroke-width:3px,stroke-dasharray:8 5,animation:blocks-flow 0.8s linear infinite
  class n_foundry locked
```

## Components

| Component | Type | Tech | Boundary |
|---|---|---|---|
| User | client | Browser |  |
| Blazor UI | frontend | Blazor Server | Blocks app |
| Orchestrator | service | C# class | Blocks app |
| Router | function | gpt-5.4-mini | Agents.cs (Instructions) |
| Architect | service | gpt-5 | Agents.cs (Instructions) |
| Advisor | service | gpt-5 | Agents.cs (Instructions) |
| Explainer | service | gpt-5.4-mini | Agents.cs (Instructions) |
| Patch Applier | service | C# class | Deterministic code |
| Validator | service | C# class | Deterministic code |
| Mermaid Renderer | service | C# + Mermaid | Deterministic code |
| Project Store | storage | JSON files | Blocks app |
| LLM Client | gateway | MS.Extensions.AI | Blocks app |
| 🔒 Azure AI Foundry | external | Foundry models | Azure |
| Flow Agent | service | gpt-5.4-mini | Agents.cs (Instructions) |
| Deep Dive | service | gpt-5 | Agents.cs (Instructions) |

## Connections

| From | To | Kind | Label | Protocol |
|---|---|---|---|---|
| User | Blazor UI | sync | Message | SignalR |
| Blazor UI | Orchestrator | sync | SendAsync |  |
| Orchestrator | Router | sync | Classify |  |
| Orchestrator | Architect | sync | Propose |  |
| Orchestrator | Advisor | sync | Compare |  |
| Orchestrator | Explainer | sync | Annotate |  |
| Orchestrator | Patch Applier | sync | Apply patches |  |
| Orchestrator | Validator | sync | Validate |  |
| Orchestrator | Project Store | sync | Add revision |  |
| Orchestrator | Mermaid Renderer | sync | Focus diagram |  |
| Blazor UI | Project Store | sync | Read project |  |
| Router | LLM Client | sync | Chat call |  |
| Architect | LLM Client | sync | Chat call |  |
| Advisor | LLM Client | sync | Chat call |  |
| Explainer | LLM Client | sync | Chat call |  |
| LLM Client | Azure AI Foundry | sync | Chat API | HTTPS |
| Blazor UI | Mermaid Renderer | sync | Draw canvas |  |
| Orchestrator | Flow Agent | sync | Draft flow |  |
| Flow Agent | LLM Client | sync | Chat call |  |
| Blazor UI | Deep Dive | sync | Ask |  |
| Deep Dive | LLM Client | sync | Chat call |  |
| Deep Dive | Project Store | sync | Model + Q&A |  |

## Constraints

- **existing**: Azure AI Foundry with gpt-5 and gpt-5.4-mini deployments (🔒 Azure AI Foundry)
- **must-use**: Blazor Server (C#) (matches “Blazor”)
- **must-not**: No Node.js (matches “Node”)
- **nfr**: Every model call is metered for tokens and cost
- **nfr**: The diagram changes only through validated patches

## Flows

### Change request

```mermaid
flowchart LR
  subgraph b_app["Blocks app"]
    subgraph b_agents["Agents.cs (Instructions)"]
      n_router["Router<br/><small>gpt-5.4-mini</small>"]
      n_architect["Architect<br/><small>gpt-5</small>"]
      n_explainer["Explainer<br/><small>gpt-5.4-mini</small>"]
    end
    subgraph b_code["Deterministic code"]
      n_patcher["Patch Applier<br/><small>C# class</small>"]
      n_validator["Validator<br/><small>C# class</small>"]
      n_renderer["Mermaid Renderer<br/><small>C# + Mermaid</small>"]
    end
    n_ui["Blazor UI<br/><small>Blazor Server</small>"]
    n_orch["Orchestrator<br/><small>C# class</small>"]
    n_store[("Project Store<br/><small>JSON files</small>")]
    n_llm["LLM Client<br/><small>MS.Extensions.AI</small>"]
  end
  subgraph b_azure["Azure"]
    n_foundry[["🔒 Azure AI Foundry<br/><small>Foundry models</small>"]]
  end
  n_user(["User<br/><small>Browser</small>"])
  n_user -->|"1. Message SignalR"| n_ui
  n_ui -->|"2. SendAsync"| n_orch
  n_orch -->|"3. Classify"| n_router
  n_orch -->|"4. Propose"| n_architect
  n_orch -->|"11. Annotate"| n_explainer
  n_orch -->|"8. Apply patches"| n_patcher
  n_orch -->|"9. Validate"| n_validator
  n_orch -->|"10. Add revision"| n_store
  n_orch -->|"12. Focus diagram"| n_renderer
  n_architect -->|"5. Chat call"| n_llm
  n_llm -->|"6. Chat API HTTPS"| n_foundry

  classDef locked fill:#e6e6e6,stroke:#777,color:#444
  classDef added fill:#dcf5dc,stroke:#2e8b57
  classDef changed fill:#fff1cc,stroke:#d39e00
  classDef focus fill:#ddeaff,stroke:#1f6feb,stroke-width:3px
  classDef dim opacity:0.35
  classDef selected stroke:#c2185b,stroke-width:3px
  classDef src fill:#dcf5dc,stroke:#2e8b57,stroke-width:3px
  classDef dst fill:#ffe5d0,stroke:#e8590c,stroke-width:3px
  classDef solo fill:#ddeaff,stroke:#1f6feb,stroke-width:3px,stroke-dasharray:8 5,animation:blocks-flow 0.8s linear infinite
  class n_foundry locked
```

1. **User → Blazor UI**: Types a change, e.g. 'add a Redis cache'
2. **Blazor UI → Orchestrator**: Text + selected component, if any
3. **Orchestrator → Router**: Last ~3 messages + the new one; replies 'change'
4. **Orchestrator → Architect**: Shared context + request: asks for patches
5. **Architect → LLM Client**: Structured-output call to gpt-5
6. **LLM Client → Azure AI Foundry**: HTTPS to Foundry; tokens and cost recorded on the reply
7. **Architect → Orchestrator**: Patches, trade-offs, suggested constraints
8. **Orchestrator → Patch Applier**: Applies the patches to a copy of the model
9. **Orchestrator → Validator**: Integrity + constraints; errors go back to the Architect, max 2 retries
10. **Orchestrator → Project Store**: Valid: saved as a new revision
11. **Orchestrator → Explainer**: Diff + trade-offs; returns bullets and focus ids
12. **Orchestrator → Mermaid Renderer**: Draws only the focused components for the reply
13. **Orchestrator → Blazor UI**: Reply shown; the canvas redraws the new revision

### Question

```mermaid
flowchart LR
  subgraph b_app["Blocks app"]
    subgraph b_agents["Agents.cs (Instructions)"]
      n_router["Router<br/><small>gpt-5.4-mini</small>"]
      n_explainer["Explainer<br/><small>gpt-5.4-mini</small>"]
    end
    subgraph b_code["Deterministic code"]
      n_renderer["Mermaid Renderer<br/><small>C# + Mermaid</small>"]
    end
    n_ui["Blazor UI<br/><small>Blazor Server</small>"]
    n_orch["Orchestrator<br/><small>C# class</small>"]
    n_llm["LLM Client<br/><small>MS.Extensions.AI</small>"]
  end
  n_user(["User<br/><small>Browser</small>"])
  n_user -->|"1. Message SignalR"| n_ui
  n_ui -->|"2. SendAsync"| n_orch
  n_orch -->|"3. Classify"| n_router
  n_orch -->|"4. Annotate"| n_explainer
  n_orch -->|"6. Focus diagram"| n_renderer
  n_explainer -->|"5. Chat call"| n_llm

  classDef locked fill:#e6e6e6,stroke:#777,color:#444
  classDef added fill:#dcf5dc,stroke:#2e8b57
  classDef changed fill:#fff1cc,stroke:#d39e00
  classDef focus fill:#ddeaff,stroke:#1f6feb,stroke-width:3px
  classDef dim opacity:0.35
  classDef selected stroke:#c2185b,stroke-width:3px
  classDef src fill:#dcf5dc,stroke:#2e8b57,stroke-width:3px
  classDef dst fill:#ffe5d0,stroke:#e8590c,stroke-width:3px
  classDef solo fill:#ddeaff,stroke:#1f6feb,stroke-width:3px,stroke-dasharray:8 5,animation:blocks-flow 0.8s linear infinite
```

1. **User → Blazor UI**: Asks, e.g. 'how is a change validated?'
2. **Blazor UI → Orchestrator**: Text + selected component, if any
3. **Orchestrator → Router**: Replies 'question': the Architect is skipped
4. **Orchestrator → Explainer**: Shared context + question
5. **Explainer → LLM Client**: gpt-5.4-mini call: up to 5 bullets + focus ids
6. **Orchestrator → Mermaid Renderer**: Focus ids become a small diagram
7. **Orchestrator → Blazor UI**: Bullets + diagram; no revision saved

### Advise, then apply

```mermaid
flowchart LR
  subgraph b_app["Blocks app"]
    subgraph b_agents["Agents.cs (Instructions)"]
      n_router["Router<br/><small>gpt-5.4-mini</small>"]
      n_architect["Architect<br/><small>gpt-5</small>"]
      n_advisor["Advisor<br/><small>gpt-5</small>"]
    end
    n_ui["Blazor UI<br/><small>Blazor Server</small>"]
    n_orch["Orchestrator<br/><small>C# class</small>"]
    n_llm["LLM Client<br/><small>MS.Extensions.AI</small>"]
  end
  n_user(["User<br/><small>Browser</small>"])
  n_user -->|"1. Message SignalR"| n_ui
  n_ui -->|"2. SendAsync"| n_orch
  n_orch -->|"3. Classify"| n_router
  n_orch -->|"8. Propose"| n_architect
  n_orch -->|"4. Compare"| n_advisor
  n_advisor -->|"5. Chat call"| n_llm

  classDef locked fill:#e6e6e6,stroke:#777,color:#444
  classDef added fill:#dcf5dc,stroke:#2e8b57
  classDef changed fill:#fff1cc,stroke:#d39e00
  classDef focus fill:#ddeaff,stroke:#1f6feb,stroke-width:3px
  classDef dim opacity:0.35
  classDef selected stroke:#c2185b,stroke-width:3px
  classDef src fill:#dcf5dc,stroke:#2e8b57,stroke-width:3px
  classDef dst fill:#ffe5d0,stroke:#e8590c,stroke-width:3px
  classDef solo fill:#ddeaff,stroke:#1f6feb,stroke-width:3px,stroke-dasharray:8 5,animation:blocks-flow 0.8s linear infinite
```

1. **User → Blazor UI**: Asks which option is better
2. **Blazor UI → Orchestrator**: Text + selected component, if any
3. **Orchestrator → Router**: Replies 'advise'
4. **Orchestrator → Advisor**: Shared context + question
5. **Advisor → LLM Client**: gpt-5: 2-3 options, pros, cons, one change request each
6. **Orchestrator → Blazor UI**: Options shown, each with 'Use this'
7. **Blazor UI → Orchestrator**: 'Use this' sends that request as a change; skips the Router
8. **Orchestrator → Architect**: From here it's the change-request path

### Build a flow

```mermaid
flowchart LR
  subgraph b_app["Blocks app"]
    subgraph b_agents["Agents.cs (Instructions)"]
      n_flow_agent["Flow Agent<br/><small>gpt-5.4-mini</small>"]
    end
    subgraph b_code["Deterministic code"]
      n_patcher["Patch Applier<br/><small>C# class</small>"]
      n_validator["Validator<br/><small>C# class</small>"]
    end
    n_ui["Blazor UI<br/><small>Blazor Server</small>"]
    n_orch["Orchestrator<br/><small>C# class</small>"]
    n_store[("Project Store<br/><small>JSON files</small>")]
    n_llm["LLM Client<br/><small>MS.Extensions.AI</small>"]
  end
  n_ui -->|"1. SendAsync"| n_orch
  n_orch -->|"6. Apply patches"| n_patcher
  n_orch -->|"7. Validate"| n_validator
  n_orch -->|"8. Add revision"| n_store
  n_orch -->|"2. Draft flow"| n_flow_agent
  n_flow_agent -->|"3. Chat call"| n_llm

  classDef locked fill:#e6e6e6,stroke:#777,color:#444
  classDef added fill:#dcf5dc,stroke:#2e8b57
  classDef changed fill:#fff1cc,stroke:#d39e00
  classDef focus fill:#ddeaff,stroke:#1f6feb,stroke-width:3px
  classDef dim opacity:0.35
  classDef selected stroke:#c2185b,stroke-width:3px
  classDef src fill:#dcf5dc,stroke:#2e8b57,stroke-width:3px
  classDef dst fill:#ffe5d0,stroke:#e8590c,stroke-width:3px
  classDef solo fill:#ddeaff,stroke:#1f6feb,stroke-width:3px,stroke-dasharray:8 5,animation:blocks-flow 0.8s linear infinite
```

1. **Blazor UI → Orchestrator**: 'build flow' on an answer, or the Router said 'flow'
2. **Orchestrator → Flow Agent**: Shared context + the explanation to map
3. **Flow Agent → LLM Client**: gpt-5.4-mini: JSON steps with from/to component ids
4. **Flow Agent → Orchestrator**: Flow name + steps; salvaged if the JSON is odd
5. **inside Orchestrator**: Maps each step to a link or its reverse; adds a link only if none
6. **Orchestrator → Patch Applier**: setFlow patch on a copy of the model
7. **Orchestrator → Validator**: Errors go back to the Flow Agent with the expected JSON shape
8. **Orchestrator → Project Store**: Saved as a revision, so it can be undone

### Deep dive and Apply

```mermaid
flowchart LR
  subgraph b_app["Blocks app"]
    subgraph b_agents["Agents.cs (Instructions)"]
      n_deep_dive["Deep Dive<br/><small>gpt-5</small>"]
    end
    n_ui["Blazor UI<br/><small>Blazor Server</small>"]
    n_orch["Orchestrator<br/><small>C# class</small>"]
    n_store[("Project Store<br/><small>JSON files</small>")]
    n_llm["LLM Client<br/><small>MS.Extensions.AI</small>"]
  end
  n_ui -->|"7. SendAsync"| n_orch
  n_ui -->|"1. Ask"| n_deep_dive
  n_deep_dive -->|"3. Chat call"| n_llm
  n_deep_dive -->|"2. Model + Q&A"| n_store

  classDef locked fill:#e6e6e6,stroke:#777,color:#444
  classDef added fill:#dcf5dc,stroke:#2e8b57
  classDef changed fill:#fff1cc,stroke:#d39e00
  classDef focus fill:#ddeaff,stroke:#1f6feb,stroke-width:3px
  classDef dim opacity:0.35
  classDef selected stroke:#c2185b,stroke-width:3px
  classDef src fill:#dcf5dc,stroke:#2e8b57,stroke-width:3px
  classDef dst fill:#ffe5d0,stroke:#e8590c,stroke-width:3px
  classDef solo fill:#ddeaff,stroke:#1f6feb,stroke-width:3px,stroke-dasharray:8 5,animation:blocks-flow 0.8s linear infinite
```

1. **Blazor UI → Deep Dive**: Opened from a reply: its question + answer is the origin
2. **Project Store → Deep Dive**: Reads its tab's latest model and constraints
3. **Deep Dive → LLM Client**: gpt-5 with the whole dive history; answers as Q&A cards
4. **Deep Dive → Blazor UI**: Answer card: Deeper, notes, follow-ups
5. **Deep Dive → Project Store**: Saves the Q&A, notes and their cost
6. **Deep Dive → LLM Client**: Apply: the mini model drafts one change request
7. **Blazor UI → Orchestrator**: The draft goes in as a normal change

## Decisions

- **r1** Core loop: Router, Architect, Advisor, Explainer; code applies and validates _(+13 ~0 −0)_
  - ⚖ Code validates every change: safer, one extra step per turn
  - ⚖ Two model sizes: gpt-5 for judgement, mini for cheap steps
- **r2** Add-ons: Flow Agent and Deep Dive, core loop unchanged _(+2 ~0 −0)_
  - ⚖ Deep Dive is read-only: changes still go through the Architect
- **r3** Flows: how a turn runs
- **r4** Renamed flow: Deep dive and Apply → Deep dive & Apply
- **r5** Imported: Flows: how a turn runs
- **r6** Imported: Flows: how a turn runs

## Deep dives

### Agents and context

_Started 2026-12-23 at r6._

#### Q1. How are the agents registered?

Plain ASP.NET Core dependency injection: one line per service in `Program.cs`, and primary constructors ask for what they need.

```
Program.cs                          Orchestrator.cs                    Home.razor
─────────────                       ─────────────────                  ──────────
AddSingleton<ProjectStore>  ─┐
AddSingleton<Llm>           ─┤      class Orchestrator(               @inject Orchestrator
AddScoped<RouterAgent>      ─┼────►   ProjectStore store,     ◄──────  @inject DeepDiveService
AddScoped<ArchitectAgent>   ─┤        RouterAgent router,                     │
AddScoped<ExplainerAgent>   ─┤        ArchitectAgent architect,               ▼
AddScoped<AdvisorAgent>     ─┤        ExplainerAgent explainer,     DeepDiveService(store,
AddScoped<FlowAgent>        ─┤        AdvisorAgent advisor,           DeepDiveAgent agent)
AddScoped<Orchestrator>     ─┤        FlowAgent flowAgent, …)
AddScoped<DeepDiveAgent>    ─┤
AddScoped<DeepDiveService>  ─┘      each agent: class XAgent(Llm llm)
```

#### Q2. How does the model for each agent get picked?

- **Registration:** one line per agent in `Program.cs`. No reflection, no discovery by name.
- **Injection:** C# 12 primary constructors.
  - Each agent asks only for `Llm` (some also take a logger): `class RouterAgent(Llm llm, ILogger<RouterAgent> log)`.
  - The `Orchestrator` lists the agents it uses in its constructor, and the container passes them in.
- **Entry points:** the UI never calls an agent directly. `Home.razor` injects only the `Orchestrator` (chat, Refine, flows) and the `DeepDiveService` (deep dives); each owns its agents.
- **Model per agent:** an agent calls `llm.For("Architect")` (its own role) when it runs. `Llm` reads `Foundry:Deployments:Architect` from `appsettings.json` and wraps the client in `MeteredChatClient`, which records cost and enforces the local-only block.
- **Lifetimes:** `ProjectStore` and `Llm` are singletons; the agents, `Orchestrator` and `DeepDiveService` are scoped (one set per browser tab / Blazor circuit).

#### Q3. What does the Llm class do?

`Llm` (`Agents.cs`) is a small **client factory**: an agent asks for a role and gets a ready chat client, created on first use and cached.

```
ArchitectAgent ──► llm.For("Architect")
                        │  first call for this role? → Create("Architect")
                        ▼
   appsettings.json  Foundry:Endpoint, Foundry:Deployments:Architect = "gpt-5"
   env var           Foundry__ApiKey  (→ config key Foundry:ApiKey)
                        │
      ApiKey set? ──yes──► ChatClient(deployment, ApiKeyCredential)
                  └─no───► ChatClient(deployment, DefaultAzureCredential → Entra token)
                        │
                        ▼  .AsIChatClient()          (OpenAI SDK → Microsoft.Extensions.AI)
               MeteredChatClient(role, deployment, Prices:gpt-5, localOnly check)
                        │  cached in clients["Architect"]
                        ▼
          GetResponseAsync<ArchitectResponse>(messages) ──► Foundry
```

**What it does**
- **Lazy, cached:** one client per role, kept in a locked dictionary (`Llm` is a singleton). The app runs before Foundry is configured; the error shows only when an agent runs.
- **Role → model by config:** `Foundry:Deployments:{role}`. Roles can share a deployment and still be costed separately.
- **Auth:** an API key if `Foundry:ApiKey` is set (the `Foundry__ApiKey` env var), otherwise `DefaultAzureCredential` (Entra; managed identity on App Service).
- **One interface:** `.AsIChatClient()`, so agents call `GetResponseAsync<T>` and get typed JSON back.
- **Wrapped:** `MeteredChatClient` blocks local-only projects and records tokens, time and cost of every call into `Meter.Calls`.

#### Q4. How do I add a new agent?

Three steps:

1. **Write the class** in `Agents.cs`: `class XAgent(Llm llm)` with a `const string Instructions` system prompt, calling `llm.For("X")`.
2. **Register it** in `Program.cs`: `builder.Services.AddScoped<XAgent>();`
3. **Wire it in and pick its model:** add it to the `Orchestrator`'s (or a service's) constructor, and add a `Foundry:Deployments:X` entry.

Foundry settings in `appsettings.json` (the API key is **not** here: it goes in the user environment variable `Foundry__ApiKey`):

```json
{
  "Foundry": {
    "Endpoint": "https://<your-resource>.openai.azure.com/openai/v1/",
    "Deployments": {
      "Architect": "gpt-5",
      "Advisor": "gpt-5",
      "Explainer": "gpt-5.4-mini",
      "Router": "gpt-5.4-mini",
      "Flow": "gpt-5.4-mini",
      "DeepDive": "gpt-5",
      "X": "gpt-5.4-mini"
    },
    "Prices": {
      "gpt-5": { "Input": 1.25, "CachedInput": 0.125, "Output": 10.0 },
      "gpt-5.4-mini": { "Input": 0.75, "CachedInput": 0.075, "Output": 4.5 }
    }
  }
}
```

- **Deployments:** role name → the deployment name in your Foundry resource. Several roles can share one deployment.
- **Prices:** USD per 1M tokens, per deployment; used only for the cost estimate shown after each reply. A deployment with no price still works, it just shows no cost.

#### Q5. Why is DeepDiveAgent injected into DeepDiveService and not into the Orchestrator? If the source is a dive tab, couldn't the Orchestrator route to it?

Yes, it would work: `SendAsync` could check "this came from a dive tab", skip the Router, and call `DeepDiveAgent`. It's kept out because of one rule the code follows:

> **The Orchestrator is the only thing that changes the diagram.** Anything that makes a revision goes through it, and anything that doesn't stays out of it.

```
                         makes a revision?
                    ┌──────── yes ────────┐            ┌──── no ────┐
                    │                     │            │            │
             Orchestrator.SendAsync                    DeepDiveService
   Router ─► Architect (patch ─► Validator ─► retry)   DeepDiveAgent: Q&A,
             Advisor / Explainer (chat reply)          go deeper, notes
             FlowAgent  ← in here: flows live in the        │
                         model, so saving one is a revision │ ↪ Apply
                    ▲                                       │
                    └──────── change request ───────────────┘
```

**When I'd change it:** if you wanted one front door, for example an API, an MCP tool, or a single chat box that can also open dives. In that case I'd add a thin dispatcher above both:

```
Dispatcher.HandleAsync(input, source)
  ├─ source = chat  ─► Orchestrator.SendAsync
  └─ source = dive  ─► DeepDiveService.AskAsync
```

That gives you one entry point without giving the Orchestrator a second job. The rule about who changes the diagram stays intact.

#### Q6. What does Project p hold, and how do the Orchestrator and DeepDiveService get it?

`Project` itself isn't injected. Both classes get the singleton **`ProjectStore`** and read `store.Project`, the one open project, into a local `p` at the start of each call. They pass that `p` to the agents as a plain argument:

```csharp
public class Orchestrator(ProjectStore store, RouterAgent router, …)   // ← injected
    var p = store.Project;                                              // ← read per call
    await architect.ProposeAsync(p, …);                                 // ← handed to the agent
```

A `Project` is exactly one file, `App_Data/projects/{id}.json`, loaded into memory (`Model/Architecture.cs`):

```
Project  (one JSON file)
├─ Id, CreatedAt, Name, Description, LocalOnly
├─ Revisions[]                      ← the diagram history (a tree)
│   └─ Revision: Id, ParentId, Trigger, Variant
│        ├─ Model: ArchitectureModel   ← the diagram itself
│        │    ├─ Components[]  (id, name, type, tech, boundary…)
│        │    ├─ Connections[] (from, to, label, protocol…)
│        │    ├─ Boundaries[]
│        │    └─ Flows[]       (steps: conn + reverse, or "inside node")
│        ├─ Patches[]   (what the Architect sent)
│        ├─ Diff        (added / changed / removed)
│        └─ Tradeoffs[]
├─ CurrentRevisionId                ← which revision is on screen
├─ Messages[]: ChatEntry            ← the main chat: your text, replies, bullets,
│                                     errors, Advisor options, RevisionId, FlowId, Calls
├─ Constraints[]                    ← existing / must-use / must-not / nfr
├─ Variants[]                       ← fork tabs: each has its own Messages,
│   ActiveVariantId                   Constraints and CurrentRevisionId
├─ DeepDives[]                      ← dive tabs: Origin, StartRevisionId, Summary
│   └─ Messages[]: DeepDiveEntry      user / assistant (Question, Text, Deeper, Next)
│                                     / note / applied, each with its Calls
├─ OtherCalls[]                     ← cost of calls outside chat (✨ description)
└─ TabOrder[]                       ← how you dragged the canvas tabs
```

**Computed properties (not saved, marked `[JsonIgnore]`)**
- `Current`: the revision on screen. `Model`: `Current.Model`, the diagram every agent sees.
- `Title`: your name for the project, else the diagram name, else the first message.
- `Calls` and `Cost`: every `ApiCall` across the chat, the dives and the inactive tabs, summed.
- `TabRevisions`: the history of the open fork tab, including the revisions before it forked.
- `LockedIds()`: the component ids locked by active "existing" constraints, which the Validator protects.

**Who uses what**

| Reader | Takes from `p` |
|---|---|
| Most agents (`Context.Build`) | `Model` as JSON, active `Constraints`, the last ~8 `Messages`, the selected component |
| Router | only the last few `Messages` and the new one |
| DeepDiveAgent | `Model`, plus that dive's `Origin`, `Messages` and notes |
| Validator | `Model`, `Constraints`, `LockedIds()` |
| ⤓ Markdown / ⤒ Import | the whole thing, minus the chat and the revision history (the import block carries one revision) |

**Forks swap fields in place.** Switching fork tabs swaps `Messages`, `Constraints` and `CurrentRevisionId` with the stored `Variant`, so the agents never need to know which tab they're in: `p` always looks like a single, ordinary project.

#### Q7. What does Context.Build do, and how does it build the context?

`Context.Build(p, about)` in `Agents.cs` builds the context as **one plain-text string**. It has no memory and no conversation object: on every call it rebuilds that string from `Project p`, and the agent sends it as a single user message. The model "remembers" only because it's shown the current state again each time.

```
Project p ──► Context.Build(p, about) ──► string
                                            │
messages = [ System: Instructions,          ← fixed, per agent
             User:   string + "REQUEST:\n" + what you typed,
             User:   "Your previous patches were rejected…"   ← only on Architect retries ]
                                            │
                                            ▼
                              llm.For("Architect").GetResponseAsync<T>
```

**What it puts in the string, in order**

| Section | Source | Detail |
|---|---|---|
| `CURRENT MODEL (JSON):` | `p.Model` → `Json.Write` | the whole diagram: components, connections, boundaries, flows |
| `CONSTRAINTS (user-confirmed…)` | `p.Constraints` where `Status == "active"` | one line each: `- k1 [existing] Azure AI Foundry… (locked component: foundry)`; pending suggestions are left out |
| `RECENT CONVERSATION:` | `p.Messages.TakeLast(9).SkipLast(1)` | the 8 messages before the newest one |
| selected component | the `about` argument | `The user selected component 'orch'…`, only if you clicked one |

What the model actually receives:

```
CURRENT MODEL (JSON):
{"name":"Agent orchestration framework","components":[{"id":"router",…}],…}

CONSTRAINTS (user-confirmed, must be respected):
- k1 [existing] Azure AI Foundry with gpt-5 … (locked component: foundry)
- k3 [must-not] No Node.js (match tech: Node)

RECENT CONVERSATION:
user: add a cost estimator
assistant: Added Cost Estimator; Orchestrator calls it after each reply
…
The user selected component 'orch' on the diagram; the request is about it.

REQUEST:
make the router cheaper
```

**Easy to miss**
- **`SkipLast(1)`:** by the time `Build` runs, your new message is already in `p.Messages`. Skipping it stops it from appearing twice, because the caller appends it after `REQUEST:`.
- **Assistant turns are only their bullets** (see the next question).
- **It's a snapshot of the open tab.** Forks swap `Messages` and `Constraints` inside `p`, so a fork tab automatically gets its own history.

**What each agent gets and returns** ("Shared context" is this string)

| Agent | Model | Gets | Returns | Can change the diagram? |
|---|---|---|---|---|
| Router | mini | The last ~3 messages and the new one. No model JSON. | One word: question, advise, flow or change | No. Skipped while the diagram has no links (intent is change). |
| Architect | gpt-5 | Shared context + the request + the last attempt's errors | Intent, patches, trade-offs, suggested constraints | **Yes, by patches only.** Code strips any flow patches. |
| Explainer | mini | Shared context + the question, or the change's diff and trade-offs | Up to 5 bullets, focus ids, a flow id, optional detail | No |
| Advisor | gpt-5 | Shared context + the question | 2-3 options (pros, cons, fit, change request), a recommendation | No. "Use this" goes back as a change. |
| Flow (add-on) | mini | Shared context + the explanation; on retry, the errors and the expected JSON shape | A name and steps (from, to, note, label) | Indirectly: code maps steps to links and saves them with setFlow. |
| Deep Dive (add-on) | gpt-5 | Its tab's latest model and active constraints, the reply it branched from, the whole dive history | Q&A cards, "Deeper" text | No. Apply drafts a change request (mini) for the main chat. |

**Cost:** the full model JSON is sent on every call, so input tokens grow with the diagram.

#### Q8. Which parts of an assistant reply go into the conversation history?

Only `Bullets`. For an assistant reply `Text` is usually empty: it holds just a header line when something fails ("I couldn't produce a valid change after 3 tries:"). The longer content lives in other fields of the same `ChatEntry`:

```
ChatEntry (assistant)                       sent as history?
├─ Bullets         ≤5 short lines           ✔  "assistant: b1; b2; b3"
├─ Text            failure header only      ✘
├─ Detail          long answer (Explainer,  ✘
│                  only when you asked for detail)
├─ Options +       Advisor's comparison     ✘
│  Recommendation
├─ Tradeoffs       Architect's trade-offs   ✘
├─ Errors          validator / model errors ✘
└─ Diagram         mini Mermaid snippet     ✘
```

This keeps the history short, but an agent can't "see" a detail that was only in `Detail`, the options or the trade-offs.

**The gap it causes:** an **Advisor** turn fills only `Options` and `Recommendation`, with no `Bullets` (`Orchestrator.cs`, the `advise` branch). Its history line is an empty `assistant: `. If you then type "go with option 2", the Architect sees your words but not what option 2 was.

The ↪ apply button on an option still works, because it sends that option's text itself. Only a free-typed follow-up loses the options.

**Possible fix** (a few lines in `Context.Build`): for an assistant turn with no bullets, send its option names and recommendation instead, for example `assistant: options: A) …; B) …; C) …; recommended: B`.

#### Q9. Is the first draw also applied as patches? Who assigns ids, and how do they stay the same across revisions so flows can use them?

Yes. There is no separate "draw" path: on an empty model the Architect returns a list of patches (components, boundaries, connections) and code applies them, exactly like a later change.

```
First draw: model is empty  →  Architect returns patches:
  addComponent {id:"order-api", name:"Order API", …}
  addComponent {id:"orders-db", …}
  connect      {from:"order-api", to:"orders-db", label:"save order"}
        │
        ▼  PatchApplier (code), on a copy of the model
  component id: Kebab(id ?? name)       "Order API" → "order-api"
                duplicate? → error ──► fed back to the Architect (retry)
  references:   exact id, else Kebab(ref) → "Order API" finds "order-api"
  connection id: model's id if new, else next free → "c1", "c2", …
        │
        ▼  Validator → revision r1
Later turns: updateComponent {id:"order-api", …}  ← same id, never renamed
Flows:       steps reference connections ("c1") or components ("orders-db")
```

| | Who picks it | Code's part | Stays stable because |
|---|---|---|---|
| **Component id** | the model (prompt: short kebab-case, reuse existing ids, never rename) | `Kebab()` normalizes it (falls back to the name); duplicates are rejected | there is no rename op; updates change name, tech and type, not the id |
| **Connection id** | the model may send one | kept only if new; otherwise the next free `cN` | never renumbered: removing `c3` leaves a gap |
| **Boundary / flow id** | the model | `Kebab()`, duplicates rejected | same as components |

**Why ids survive across revisions:** every call sends the current model JSON with its ids (Context.Build), and the model only sends changes that refer to them. Nothing is redrawn, so `order-api` and `c1` mean the same thing in r1 and r20. Diffs, locked components and flows all depend on that.

**References are forgiving:** a patch that names a component by its display name or with different casing (`"Order API"`) is matched to its kebab id (`order-api`), so it doesn't fail and cost a retry.

### LLM

_Started 2026-12-23 at r6._

#### Q1. Send the context on every request, or let Foundry keep the conversation server-side?

Server-side state saves you from resending the history, but you are **still billed for those tokens**, and it keeps a transcript rather than the current state.

```
Option A: client-side                        Option B: server-side (Foundry)
──────────────────────────────               ──────────────────────────────────
each call:                                   1st call: store = true → resp_1
  System: instructions                       next call: previous_response_id = resp_1
  User:   your context + request               (or a conversation id / Agent Service thread)
          ↑ rebuilt from your own store        + only the new message
  ──► Foundry (stateless)                    ──► Foundry replays the stored chain itself
```

| | A: send context each time | B: server keeps the conversation |
|---|---|---|
| **What the model sees** | The **current** state, plus the trimmed history you chose | The **whole transcript**, including every outdated state from earlier turns |
| **Cost** | You pay for what you send | Still billed: earlier turns in the chain count as input tokens on every call |
| **Payload** | Bigger request | Small request |
| **Trimming** | Full control (what, how much, in what form) | The server decides (`truncation`), or you start new chains |
| **Data location** | Only in your own store | Also stored in Azure for its retention period (check against your data rules) |
| **Portability** | Any `IChatClient` provider | Tied to the Responses, Conversations or Agent Service APIs (Azure's Conversations endpoint has open 404 reports) |
| **Where B wins** | — | Long, linear chats; server-side tools (file search, code interpreter); reasoning carried between turns |

**The cheaper lever is prompt caching, and it already works with A.** Foundry automatically caches a repeated **prefix** of the prompt (from about 1,024 tokens) and bills it at a much lower cached rate, about 10% of the normal input price. The response's usage reports it as cached input tokens. To get more hits, put stable content first (instructions, then rules, then slowly changing state) and what changes every turn last (history, then the request).

Sources: [OpenAI: conversation state](https://developers.openai.com/docs/guides/conversation-state?api-mode=responses) · [Azure Foundry: Responses API](https://learn.microsoft.com/en-us/azure/foundry/openai/how-to/responses) · [Q&A: token counting with previous_response_id](https://learn.microsoft.com/en-us/answers/questions/5791830/azure-openai-response-api-input-token-counting-wit) · [Q&A: conversation storage](https://learn.microsoft.com/en-ie/answers/questions/5587305/azure-openai-responses-api-conversation-storage) · [Q&A: Conversations API 404](https://learn.microsoft.com/en-us/answers/questions/5916654/azure-openai-conversations-api-endpoint-returns-40)

#### Q2. If every request is stateless, how can Foundry cache anything? It doesn't know the prompt was sent before.

It doesn't need to know. Prompt caching is matched on **content**, not on a session: the server keeps a short-lived cache of work it has already done, keyed by the exact beginning of the prompt.

```
Request 1  [ instructions | rules | current state | history | request A ]
              └──────── same tokens ───────┘
                            │ server computes the model's internal state
                            │ for these tokens and keeps it (in GPU memory)
                            ▼
                     cache: hash(prefix) → computed state     (lives minutes)

Request 2  [ instructions | rules | current state | history' | request B ]
              └──── prefix hash matches ───┘└── computed fresh ──┘
              billed as cached input (~10%)   billed as normal input
```

**How it works**
- **What's stored:** to read a prompt, the model computes internal values for every token (the "KV cache"). The cache keeps those values for the **start** of a prompt.
- **How a match is found:** a new request's opening tokens are hashed and looked up. If the first ~1,024 tokens or more are identical to a recent prompt on the same deployment, that work is reused. Matches then extend in steps of 128 tokens.
- **Why the request stays stateless:** you still send the whole prompt every time, and the answer is the same with or without a hit. The cache only makes the model faster and cheaper to run; it is not memory of your conversation.

**Rules that decide whether you get hits**
- **Exact prefix only.** One changed character early in the prompt (a timestamp, a reordered list, a new id) invalidates everything after it. Stable content goes first.
- **Short-lived:** entries are evicted after a few minutes without use (see the next question).
- **Scoped:** reused only within the same deployment; Azure doesn't share caches across subscriptions. It is in-memory, temporary, and not used for training.
- **Visible:** the response's `usage` reports the cached input tokens.

#### Q3. How long does a cached prefix last? Will a 20-minute gap still hit the cache?

A 20-minute gap will **usually miss**.

- **Normal eviction:** a cached prefix is typically dropped after about **5–10 minutes** without use.
- **Longer only when quiet:** when the service is lightly loaded, a prefix can survive up to about **1 hour**, but that isn't guaranteed.

| Gap between calls with the same prefix | Cache hit? |
|---|---|
| under ~5 min | very likely |
| 5–10 min | likely |
| 10–60 min | possible, only when the service is quiet; don't count on it |
| over 1 hour | no |

**Each hit restarts the timer.** If calls with the same prefix keep coming every few minutes, the prefix stays cached for the whole session.

**In practice:** most savings come from calls made close together, such as several agents or retries within one user turn on the same deployment. Between user turns you only get a hit when the next message comes within a few minutes. Compare the cached input tokens of a quick follow-up with one sent after a long pause to see it.

---
_Exported from Blocks, project `20261222-134029`. Import this file in Blocks (Projects → ⤒ Import) to get the diagram, flows, constraints and deep dives back._

<!-- blocks:import
{"title":"Multi-turn, multi-agent orchestration","description":"How Blocks runs agents: an Orchestrator routes each chat turn to Router, Architect, Advisor or Explainer on Azure AI Foundry, with code validating every change.","localOnly":true,"constraints":[{"id":"k1","kind":"existing","text":"Azure AI Foundry with gpt-5 and gpt-5.4-mini deployments","componentId":"foundry","status":"active"},{"id":"k2","kind":"must-use","text":"Blazor Server (C#)","matchTech":"Blazor","status":"active"},{"id":"k3","kind":"must-not","text":"No Node.js","matchTech":"Node","status":"active"},{"id":"k4","kind":"nfr","text":"Every model call is metered for tokens and cost","status":"active"},{"id":"k5","kind":"nfr","text":"The diagram changes only through validated patches","status":"active"}],"revisions":[{"trigger":"Imported from export","model":{"name":"Agent Orchestration","complexity":"balanced","components":[{"id":"user","name":"User","type":"client","tech":"Browser"},{"id":"ui","name":"Blazor UI","type":"frontend","tech":"Blazor Server","boundary":"app","notes":"Home.razor \u002B panels; one SignalR circuit per user"},{"id":"orch","name":"Orchestrator","type":"service","tech":"C# class","boundary":"app","notes":"Orchestrator.cs: runs one chat turn"},{"id":"router","name":"Router","type":"function","tech":"gpt-5.4-mini","boundary":"agents","notes":"Agents.cs RouterAgent: one word back"},{"id":"architect","name":"Architect","type":"service","tech":"gpt-5","boundary":"agents","notes":"Agents.cs ArchitectAgent: patch operations"},{"id":"advisor","name":"Advisor","type":"service","tech":"gpt-5","boundary":"agents","notes":"Agents.cs AdvisorAgent: options, no changes"},{"id":"explainer","name":"Explainer","type":"service","tech":"gpt-5.4-mini","boundary":"agents","notes":"Agents.cs ExplainerAgent: bullets \u002B focus ids"},{"id":"patcher","name":"Patch Applier","type":"service","tech":"C# class","boundary":"code","notes":"PatchApplier.cs: applies patches to a copy"},{"id":"validator","name":"Validator","type":"service","tech":"C# class","boundary":"code","notes":"Validator.cs: integrity \u002B constraints"},{"id":"renderer","name":"Mermaid Renderer","type":"service","tech":"C# \u002B Mermaid","boundary":"code","notes":"MermaidRenderer.cs: model to Mermaid text"},{"id":"store","name":"Project Store","type":"storage","tech":"JSON files","boundary":"app","notes":"ProjectStore: App_Data/projects/{id}.json"},{"id":"llm","name":"LLM Client","type":"gateway","tech":"MS.Extensions.AI","boundary":"app","notes":"Llm.For(role) \u002B MeteredChatClient"},{"id":"foundry","name":"Azure AI Foundry","type":"external","tech":"Foundry models","boundary":"azure"},{"id":"flow-agent","name":"Flow Agent","type":"service","tech":"gpt-5.4-mini","boundary":"agents","notes":"Agents.cs FlowAgent: steps between components"},{"id":"deep-dive","name":"Deep Dive","type":"service","tech":"gpt-5","boundary":"agents","notes":"DeepDive.cs: read-only Q\u0026A thread"}],"connections":[{"id":"c1","from":"user","to":"ui","kind":"sync","protocol":"SignalR","label":"Message"},{"id":"c2","from":"ui","to":"orch","kind":"sync","label":"SendAsync"},{"id":"c3","from":"orch","to":"router","kind":"sync","label":"Classify"},{"id":"c4","from":"orch","to":"architect","kind":"sync","label":"Propose"},{"id":"c5","from":"orch","to":"advisor","kind":"sync","label":"Compare"},{"id":"c6","from":"orch","to":"explainer","kind":"sync","label":"Annotate"},{"id":"c7","from":"orch","to":"patcher","kind":"sync","label":"Apply patches"},{"id":"c8","from":"orch","to":"validator","kind":"sync","label":"Validate"},{"id":"c9","from":"orch","to":"store","kind":"sync","label":"Add revision"},{"id":"c10","from":"orch","to":"renderer","kind":"sync","label":"Focus diagram"},{"id":"c11","from":"ui","to":"store","kind":"sync","label":"Read project"},{"id":"c12","from":"router","to":"llm","kind":"sync","label":"Chat call"},{"id":"c13","from":"architect","to":"llm","kind":"sync","label":"Chat call"},{"id":"c14","from":"advisor","to":"llm","kind":"sync","label":"Chat call"},{"id":"c15","from":"explainer","to":"llm","kind":"sync","label":"Chat call"},{"id":"c16","from":"llm","to":"foundry","kind":"sync","protocol":"HTTPS","label":"Chat API"},{"id":"c17","from":"ui","to":"renderer","kind":"sync","label":"Draw canvas"},{"id":"c18","from":"orch","to":"flow-agent","kind":"sync","label":"Draft flow"},{"id":"c19","from":"flow-agent","to":"llm","kind":"sync","label":"Chat call"},{"id":"c20","from":"ui","to":"deep-dive","kind":"sync","label":"Ask"},{"id":"c21","from":"deep-dive","to":"llm","kind":"sync","label":"Chat call"},{"id":"c22","from":"deep-dive","to":"store","kind":"sync","label":"Model \u002B Q\u0026A"}],"boundaries":[{"id":"app","name":"Blocks app","kind":"container"},{"id":"agents","name":"Agents.cs (Instructions)","kind":"container","parent":"app"},{"id":"code","name":"Deterministic code","kind":"container","parent":"app"},{"id":"azure","name":"Azure","kind":"network"}],"flows":[{"id":"change-request","name":"Change request","steps":[{"conn":"c1","note":"Types a change, e.g. \u0027add a Redis cache\u0027","reverse":false},{"conn":"c2","note":"Text \u002B selected component, if any","reverse":false},{"conn":"c3","note":"Last ~3 messages \u002B the new one; replies \u0027change\u0027","reverse":false},{"conn":"c4","note":"Shared context \u002B request: asks for patches","reverse":false},{"conn":"c13","note":"Structured-output call to gpt-5","reverse":false},{"conn":"c16","note":"HTTPS to Foundry; tokens and cost recorded on the reply","reverse":false},{"conn":"c4","note":"Patches, trade-offs, suggested constraints","reverse":true},{"conn":"c7","note":"Applies the patches to a copy of the model","reverse":false},{"conn":"c8","note":"Integrity \u002B constraints; errors go back to the Architect, max 2 retries","reverse":false},{"conn":"c9","note":"Valid: saved as a new revision","reverse":false},{"conn":"c6","note":"Diff \u002B trade-offs; returns bullets and focus ids","reverse":false},{"conn":"c10","note":"Draws only the focused components for the reply","reverse":false},{"conn":"c2","note":"Reply shown; the canvas redraws the new revision","reverse":true}],"stale":false},{"id":"question","name":"Question","steps":[{"conn":"c1","note":"Asks, e.g. \u0027how is a change validated?\u0027","reverse":false},{"conn":"c2","note":"Text \u002B selected component, if any","reverse":false},{"conn":"c3","note":"Replies \u0027question\u0027: the Architect is skipped","reverse":false},{"conn":"c6","note":"Shared context \u002B question","reverse":false},{"conn":"c15","note":"gpt-5.4-mini call: up to 5 bullets \u002B focus ids","reverse":false},{"conn":"c10","note":"Focus ids become a small diagram","reverse":false},{"conn":"c2","note":"Bullets \u002B diagram; no revision saved","reverse":true}],"stale":false},{"id":"advise-then-apply","name":"Advise, then apply","steps":[{"conn":"c1","note":"Asks which option is better","reverse":false},{"conn":"c2","note":"Text \u002B selected component, if any","reverse":false},{"conn":"c3","note":"Replies \u0027advise\u0027","reverse":false},{"conn":"c5","note":"Shared context \u002B question","reverse":false},{"conn":"c14","note":"gpt-5: 2-3 options, pros, cons, one change request each","reverse":false},{"conn":"c2","note":"Options shown, each with \u0027Use this\u0027","reverse":true},{"conn":"c2","note":"\u0027Use this\u0027 sends that request as a change; skips the Router","reverse":false},{"conn":"c4","note":"From here it\u0027s the change-request path","reverse":false}],"stale":false},{"id":"build-a-flow","name":"Build a flow","steps":[{"conn":"c2","note":"\u0027build flow\u0027 on an answer, or the Router said \u0027flow\u0027","reverse":false},{"conn":"c18","note":"Shared context \u002B the explanation to map","reverse":false},{"conn":"c19","note":"gpt-5.4-mini: JSON steps with from/to component ids","reverse":false},{"conn":"c18","note":"Flow name \u002B steps; salvaged if the JSON is odd","reverse":true},{"node":"orch","note":"Maps each step to a link or its reverse; adds a link only if none","reverse":false},{"conn":"c7","note":"setFlow patch on a copy of the model","reverse":false},{"conn":"c8","note":"Errors go back to the Flow Agent with the expected JSON shape","reverse":false},{"conn":"c9","note":"Saved as a revision, so it can be undone","reverse":false}],"stale":false},{"id":"deep-dive-and-apply","name":"Deep dive and Apply","steps":[{"conn":"c20","note":"Opened from a reply: its question \u002B answer is the origin","reverse":false},{"conn":"c22","note":"Reads its tab\u0027s latest model and constraints","reverse":true},{"conn":"c21","note":"gpt-5 with the whole dive history; answers as Q\u0026A cards","reverse":false},{"conn":"c20","note":"Answer card: Deeper, notes, follow-ups","reverse":true},{"conn":"c22","note":"Saves the Q\u0026A, notes and their cost","reverse":false},{"conn":"c21","note":"Apply: the mini model drafts one change request","reverse":false},{"conn":"c2","note":"The draft goes in as a normal change","reverse":false}],"stale":false}]},"tradeoffs":[]}],"deepDives":[{"id":"d1","title":"Agents and context","createdAt":"2026-12-23T08:39:26.5189998-05:00","startRevisionId":"r6","origin":"Question: How are the agents registered and wired together, how does each get its Foundry client, what does Project p hold, and how is each agent\u0027s context built from it?","messages":[{"role":"assistant","text":"Plain ASP.NET Core dependency injection: one line per service in \u0060Program.cs\u0060, and primary constructors ask for what they need.\n\n\u0060\u0060\u0060\nProgram.cs                          Orchestrator.cs                    Home.razor\n\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500                       \u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500                  \u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\nAddSingleton\u003CProjectStore\u003E  \u2500\u2510\nAddSingleton\u003CLlm\u003E           \u2500\u2524      class Orchestrator(               @inject Orchestrator\nAddScoped\u003CRouterAgent\u003E      \u2500\u253C\u2500\u2500\u2500\u2500\u25BA   ProjectStore store,     \u25C4\u2500\u2500\u2500\u2500\u2500\u2500  @inject DeepDiveService\nAddScoped\u003CArchitectAgent\u003E   \u2500\u2524        RouterAgent router,                     \u2502\nAddScoped\u003CExplainerAgent\u003E   \u2500\u2524        ArchitectAgent architect,               \u25BC\nAddScoped\u003CAdvisorAgent\u003E     \u2500\u2524        ExplainerAgent explainer,     DeepDiveService(store,\nAddScoped\u003CFlowAgent\u003E        \u2500\u2524        AdvisorAgent advisor,           DeepDiveAgent agent)\nAddScoped\u003COrchestrator\u003E     \u2500\u2524        FlowAgent flowAgent, \u2026)\nAddScoped\u003CDeepDiveAgent\u003E    \u2500\u2524\nAddScoped\u003CDeepDiveService\u003E  \u2500\u2518      each agent: class XAgent(Llm llm)\n\u0060\u0060\u0060","question":"How are the agents registered?","next":[],"calls":[]},{"role":"assistant","text":"- **Registration:** one line per agent in \u0060Program.cs\u0060. No reflection, no discovery by name.\n- **Injection:** C# 12 primary constructors.\n  - Each agent asks only for \u0060Llm\u0060 (some also take a logger): \u0060class RouterAgent(Llm llm, ILogger\u003CRouterAgent\u003E log)\u0060.\n  - The \u0060Orchestrator\u0060 lists the agents it uses in its constructor, and the container passes them in.\n- **Entry points:** the UI never calls an agent directly. \u0060Home.razor\u0060 injects only the \u0060Orchestrator\u0060 (chat, Refine, flows) and the \u0060DeepDiveService\u0060 (deep dives); each owns its agents.\n- **Model per agent:** an agent calls \u0060llm.For(\u0022Architect\u0022)\u0060 (its own role) when it runs. \u0060Llm\u0060 reads \u0060Foundry:Deployments:Architect\u0060 from \u0060appsettings.json\u0060 and wraps the client in \u0060MeteredChatClient\u0060, which records cost and enforces the local-only block.\n- **Lifetimes:** \u0060ProjectStore\u0060 and \u0060Llm\u0060 are singletons; the agents, \u0060Orchestrator\u0060 and \u0060DeepDiveService\u0060 are scoped (one set per browser tab / Blazor circuit).","question":"How does the model for each agent get picked?","next":[],"calls":[]},{"role":"assistant","text":"\u0060Llm\u0060 (\u0060Agents.cs\u0060) is a small **client factory**: an agent asks for a role and gets a ready chat client, created on first use and cached.\n\n\u0060\u0060\u0060\nArchitectAgent \u2500\u2500\u25BA llm.For(\u0022Architect\u0022)\n                        \u2502  first call for this role? \u2192 Create(\u0022Architect\u0022)\n                        \u25BC\n   appsettings.json  Foundry:Endpoint, Foundry:Deployments:Architect = \u0022gpt-5\u0022\n   env var           Foundry__ApiKey  (\u2192 config key Foundry:ApiKey)\n                        \u2502\n      ApiKey set? \u2500\u2500yes\u2500\u2500\u25BA ChatClient(deployment, ApiKeyCredential)\n                  \u2514\u2500no\u2500\u2500\u2500\u25BA ChatClient(deployment, DefaultAzureCredential \u2192 Entra token)\n                        \u2502\n                        \u25BC  .AsIChatClient()          (OpenAI SDK \u2192 Microsoft.Extensions.AI)\n               MeteredChatClient(role, deployment, Prices:gpt-5, localOnly check)\n                        \u2502  cached in clients[\u0022Architect\u0022]\n                        \u25BC\n          GetResponseAsync\u003CArchitectResponse\u003E(messages) \u2500\u2500\u25BA Foundry\n\u0060\u0060\u0060\n\n**What it does**\n- **Lazy, cached:** one client per role, kept in a locked dictionary (\u0060Llm\u0060 is a singleton). The app runs before Foundry is configured; the error shows only when an agent runs.\n- **Role \u2192 model by config:** \u0060Foundry:Deployments:{role}\u0060. Roles can share a deployment and still be costed separately.\n- **Auth:** an API key if \u0060Foundry:ApiKey\u0060 is set (the \u0060Foundry__ApiKey\u0060 env var), otherwise \u0060DefaultAzureCredential\u0060 (Entra; managed identity on App Service).\n- **One interface:** \u0060.AsIChatClient()\u0060, so agents call \u0060GetResponseAsync\u003CT\u003E\u0060 and get typed JSON back.\n- **Wrapped:** \u0060MeteredChatClient\u0060 blocks local-only projects and records tokens, time and cost of every call into \u0060Meter.Calls\u0060.","question":"What does the Llm class do?","next":[],"calls":[]},{"role":"assistant","text":"Three steps:\n\n1. **Write the class** in \u0060Agents.cs\u0060: \u0060class XAgent(Llm llm)\u0060 with a \u0060const string Instructions\u0060 system prompt, calling \u0060llm.For(\u0022X\u0022)\u0060.\n2. **Register it** in \u0060Program.cs\u0060: \u0060builder.Services.AddScoped\u003CXAgent\u003E();\u0060\n3. **Wire it in and pick its model:** add it to the \u0060Orchestrator\u0060\u0027s (or a service\u0027s) constructor, and add a \u0060Foundry:Deployments:X\u0060 entry.\n\nFoundry settings in \u0060appsettings.json\u0060 (the API key is **not** here: it goes in the user environment variable \u0060Foundry__ApiKey\u0060):\n\n\u0060\u0060\u0060json\n{\n  \u0022Foundry\u0022: {\n    \u0022Endpoint\u0022: \u0022https://\u003Cyour-resource\u003E.openai.azure.com/openai/v1/\u0022,\n    \u0022Deployments\u0022: {\n      \u0022Architect\u0022: \u0022gpt-5\u0022,\n      \u0022Advisor\u0022: \u0022gpt-5\u0022,\n      \u0022Explainer\u0022: \u0022gpt-5.4-mini\u0022,\n      \u0022Router\u0022: \u0022gpt-5.4-mini\u0022,\n      \u0022Flow\u0022: \u0022gpt-5.4-mini\u0022,\n      \u0022DeepDive\u0022: \u0022gpt-5\u0022,\n      \u0022X\u0022: \u0022gpt-5.4-mini\u0022\n    },\n    \u0022Prices\u0022: {\n      \u0022gpt-5\u0022: { \u0022Input\u0022: 1.25, \u0022CachedInput\u0022: 0.125, \u0022Output\u0022: 10.0 },\n      \u0022gpt-5.4-mini\u0022: { \u0022Input\u0022: 0.75, \u0022CachedInput\u0022: 0.075, \u0022Output\u0022: 4.5 }\n    }\n  }\n}\n\u0060\u0060\u0060\n\n- **Deployments:** role name \u2192 the deployment name in your Foundry resource. Several roles can share one deployment.\n- **Prices:** USD per 1M tokens, per deployment; used only for the cost estimate shown after each reply. A deployment with no price still works, it just shows no cost.","question":"How do I add a new agent?","next":[],"calls":[]},{"role":"assistant","text":"Yes, it would work: \u0060SendAsync\u0060 could check \u0022this came from a dive tab\u0022, skip the Router, and call \u0060DeepDiveAgent\u0060. It\u0027s kept out because of one rule the code follows:\n\n\u003E **The Orchestrator is the only thing that changes the diagram.** Anything that makes a revision goes through it, and anything that doesn\u0027t stays out of it.\n\n\u0060\u0060\u0060\n                         makes a revision?\n                    \u250C\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500 yes \u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2510            \u250C\u2500\u2500\u2500\u2500 no \u2500\u2500\u2500\u2500\u2510\n                    \u2502                     \u2502            \u2502            \u2502\n             Orchestrator.SendAsync                    DeepDiveService\n   Router \u2500\u25BA Architect (patch \u2500\u25BA Validator \u2500\u25BA retry)   DeepDiveAgent: Q\u0026A,\n             Advisor / Explainer (chat reply)          go deeper, notes\n             FlowAgent  \u2190 in here: flows live in the        \u2502\n                         model, so saving one is a revision \u2502 \u21AA Apply\n                    \u25B2                                       \u2502\n                    \u2514\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500 change request \u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2518\n\u0060\u0060\u0060\n\n**When I\u0027d change it:** if you wanted one front door, for example an API, an MCP tool, or a single chat box that can also open dives. In that case I\u0027d add a thin dispatcher above both:\n\n\u0060\u0060\u0060\nDispatcher.HandleAsync(input, source)\n  \u251C\u2500 source = chat  \u2500\u25BA Orchestrator.SendAsync\n  \u2514\u2500 source = dive  \u2500\u25BA DeepDiveService.AskAsync\n\u0060\u0060\u0060\n\nThat gives you one entry point without giving the Orchestrator a second job. The rule about who changes the diagram stays intact.","question":"Why is DeepDiveAgent injected into DeepDiveService and not into the Orchestrator? If the source is a dive tab, couldn\u0027t the Orchestrator route to it?","next":[],"calls":[]},{"role":"assistant","text":"\u0060Project\u0060 itself isn\u0027t injected. Both classes get the singleton **\u0060ProjectStore\u0060** and read \u0060store.Project\u0060, the one open project, into a local \u0060p\u0060 at the start of each call. They pass that \u0060p\u0060 to the agents as a plain argument:\n\n\u0060\u0060\u0060csharp\npublic class Orchestrator(ProjectStore store, RouterAgent router, \u2026)   // \u2190 injected\n    var p = store.Project;                                              // \u2190 read per call\n    await architect.ProposeAsync(p, \u2026);                                 // \u2190 handed to the agent\n\u0060\u0060\u0060\n\nA \u0060Project\u0060 is exactly one file, \u0060App_Data/projects/{id}.json\u0060, loaded into memory (\u0060Model/Architecture.cs\u0060):\n\n\u0060\u0060\u0060\nProject  (one JSON file)\n\u251C\u2500 Id, CreatedAt, Name, Description, LocalOnly\n\u251C\u2500 Revisions[]                      \u2190 the diagram history (a tree)\n\u2502   \u2514\u2500 Revision: Id, ParentId, Trigger, Variant\n\u2502        \u251C\u2500 Model: ArchitectureModel   \u2190 the diagram itself\n\u2502        \u2502    \u251C\u2500 Components[]  (id, name, type, tech, boundary\u2026)\n\u2502        \u2502    \u251C\u2500 Connections[] (from, to, label, protocol\u2026)\n\u2502        \u2502    \u251C\u2500 Boundaries[]\n\u2502        \u2502    \u2514\u2500 Flows[]       (steps: conn \u002B reverse, or \u0022inside node\u0022)\n\u2502        \u251C\u2500 Patches[]   (what the Architect sent)\n\u2502        \u251C\u2500 Diff        (added / changed / removed)\n\u2502        \u2514\u2500 Tradeoffs[]\n\u251C\u2500 CurrentRevisionId                \u2190 which revision is on screen\n\u251C\u2500 Messages[]: ChatEntry            \u2190 the main chat: your text, replies, bullets,\n\u2502                                     errors, Advisor options, RevisionId, FlowId, Calls\n\u251C\u2500 Constraints[]                    \u2190 existing / must-use / must-not / nfr\n\u251C\u2500 Variants[]                       \u2190 fork tabs: each has its own Messages,\n\u2502   ActiveVariantId                   Constraints and CurrentRevisionId\n\u251C\u2500 DeepDives[]                      \u2190 dive tabs: Origin, StartRevisionId, Summary\n\u2502   \u2514\u2500 Messages[]: DeepDiveEntry      user / assistant (Question, Text, Deeper, Next)\n\u2502                                     / note / applied, each with its Calls\n\u251C\u2500 OtherCalls[]                     \u2190 cost of calls outside chat (\u2728 description)\n\u2514\u2500 TabOrder[]                       \u2190 how you dragged the canvas tabs\n\u0060\u0060\u0060\n\n**Computed properties (not saved, marked \u0060[JsonIgnore]\u0060)**\n- \u0060Current\u0060: the revision on screen. \u0060Model\u0060: \u0060Current.Model\u0060, the diagram every agent sees.\n- \u0060Title\u0060: your name for the project, else the diagram name, else the first message.\n- \u0060Calls\u0060 and \u0060Cost\u0060: every \u0060ApiCall\u0060 across the chat, the dives and the inactive tabs, summed.\n- \u0060TabRevisions\u0060: the history of the open fork tab, including the revisions before it forked.\n- \u0060LockedIds()\u0060: the component ids locked by active \u0022existing\u0022 constraints, which the Validator protects.\n\n**Who uses what**\n\n| Reader | Takes from \u0060p\u0060 |\n|---|---|\n| Most agents (\u0060Context.Build\u0060) | \u0060Model\u0060 as JSON, active \u0060Constraints\u0060, the last ~8 \u0060Messages\u0060, the selected component |\n| Router | only the last few \u0060Messages\u0060 and the new one |\n| DeepDiveAgent | \u0060Model\u0060, plus that dive\u0027s \u0060Origin\u0060, \u0060Messages\u0060 and notes |\n| Validator | \u0060Model\u0060, \u0060Constraints\u0060, \u0060LockedIds()\u0060 |\n| \u2913 Markdown / \u2912 Import | the whole thing, minus the chat and the revision history (the import block carries one revision) |\n\n**Forks swap fields in place.** Switching fork tabs swaps \u0060Messages\u0060, \u0060Constraints\u0060 and \u0060CurrentRevisionId\u0060 with the stored \u0060Variant\u0060, so the agents never need to know which tab they\u0027re in: \u0060p\u0060 always looks like a single, ordinary project.","question":"What does Project p hold, and how do the Orchestrator and DeepDiveService get it?","next":[],"calls":[]},{"role":"assistant","text":"\u0060Context.Build(p, about)\u0060 in \u0060Agents.cs\u0060 builds the context as **one plain-text string**. It has no memory and no conversation object: on every call it rebuilds that string from \u0060Project p\u0060, and the agent sends it as a single user message. The model \u0022remembers\u0022 only because it\u0027s shown the current state again each time.\n\n\u0060\u0060\u0060\nProject p \u2500\u2500\u25BA Context.Build(p, about) \u2500\u2500\u25BA string\n                                            \u2502\nmessages = [ System: Instructions,          \u2190 fixed, per agent\n             User:   string \u002B \u0022REQUEST:\\n\u0022 \u002B what you typed,\n             User:   \u0022Your previous patches were rejected\u2026\u0022   \u2190 only on Architect retries ]\n                                            \u2502\n                                            \u25BC\n                              llm.For(\u0022Architect\u0022).GetResponseAsync\u003CT\u003E\n\u0060\u0060\u0060\n\n**What it puts in the string, in order**\n\n| Section | Source | Detail |\n|---|---|---|\n| \u0060CURRENT MODEL (JSON):\u0060 | \u0060p.Model\u0060 \u2192 \u0060Json.Write\u0060 | the whole diagram: components, connections, boundaries, flows |\n| \u0060CONSTRAINTS (user-confirmed\u2026)\u0060 | \u0060p.Constraints\u0060 where \u0060Status == \u0022active\u0022\u0060 | one line each: \u0060- k1 [existing] Azure AI Foundry\u2026 (locked component: foundry)\u0060; pending suggestions are left out |\n| \u0060RECENT CONVERSATION:\u0060 | \u0060p.Messages.TakeLast(9).SkipLast(1)\u0060 | the 8 messages before the newest one |\n| selected component | the \u0060about\u0060 argument | \u0060The user selected component \u0027orch\u0027\u2026\u0060, only if you clicked one |\n\nWhat the model actually receives:\n\n\u0060\u0060\u0060\nCURRENT MODEL (JSON):\n{\u0022name\u0022:\u0022Agent orchestration framework\u0022,\u0022components\u0022:[{\u0022id\u0022:\u0022router\u0022,\u2026}],\u2026}\n\nCONSTRAINTS (user-confirmed, must be respected):\n- k1 [existing] Azure AI Foundry with gpt-5 \u2026 (locked component: foundry)\n- k3 [must-not] No Node.js (match tech: Node)\n\nRECENT CONVERSATION:\nuser: add a cost estimator\nassistant: Added Cost Estimator; Orchestrator calls it after each reply\n\u2026\nThe user selected component \u0027orch\u0027 on the diagram; the request is about it.\n\nREQUEST:\nmake the router cheaper\n\u0060\u0060\u0060\n\n**Easy to miss**\n- **\u0060SkipLast(1)\u0060:** by the time \u0060Build\u0060 runs, your new message is already in \u0060p.Messages\u0060. Skipping it stops it from appearing twice, because the caller appends it after \u0060REQUEST:\u0060.\n- **Assistant turns are only their bullets** (see the next question).\n- **It\u0027s a snapshot of the open tab.** Forks swap \u0060Messages\u0060 and \u0060Constraints\u0060 inside \u0060p\u0060, so a fork tab automatically gets its own history.\n\n**What each agent gets and returns** (\u0022Shared context\u0022 is this string)\n\n| Agent | Model | Gets | Returns | Can change the diagram? |\n|---|---|---|---|---|\n| Router | mini | The last ~3 messages and the new one. No model JSON. | One word: question, advise, flow or change | No. Skipped while the diagram has no links (intent is change). |\n| Architect | gpt-5 | Shared context \u002B the request \u002B the last attempt\u0027s errors | Intent, patches, trade-offs, suggested constraints | **Yes, by patches only.** Code strips any flow patches. |\n| Explainer | mini | Shared context \u002B the question, or the change\u0027s diff and trade-offs | Up to 5 bullets, focus ids, a flow id, optional detail | No |\n| Advisor | gpt-5 | Shared context \u002B the question | 2-3 options (pros, cons, fit, change request), a recommendation | No. \u0022Use this\u0022 goes back as a change. |\n| Flow (add-on) | mini | Shared context \u002B the explanation; on retry, the errors and the expected JSON shape | A name and steps (from, to, note, label) | Indirectly: code maps steps to links and saves them with setFlow. |\n| Deep Dive (add-on) | gpt-5 | Its tab\u0027s latest model and active constraints, the reply it branched from, the whole dive history | Q\u0026A cards, \u0022Deeper\u0022 text | No. Apply drafts a change request (mini) for the main chat. |\n\n**Cost:** the full model JSON is sent on every call, so input tokens grow with the diagram.","question":"What does Context.Build do, and how does it build the context?","next":[],"calls":[]},{"role":"assistant","text":"Only \u0060Bullets\u0060. For an assistant reply \u0060Text\u0060 is usually empty: it holds just a header line when something fails (\u0022I couldn\u0027t produce a valid change after 3 tries:\u0022). The longer content lives in other fields of the same \u0060ChatEntry\u0060:\n\n\u0060\u0060\u0060\nChatEntry (assistant)                       sent as history?\n\u251C\u2500 Bullets         \u22645 short lines           \u2714  \u0022assistant: b1; b2; b3\u0022\n\u251C\u2500 Text            failure header only      \u2718\n\u251C\u2500 Detail          long answer (Explainer,  \u2718\n\u2502                  only when you asked for detail)\n\u251C\u2500 Options \u002B       Advisor\u0027s comparison     \u2718\n\u2502  Recommendation\n\u251C\u2500 Tradeoffs       Architect\u0027s trade-offs   \u2718\n\u251C\u2500 Errors          validator / model errors \u2718\n\u2514\u2500 Diagram         mini Mermaid snippet     \u2718\n\u0060\u0060\u0060\n\nThis keeps the history short, but an agent can\u0027t \u0022see\u0022 a detail that was only in \u0060Detail\u0060, the options or the trade-offs.\n\n**The gap it causes:** an **Advisor** turn fills only \u0060Options\u0060 and \u0060Recommendation\u0060, with no \u0060Bullets\u0060 (\u0060Orchestrator.cs\u0060, the \u0060advise\u0060 branch). Its history line is an empty \u0060assistant: \u0060. If you then type \u0022go with option 2\u0022, the Architect sees your words but not what option 2 was.\n\nThe \u21AA apply button on an option still works, because it sends that option\u0027s text itself. Only a free-typed follow-up loses the options.\n\n**Possible fix** (a few lines in \u0060Context.Build\u0060): for an assistant turn with no bullets, send its option names and recommendation instead, for example \u0060assistant: options: A) \u2026; B) \u2026; C) \u2026; recommended: B\u0060.","question":"Which parts of an assistant reply go into the conversation history?","next":[],"calls":[]},{"role":"assistant","text":"Yes. There is no separate \u0022draw\u0022 path: on an empty model the Architect returns a list of patches (components, boundaries, connections) and code applies them, exactly like a later change.\n\n\u0060\u0060\u0060\nFirst draw: model is empty  \u2192  Architect returns patches:\n  addComponent {id:\u0022order-api\u0022, name:\u0022Order API\u0022, \u2026}\n  addComponent {id:\u0022orders-db\u0022, \u2026}\n  connect      {from:\u0022order-api\u0022, to:\u0022orders-db\u0022, label:\u0022save order\u0022}\n        \u2502\n        \u25BC  PatchApplier (code), on a copy of the model\n  component id: Kebab(id ?? name)       \u0022Order API\u0022 \u2192 \u0022order-api\u0022\n                duplicate? \u2192 error \u2500\u2500\u25BA fed back to the Architect (retry)\n  references:   exact id, else Kebab(ref) \u2192 \u0022Order API\u0022 finds \u0022order-api\u0022\n  connection id: model\u0027s id if new, else next free \u2192 \u0022c1\u0022, \u0022c2\u0022, \u2026\n        \u2502\n        \u25BC  Validator \u2192 revision r1\nLater turns: updateComponent {id:\u0022order-api\u0022, \u2026}  \u2190 same id, never renamed\nFlows:       steps reference connections (\u0022c1\u0022) or components (\u0022orders-db\u0022)\n\u0060\u0060\u0060\n\n| | Who picks it | Code\u0027s part | Stays stable because |\n|---|---|---|---|\n| **Component id** | the model (prompt: short kebab-case, reuse existing ids, never rename) | \u0060Kebab()\u0060 normalizes it (falls back to the name); duplicates are rejected | there is no rename op; updates change name, tech and type, not the id |\n| **Connection id** | the model may send one | kept only if new; otherwise the next free \u0060cN\u0060 | never renumbered: removing \u0060c3\u0060 leaves a gap |\n| **Boundary / flow id** | the model | \u0060Kebab()\u0060, duplicates rejected | same as components |\n\n**Why ids survive across revisions:** every call sends the current model JSON with its ids (Context.Build), and the model only sends changes that refer to them. Nothing is redrawn, so \u0060order-api\u0060 and \u0060c1\u0060 mean the same thing in r1 and r20. Diffs, locked components and flows all depend on that.\n\n**References are forgiving:** a patch that names a component by its display name or with different casing (\u0060\u0022Order API\u0022\u0060) is matched to its kebab id (\u0060order-api\u0060), so it doesn\u0027t fail and cost a retry.","question":"Is the first draw also applied as patches? Who assigns ids, and how do they stay the same across revisions so flows can use them?","next":[],"calls":[]}]},{"id":"d2","title":"LLM","createdAt":"2026-12-23T12:16:43.8344112-05:00","startRevisionId":"r6","origin":"Question: How should conversation state be handled with Azure AI Foundry: client-side context or server-side conversations?","messages":[{"role":"assistant","text":"Server-side state saves you from resending the history, but you are **still billed for those tokens**, and it keeps a transcript rather than the current state.\n\n\u0060\u0060\u0060\nOption A: client-side                        Option B: server-side (Foundry)\n\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500               \u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\neach call:                                   1st call: store = true \u2192 resp_1\n  System: instructions                       next call: previous_response_id = resp_1\n  User:   your context \u002B request               (or a conversation id / Agent Service thread)\n          \u2191 rebuilt from your own store        \u002B only the new message\n  \u2500\u2500\u25BA Foundry (stateless)                    \u2500\u2500\u25BA Foundry replays the stored chain itself\n\u0060\u0060\u0060\n\n| | A: send context each time | B: server keeps the conversation |\n|---|---|---|\n| **What the model sees** | The **current** state, plus the trimmed history you chose | The **whole transcript**, including every outdated state from earlier turns |\n| **Cost** | You pay for what you send | Still billed: earlier turns in the chain count as input tokens on every call |\n| **Payload** | Bigger request | Small request |\n| **Trimming** | Full control (what, how much, in what form) | The server decides (\u0060truncation\u0060), or you start new chains |\n| **Data location** | Only in your own store | Also stored in Azure for its retention period (check against your data rules) |\n| **Portability** | Any \u0060IChatClient\u0060 provider | Tied to the Responses, Conversations or Agent Service APIs (Azure\u0027s Conversations endpoint has open 404 reports) |\n| **Where B wins** | \u2014 | Long, linear chats; server-side tools (file search, code interpreter); reasoning carried between turns |\n\n**The cheaper lever is prompt caching, and it already works with A.** Foundry automatically caches a repeated **prefix** of the prompt (from about 1,024 tokens) and bills it at a much lower cached rate, about 10% of the normal input price. The response\u0027s usage reports it as cached input tokens. To get more hits, put stable content first (instructions, then rules, then slowly changing state) and what changes every turn last (history, then the request).\n\nSources: [OpenAI: conversation state](https://developers.openai.com/docs/guides/conversation-state?api-mode=responses) \u00B7 [Azure Foundry: Responses API](https://learn.microsoft.com/en-us/azure/foundry/openai/how-to/responses) \u00B7 [Q\u0026A: token counting with previous_response_id](https://learn.microsoft.com/en-us/answers/questions/5791830/azure-openai-response-api-input-token-counting-wit) \u00B7 [Q\u0026A: conversation storage](https://learn.microsoft.com/en-ie/answers/questions/5587305/azure-openai-responses-api-conversation-storage) \u00B7 [Q\u0026A: Conversations API 404](https://learn.microsoft.com/en-us/answers/questions/5916654/azure-openai-conversations-api-endpoint-returns-40)","question":"Send the context on every request, or let Foundry keep the conversation server-side?","next":[],"calls":[]},{"role":"assistant","text":"It doesn\u0027t need to know. Prompt caching is matched on **content**, not on a session: the server keeps a short-lived cache of work it has already done, keyed by the exact beginning of the prompt.\n\n\u0060\u0060\u0060\nRequest 1  [ instructions | rules | current state | history | request A ]\n              \u2514\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500 same tokens \u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2518\n                            \u2502 server computes the model\u0027s internal state\n                            \u2502 for these tokens and keeps it (in GPU memory)\n                            \u25BC\n                     cache: hash(prefix) \u2192 computed state     (lives minutes)\n\nRequest 2  [ instructions | rules | current state | history\u0027 | request B ]\n              \u2514\u2500\u2500\u2500\u2500 prefix hash matches \u2500\u2500\u2500\u2518\u2514\u2500\u2500 computed fresh \u2500\u2500\u2518\n              billed as cached input (~10%)   billed as normal input\n\u0060\u0060\u0060\n\n**How it works**\n- **What\u0027s stored:** to read a prompt, the model computes internal values for every token (the \u0022KV cache\u0022). The cache keeps those values for the **start** of a prompt.\n- **How a match is found:** a new request\u0027s opening tokens are hashed and looked up. If the first ~1,024 tokens or more are identical to a recent prompt on the same deployment, that work is reused. Matches then extend in steps of 128 tokens.\n- **Why the request stays stateless:** you still send the whole prompt every time, and the answer is the same with or without a hit. The cache only makes the model faster and cheaper to run; it is not memory of your conversation.\n\n**Rules that decide whether you get hits**\n- **Exact prefix only.** One changed character early in the prompt (a timestamp, a reordered list, a new id) invalidates everything after it. Stable content goes first.\n- **Short-lived:** entries are evicted after a few minutes without use (see the next question).\n- **Scoped:** reused only within the same deployment; Azure doesn\u0027t share caches across subscriptions. It is in-memory, temporary, and not used for training.\n- **Visible:** the response\u0027s \u0060usage\u0060 reports the cached input tokens.","question":"If every request is stateless, how can Foundry cache anything? It doesn\u0027t know the prompt was sent before.","next":[],"calls":[]},{"role":"assistant","text":"A 20-minute gap will **usually miss**.\n\n- **Normal eviction:** a cached prefix is typically dropped after about **5\u201310 minutes** without use.\n- **Longer only when quiet:** when the service is lightly loaded, a prefix can survive up to about **1 hour**, but that isn\u0027t guaranteed.\n\n| Gap between calls with the same prefix | Cache hit? |\n|---|---|\n| under ~5 min | very likely |\n| 5\u201310 min | likely |\n| 10\u201360 min | possible, only when the service is quiet; don\u0027t count on it |\n| over 1 hour | no |\n\n**Each hit restarts the timer.** If calls with the same prefix keep coming every few minutes, the prefix stays cached for the whole session.\n\n**In practice:** most savings come from calls made close together, such as several agents or retries within one user turn on the same deployment. Between user turns you only get a hit when the next message comes within a few minutes. Compare the cached input tokens of a quick follow-up with one sent after a long pause to see it.","question":"How long does a cached prefix last? Will a 20-minute gap still hit the cache?","next":[],"calls":[]}]}]}
-->
