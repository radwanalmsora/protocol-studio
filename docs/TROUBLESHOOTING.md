# Troubleshooting

## The Marketplace says "Value cannot be null. Parameter name: v1"
You uploaded a **Visual Studio Code** `.vsix` on the **Visual Studio** upload page. Protocol Studio *is* a Visual Studio extension, so this file is accepted there. If you ever upload a VS Code extension, choose **New extension → Visual Studio Code** instead.

## The Actions build fails
Open the failed run and read the first red line of the *Build* step.

- `error CSxxxx` — a C# compile error. Open an issue with the full message.
- `Unable to find package` — a NuGet outage; re-run the job.
- `No .vsix file was produced` — the build finished but the VSSDK targets did not run. Check that the `Microsoft.VSSDK.BuildTools` package restored.

The **Unit tests** job is independent: a red test run does not stop the `.vsix` from being built.

## The menu item does not appear
Close every Visual Studio window and reinstall the `.vsix`. Open **Extensions → Manage Extensions → Installed** and check that *Protocol Studio* is enabled. Run `devenv /updateconfiguration` from a Developer Command Prompt if the menu is still missing.

## No syntax highlighting for `.pstudio`
Highlighting uses a TextMate grammar and needs a recent Visual Studio 2022. Everything else works without it.

## Generated code does not compile: duplicate `BitReader`
The runtime file `ProtocolStudio.Runtime.g.cs` is only needed **once per project**. Untick *Include runtime helpers* when you generate a second protocol into the same project.

## Reset the experimental instance
`"%ProgramFiles%\Microsoft Visual Studio\2022\<edition>\Common7\IDE\VSIXInstaller.exe" /uninstall:ProtocolStudio.F86C4683-881B-4E53-9780-9A6D9F42AFD8`
