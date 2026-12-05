# Contributing

1. Fork and create a branch.
2. Run `dotnet test tests/ProtocolStudio.Core.Tests` — add a test for every behaviour you change.
3. Keep `src/ProtocolStudio.Core/Runtime/ProtocolStudioRuntime.cs` compatible with C# 7.3 and free of dependencies: it is copied into users' projects.
4. Open a pull request. The **Build VSIX** workflow must pass.

Bug reports: include the `.pstudio` text that reproduces the problem and your Visual Studio version.
