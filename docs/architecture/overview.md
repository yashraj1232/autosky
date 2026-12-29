# YASHDIVE AI — Architecture Overview

## Status and scope

This document establishes the high-level architecture foundation for YASHDIVE AI. It records the product direction and technology decisions supplied for Step 1; it is not an implementation specification. The modules and diagram below describe the intended product, not capabilities already implemented in this repository.

## Product vision

YASHDIVE AI is intended to become a cross-platform desktop AI computer agent. Its product vision includes understanding natural-language instructions, supporting voice interaction, understanding the user's screen, planning and executing multi-step tasks, controlling approved desktop and browser actions, remembering useful context locally, working with local and cloud AI models, and coordinating multiple logical AI agents. These are goals for the product; their detailed behavior, safety model, and delivery order remain to be defined.

## Objectives

- Provide a desktop application for Windows, macOS, and Linux.
- Establish a local-first foundation for model use and useful context memory.
- Allow the product to use the approved local runtime and cloud provider options.
- Keep screen understanding and desktop or browser control within an approval-based product model.
- Build toward voice interaction, multi-step task planning, and coordination of logical agents.
- Begin with a Community Edition, with a Pro edition considered later.

Specific interaction flows and implementation mechanisms remain unresolved.

## Target users

The intended audience is people who want a desktop AI agent that can help understand and carry out natural-language tasks across their computer. Specific user segments, supported workflows, accessibility requirements, and deployment contexts have not yet been selected.

## Supported operating systems

The approved platform scope is Windows, macOS, and Linux. Exact minimum versions, packaging formats, distribution channels, and platform-specific behavior remain unresolved.

## Approved technology decisions

| Area | Confirmed decision |
|---|---|
| Desktop framework | Tauri 2 |
| Frontend | React + TypeScript |
| Backend | Python + FastAPI |
| Backend distribution | Bundled with the desktop application |
| Local AI runtime | Ollama |
| Local model concurrency | Only one active local model at a time |
| Memory | SQLite + a vector database |
| Cloud providers | Gemini, NVIDIA NIM, OpenAI, and OpenAI-compatible APIs |
| License | Apache 2.0 |
| Product editions | Community Edition first; Pro later |

These are approved inputs, not claims that integrations or packaging have been implemented.

## High-level architecture

The intended desktop application has a Tauri 2 shell containing a React + TypeScript user interface and a bundled Python + FastAPI backend. The backend is the conceptual home for coordinating product capabilities and connections to model and memory services. The local-model path uses Ollama and is subject to the one-active-local-model constraint. Cloud-model paths target only approved provider options. Local memory uses SQLite and a vector database.

Screen understanding, voice, task planning, approved desktop and browser actions, and logical-agent coordination are product capabilities represented below. Their interfaces, trust boundaries, protocols, and internal designs have not been decided.

```mermaid
flowchart LR
    User[User]
    subgraph Desktop["YASHDIVE AI desktop application"]
        Shell["Tauri 2 shell"]
        UI["React + TypeScript frontend"]
        Backend["Bundled Python + FastAPI backend"]
        Planning["Task planning and orchestration"]
        Screen["Screen understanding"]
        Voice["Voice interaction"]
        Actions["Approved desktop and browser actions"]
        Agents["Logical AI agent coordination"]
        Memory["Local memory"]
        SQLite["SQLite"]
        VectorDB["Vector database"]
        Shell --> UI
        UI <--> Backend
        Backend --> Planning
        Backend --> Screen
        Backend --> Voice
        Backend --> Actions
        Backend --> Agents
        Backend --> Memory
        Memory --> SQLite
        Memory --> VectorDB
    end
    Planning --> Models["Model provider access"]
    Models --> Ollama["Ollama\none active local model"]
    Models --> Cloud["Gemini · NVIDIA NIM\nOpenAI · OpenAI-compatible APIs"]
```

This is a goal-state overview. It does not settle component boundaries, communication protocols, data flows, or the implementation of any capability.

## Local-first privacy direction

Local-first is an architectural direction: local model use and local memory are part of the approved foundation. The product vision also includes cloud providers, so the architecture accounts for both local and cloud model paths without assuming that all processing is local.

