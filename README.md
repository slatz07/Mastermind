# Mastermind

Mastermind is an offline Windows desktop workspace for organizing PowerPoint slides. Import a lecture, connect slides and notes with strings, and turn a chosen sequence back into a PowerPoint presentation. Your boards, speaker-note edits, attachments and source snapshots stay on your computer.

## Open the app

Download **Mastermind-Setup.exe** for Windows x64 and double-click it. The installer includes the .NET Desktop Runtime and adds Mastermind to the Start menu. Open **Settings** to see the installed version or select **Check for updates**. Mastermind also checks on startup and every 12 hours while open. Select the update button to download the new version, save the workspace and restart. [Download the latest installer](https://github.com/slatz07/Mastermind/releases/latest/download/Mastermind-Setup.exe)

If you previously used the ZIP, close that copy and open Mastermind from the Start menu after installing. Both editions use the same workspace in `%LOCALAPPDATA%\Mastermind`.

### Portable ZIP

Extract the entire Windows x64 ZIP and open **Mastermind.exe**. The standard package uses the **.NET 10 Desktop Runtime (x64)**. A package with `-standalone` in its name includes the runtime. The first launch opens the **Working memory** sample board. [Microsoft .NET 10 downloads](https://dotnet.microsoft.com/download/dotnet/10.0)

The sample includes three slides, a magnetic group, a sticky note, a nested reading board and a saved presentation path. Double-click the **Reading notes** portal to visit the nested board. Use **Alt+Left** to return. Choose **Workspace → New project** to start your own.

## Import a presentation

1. Click **Import slides** or drop a `.pptx` or `.ppt` onto the canvas.
2. Choose a grid, horizontal or vertical timeline, or stack. Select an expanded group first to place slides inside it. Adjust card width, spacing and columns before importing.
3. Desktop PowerPoint can render native shapes, tables, charts and text. Legacy `.ppt` conversion also uses desktop PowerPoint. The bundled Working memory deck contains original full-slide images and opens directly.
4. For a `.pptx` with a matching PDF, select **Use a matching PDF export for slide previews**. Supply one page per slide, including hidden slides, in the original order. Mastermind checks page count and proportions. The PDF supplies the visuals. Slide IDs, editable content and speaker notes come from the PowerPoint file.

To try the PDF route, use **Samples/Recall-cues.pptx** with **Samples/Recall-cues.pdf**. Open **Presentation paths**, add *Recall* followed by *Cue*, and choose **Export editable .pptx**. The new deck contains editable text in the order you chose.

## Organize a board

| Action | Control |
| --- | --- |
| Select and move | Click and drag. Ctrl-click or Shift-click extends the selection. Drag on empty space to select an area. |
| Resize or layer | Drag the lower-right handle. Right-click for layer order, duplicate or fit selection. |
| Connect regions of slides | Choose **Pin** and click each region. Choose **String**, then click the two pins. The inspector edits color, line style, arrows and labels. |
| Follow a relationship | Select a connected card and choose **Isolate connections** for direct neighbors, two levels or the connected cluster. Escape exits. |
| Move a group | Select cards and choose **Group**. Drag the container to move its members. Drop a card into a group to join it. Alt-drag temporarily disables snapping and membership changes. |
| Collapse or expand | Double-click a group. External strings attach visually to its border while members are hidden. |
| Add evidence | **+ Card** adds text, images, PDFs, links, local files and portals. Double-click a text card for formatting. Generic attachments can be saved to a location of your choice. |
| Organize the hierarchy | Use the sidebar **+** or a node's context menu for projects, folders and boards. Drag a folder or board onto another node to move it. |
| Tag and search | Enter comma-separated tags in **Edit properties**. Use `Cognition > Memory` for nested tags. Click one or more tags to highlight matches. Settings can hide unmatched cards. |
| Use the outline | **Outline** shows the project hierarchy, cards and groups. Double-click or press Enter to open an item. F2 edits the selected item. |

## Inspect, refresh and export

Double-click a slide to zoom, pan, read the original notes and edit speaker notes or workspace annotations. **Save presentation copy with notes** applies the edits from that board to a copy of the source version. Workspace annotations stay on the board.

Choose **Workspace → Refresh source** after editing a deck. Mastermind updates matched cards across boards, retains their layout and strings, and keeps removed slides as archived cards. When identity is uncertain, choose a replacement in **Match changed slides** or keep the old card archived. A moved source can be located again. Enable change notifications in **Settings**.

**Presentation paths** stores multiple sequences per board. Add a starting slide, select a step, and enable **Follow strings from selected step** to choose a connected slide. A path can revisit slides. Move, remove or preview steps before exporting. **Export editable .pptx** copies supported native slide parts. **Export images** creates slides from the managed previews and includes speaker notes. See **KNOWN_ISSUES.md** for export boundaries.

## Save and recover

Mastermind autosaves to `%LOCALAPPDATA%\Mastermind`. The folder contains `mastermind.db`, an `assets` directory and a diagnostic log. Keep the database and assets together.

**Workspace → Back up workspace** creates a portable `.mindboard` containing all projects and referenced assets. **Restore backup** validates its contents and saves the current workspace to a recovery backup alongside the database before switching. **Samples/Working-memory.mindboard** restores the demonstration workspace. To inspect a backup separately, start Mastermind with an empty workspace directory and restore it there.

```powershell
.\Mastermind.exe --workspace "$env:LOCALAPPDATA\Mastermind-Review"
```

## Keyboard shortcuts

| Keys | Action |
| --- | --- |
| Ctrl+O / Ctrl+F / Ctrl+S | Import / search / save now |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Ctrl+C / Ctrl+X / Ctrl+V / Ctrl+D | Copy / cut / paste / duplicate within Mastermind |
| Ctrl+A / Delete | Select visible cards / delete selection |
| V / H / C / P / N / Ctrl+G | Select / hand / string / pin / sticky note / group |
| Mouse wheel / + / − / F | Zoom around the pointer / zoom in / zoom out / fit board |
| Space+drag / middle-drag / arrow keys | Pan |
| Page Up / Page Down on canvas | Select previous / next object |
| Enter / Escape | Open selection / cancel gesture or isolation |
| Alt+Left / Alt+Right / Alt+Up | Back / forward / parent board |
| F6 | Move focus between the workspace tree and board or outline |

## Build from source

Open the project root or the ZIP's **Source** folder in VS Code or Visual Studio. Use a Windows x64 machine with a .NET 10 SDK and access to the project's NuGet dependencies. Prebuilt sample files and the PDF renderer are included.

```powershell
dotnet build Mastermind.slnx -c Release
dotnet run --project src/Mastermind.App -c Release
.\tools\verify.ps1
.\tools\package.ps1
```

The packaging script writes a ZIP under `artifacts/release`. Use `-SelfContained` to include the runtime. Both scripts accept `-PackageSources` for an offline NuGet feed. **ARCHITECTURE.md** describes the layers and persistence model. **TESTING.md** lists the acceptance checks and the separate desktop Office test.

## Publish a Windows update

Run these commands in PowerShell from the Mastermind project. To build and try an installer locally, run the first command. Open the resulting `artifacts\installer\0.1.0\Mastermind-Setup.exe`.

```powershell
.\tools\build-installer.ps1 -Version 0.1.0
```

Sign in to GitHub CLI as **slatz07** and publish the tested build to [slatz07/Mastermind](https://github.com/slatz07/Mastermind/releases). The script uploads the installer, the full update package and its feed to a draft, verifies their hashes on GitHub and publishes it. You can rerun the command after an interrupted upload.

```powershell
.\tools\publish-release.ps1 -Version 0.1.0 -Notes "First public Windows installer."
```

For the next release, use a higher version and describe your changes. The publish command builds the new version when its local installer is missing. For a local test first, run the build command with that same version. The public download link above always serves the latest published installer.

```powershell
.\tools\publish-release.ps1 -Version 0.1.1 -Notes "Describe what changed."
```
