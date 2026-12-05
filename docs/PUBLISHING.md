# Publishing to the Visual Studio Marketplace

## 1. Build the `.vsix`

1. Push the repository to GitHub.
2. Open **Actions → Build VSIX**, wait for the run to finish.
3. Download the **ProtocolStudio-vsix** artifact and unzip it. You now have `ProtocolStudio.vsix`.

(Optional) push a tag `v1.0.0` and the file is also attached to a GitHub release.

## 2. Test it locally first

Close Visual Studio, double-click `ProtocolStudio.vsix`, reopen Visual Studio, and check **Tools → Protocol Studio**.

## 3. Upload

1. Go to https://marketplace.visualstudio.com/manage and sign in.
2. Create a publisher if you have none. The publisher **display name** must match `Publisher="..."` in `src/ProtocolStudio.VS/source.extension.vsixmanifest` (currently `Radwan Almsora`).
3. Click **New extension** and choose **Visual Studio**.

   > Do **not** choose *Visual Studio Code*. That path is for VS Code extensions and expects a different `.vsix` layout.

4. Upload `ProtocolStudio.vsix`. The page analyses the file for performance and reliability issues.
5. Fill in the listing using [MARKETPLACE_LISTING.md](MARKETPLACE_LISTING.md) and save.

## 4. Release a new version

1. Raise the version in **both** `source.extension.vsixmanifest` (`Identity Version`) and `Properties/AssemblyInfo.cs`.
2. Add an entry to `CHANGELOG.md`.
3. Build again, then open the extension on the manage page → **Edit** → upload the new `.vsix`.

## Notes

- Do not change the `Identity Id` after the first publication; the Marketplace treats a new id as a different extension.
- Automated publishing with `VsixPublisher` requires a personal access token or Microsoft Entra credentials. Manual upload needs neither, so it is the simplest option.