Consent and approval behavior, data retention, encryption, logging, telemetry, screen and microphone capture rules, and provider selection behavior are unresolved. No particular privacy guarantee or data-handling behavior is asserted here.

## Community and Pro strategy

The confirmed strategy is to develop the Community Edition first and consider a Pro edition later. The project license is Apache 2.0. Edition boundaries, Pro features, pricing, hosted services, and licensing or distribution differences have not been decided.

## Technical constraints

- The desktop application must target Windows, macOS, and Linux.
- The selected desktop, frontend, and backend technologies are Tauri 2, React + TypeScript, and Python + FastAPI.
- The Python backend is to be bundled with the desktop application.
- Ollama is the approved local model runtime; no more than one local model may be active at a time.
- Memory is based on SQLite plus a vector database; the specific vector database and the division of responsibilities between the stores are unresolved.
- Cloud provider support is scoped to Gemini, NVIDIA NIM, OpenAI, and OpenAI-compatible APIs. Specific APIs, model choices, and integration details are unresolved.
- Desktop and browser control is part of the vision for approved actions. The approval model and supported action set are not specified by this architecture foundation.

## Development phases

The following is a high-level sequencing proposal derived from the supplied product vision. It is not approval to begin a later phase; detailed scope and acceptance criteria remain unresolved.

1. **Architecture foundation (this step):** record the vision, approved decisions, system context, constraints, and open decisions.
2. **Application and runtime foundation:** define the initial desktop shell, frontend/backend boundary, bundling approach, and supported platform baseline.
3. **Model and memory foundation:** define local Ollama and approved cloud provider integration boundaries, the one-local-model policy, and the SQLite/vector-memory design.
4. **User interaction and context:** specify natural-language, voice, and screen-understanding flows, including privacy and consent behavior.
5. **Planning and approved actions:** define multi-step task planning, approval boundaries, and desktop/browser action scope.
6. **Logical-agent coordination and editions:** define agent coordination requirements and, later, any Community/Pro boundaries.

## Confirmed decisions and unresolved decisions

### Confirmed

- Product direction: YASHDIVE AI, a cross-platform desktop AI computer agent.
- Target operating systems: Windows, macOS, and Linux.
- Desktop: Tauri 2; frontend: React + TypeScript; backend: Python + FastAPI.
- The backend is bundled with the desktop application.
- Local runtime: Ollama, with only one active local model at a time.
- Memory uses SQLite and a vector database.
- Cloud provider scope: Gemini, NVIDIA NIM, OpenAI, and OpenAI-compatible APIs.
- License: Apache 2.0; Community Edition first, Pro later.
- Product vision includes voice, screen understanding, multi-step task planning and execution, approved desktop/browser actions, local context memory, local and cloud models, and coordination of logical AI agents.

### Unresolved

- Detailed requirements, target user segments, user experience, and success criteria.
- Minimum OS versions, platform-specific behavior, packaging, signing, and distribution.
- Frontend/backend communication protocol, process lifecycle, backend bundling mechanics, API contracts, and internal module boundaries.
- Specific Ollama models, cloud models, provider APIs, and provider configuration behavior.
- Vector database selection and how it relates to SQLite; data schemas, memory lifecycle, retention, encryption, and backup behavior.
- Screen and voice capture details, permissions, consent, and privacy controls.
- Planning semantics, supported desktop/browser actions, approval UX, and safety controls.
- Logical-agent roles, coordination behavior, and resource limits.
- Community/Pro feature boundaries and any commercial or hosted-service model.
- Testing, release, observability, and update strategies.

## Repository context and conflict

The repository currently contains a FreefallWin application. Its README describes a separate, Windows-only native desktop assistant targeting .NET Framework 4.8, with OpenAI-compatible providers and a distinct screen/voice/action workflow. That existing application and its files were not changed.

YASHDIVE AI's approved Tauri/Python cross-platform architecture differs from the current application's described stack and scope. This document records the supplied YASHDIVE AI direction; it does not claim that FreefallWin already implements it or resolve whether the two projects are intended to remain separate.
