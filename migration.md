# Migration Plan: OllamaSharp to Local Types & Microsoft.Extensions.AI

This document describes the plan to migrate from the `OllamaSharp` library to local implementations of its types and eventually leverage `Microsoft.Extensions.AI`.

## Goal
Clone all types from `OllamaSharp` into a local project within the solution and replace all references to the library with these local types.

## Migration Strategy
The migration will be performed in phases:
1. **Infrastructure/Constants**: Base types and constants.
2. **Models & Exceptions**: Data transfer objects and error types.
3. **Core Interfaces & Tools**: Tooling and interface definitions.
4. **API Client**: The main client implementation.
5. **AI Abstractions**: Integration types for `Microsoft.Extensions.AI`.

Each step represents the migration of a single type.

---

## Phase 1: Constants & Infrastructure
- [ ] Migrate `Endpoints`
- [ ] Migrate `MimeTypes`
- [ ] Migrate `Application`
- [ ] Migrate `IsExternalInit`
- [ ] Migrate `ConditionalCancellationTokenSource`

## Phase 2: Exceptions & Models
### Exceptions
- [ ] Migrate `ResponseError`
- [ ] Migrate `OllamaException`
- [ ] Migrate `ModelDoesNotSupportToolsException`

### Simple Models
- [ ] Migrate `OllamaRequest`
- [ ] Migrate `Embed`
- [ ] Migrate `CopyModel`
- [ ] Migrate `PushModel`
- [ ] Migrate `Generate`
- [ ] Migrate `SystemOne`
- [ ] Migrate `OllamaOption`
- [ ] Migrate `ListRunningModels`
- [ ] Migrate `PullModel`
- [ ] Migrate `DeleteModel`
- [ ] Migrate `CreateModel`
- [ ] Migrate `RequestOptions`
- [ ] Migrate `ShowModel`
- [ ] Migrate `ListModels`

### Chat Models
- [ ] Migrate `ChatRole`
- [ ] Migrate `Message`
- [ ] Migrate `ChatRequest`
- [ ] Migrate `ChatResponseStream`
- [ ] Migrate `ChatDoneResponseStream`
- [ ] Migrate `MessageBuilder`
- [ ] Migrate `ChatRoleConverter`
- [ ] Migrate `JsonSourceGenerationContext`

## Phase 3: Tooling & Streaming Infrastructure
### Streaming
- [ ] Migrate `IAppender`
- [ ] Migrate `StringAppender`
- [ ] Migrate `GenerateResponseStreamAppender`
- [ ] Migrate `ChatResponseStreamAppender`

### Tools
- [ ] Migrate `IInvokableTool`
- [ ] Migrate `ToolResult`
- [ ] Migrate `IAsyncInvokableTool`
- [ ] Migrate `IToolInvoker`
- [ ] Migrate `DefaultToolInvoker`
- [ ] Migrate `OllamaToolAttribute`

## Phase 4: API Client & Chat
- [ ] Migrate `IOllamaApiClient`
- [ ] Migrate `OllamaApiClient`
- [ ] Migrate `IChat`
- [ ] Migrate `Chat` (Implementation/Extensions)

## Phase 5: Microsoft.Extensions.AI Integration
- [ ] Migrate `OllamaFunctionResultContent`
- [ ] Migrate `AbstractionMapper`
- [ ] Migrate `ChatResponseUpdateBuilder`
- [ ] Migrate `ChatResponseUpdateAppender`

---

## Verification
After each phase, the solution must be buildable and all tests must pass.
Final step: Remove the `OllamaSharp` NuGet package reference from the project.
