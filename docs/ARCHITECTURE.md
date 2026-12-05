# Architecture

```
.pstudio text
     │
     ▼
Lexer ─► ProtocolParser ─► SemanticAnalyzer ─► ProtocolDefinition (+ diagnostics)
                                                     │
          ┌──────────────────┬───────────────────────┼─────────────────────┐
          ▼                  ▼                       ▼                     ▼
     PacketCodec       PacketAnalyzer          CSharpGenerator      MarkdownGenerator
   (decode/encode)   (rank messages,          (classes + runtime)   (docs + examples)
                      format report)
          ▲
     SampleBuilder (valid example packets)
```

## Projects

- **ProtocolStudio.Core** (`netstandard2.0`) contains all logic and has no Visual Studio dependency, so it is unit-tested on Linux in CI.
- **ProtocolStudio.VS** (`net472`, classic VSIX project) contains the `AsyncPackage`, the menu commands (`.vsct`), the WPF tool window and the TextMate grammar. It compiles the Core sources directly (linked files) so the VSIX ships as a single assembly.
- **Runtime/ProtocolStudioRuntime.cs** is compiled into Core *and* embedded as a resource. The C# generator emits it verbatim as `ProtocolStudio.Runtime.g.cs`, so generated code never needs a NuGet package. It must stay C# 7.3 compatible.

## Why these choices

- A **classic in-process VSIX** (VSSDK) is used instead of the newer out-of-process extensibility model because it works on every Visual Studio 2022+ and its build is stable on hosted CI runners.
- The package loads **asynchronously and only when a command is used**, so it adds nothing to Visual Studio start-up time.
- The tool window follows the IDE theme through `VsBrushes` resource keys.

## Adding a feature

- New field type: `ProtocolParser.ApplyType`, `SemanticAnalyzer`, `PacketCodec`, `CSharpGenerator`, then a test in `tests/`.
- New output language: add a generator next to `CSharpGenerator`, return `GeneratedFile`s, and add a checkbox on the Generate tab.
